using System.Net;
using System.Text;
using System.Text.Json;
using ElectronicLibrary.Application.Models;
using ElectronicLibrary.Infrastructure.Models;
using ElectronicLibrary.Infrastructure.Services;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace ElectronicLibrary.Tests.Services;

public class GoogleDriveClientTests
{
    private readonly FakeDrive _drive = new();

    private GoogleDriveClient CreateClient() =>
        new(new HttpClient(_drive) { BaseAddress = new Uri(GoogleDriveClient.BaseAddress) },
            new GoogleDriveOptions { ApiKey = "the-key" },
            NullLogger<GoogleDriveClient>.Instance);

    private static object File(string id, string name, string mimeType = "application/pdf", string? resourceKey = null,
        string? webViewLink = null) => new
    {
        id,
        name,
        mimeType,
        size = "2048",
        md5Checksum = $"md5-{id}",
        modifiedTime = "2026-01-02T03:04:05.000Z",
        webViewLink = webViewLink ?? $"https://drive.google.com/file/d/{id}/view",
        resourceKey
    };

    private static async Task<List<DriveFileInfo>> ListAsync(GoogleDriveClient client, DriveFolderLink root)
    {
        var files = new List<DriveFileInfo>();
        await foreach (var file in client.ListFilesRecursiveAsync(root))
            files.Add(file);
        return files;
    }

    [Fact]
    public async Task ListFilesRecursiveAsync_WalksSubfoldersWithTheirResourceKeys()
    {
        _drive.Folder("root", File("a", "A", "application/vnd.google-apps.folder", resourceKey: "0-a"));
        _drive.Folder("a", File("f1", "Nocturne.pdf", resourceKey: "0-f1"), File("doc", "Notes", "application/vnd.google-apps.document"));

        var files = await ListAsync(CreateClient(), new DriveFolderLink("root", "0-root"));

        var file = files.Should().ContainSingle().Subject;
        file.Id.Should().Be("f1");
        file.Name.Should().Be("Nocturne.pdf");
        file.FolderPath.Should().Be("A");
        file.Size.Should().Be(2048);
        file.Md5Checksum.Should().Be("md5-f1");
        file.ModifiedTime.Should().Be(new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero));
        file.ResourceKeys.Should().Be("root/0-root,a/0-a,f1/0-f1");
        file.WebViewLink.Should().Be("https://drive.google.com/file/d/f1/view?resourcekey=0-f1");

        _drive.Requests.Should().HaveCount(2);
        _drive.Requests.Should().OnlyContain(r => r.Method == HttpMethod.Get && r.ApiKey == "the-key");
        _drive.Requests[0].ResourceKeys.Should().Be("root/0-root");
        _drive.Requests[1].ResourceKeys.Should().Be("root/0-root,a/0-a");
        _drive.Requests[0].Url.Should().Contain(Uri.EscapeDataString("'root' in parents and trashed = false"));
        _drive.Requests[0].Url.Should().NotContain("the-key");
    }

    [Fact]
    public async Task ListFilesRecursiveAsync_FollowsPages()
    {
        _drive.Folder("root", File("f1", "1.pdf"));
        _drive.NextPage("root", "page-2", File("f2", "2.pdf"));

        var files = await ListAsync(CreateClient(), new DriveFolderLink("root", null));

        files.Select(f => f.Id).Should().Equal("f1", "f2");
        files.Should().OnlyContain(f => f.ResourceKeys == null);
        _drive.Requests[1].Url.Should().Contain("pageToken=page-2");
    }

    [Fact]
    public async Task ListFilesRecursiveAsync_KeepsAnExistingResourceKeyInTheLink()
    {
        _drive.Folder("root", File("f1", "1.pdf", resourceKey: "0-f1",
            webViewLink: "https://drive.google.com/file/d/f1/view?usp=drivesdk&resourcekey=0-f1"));

        var file = (await ListAsync(CreateClient(), new DriveFolderLink("root", null))).Single();

        file.WebViewLink.Should().Be("https://drive.google.com/file/d/f1/view?usp=drivesdk&resourcekey=0-f1");
    }

    [Fact]
    public async Task ListFilesRecursiveAsync_DriveError_ThrowsWithTheReason()
    {
        _drive.Fail(HttpStatusCode.Forbidden, "{\"error\":{\"message\":\"Drive API has not been used\"}}");

        var act = () => ListAsync(CreateClient(), new DriveFolderLink("root", null));

        (await act.Should().ThrowAsync<HttpRequestException>())
            .Which.Message.Should().Contain("403").And.Contain("Drive API has not been used");
    }

    [Fact]
    public async Task DownloadContentAsync_SendsTheFilesResourceKeys()
    {
        _drive.Content("f1", [1, 2, 3]);
        var file = new DriveFileInfo("f1", "1.pdf", "application/pdf", "A", 3, null, null, null, null, "root/0-root,f1/0-f1");

        await using var content = await CreateClient().DownloadContentAsync(file);

        ((MemoryStream)content).ToArray().Should().Equal(1, 2, 3);
        _drive.Requests.Single().ResourceKeys.Should().Be("root/0-root,f1/0-f1");
        _drive.Requests.Single().Url.Should().Contain("files/f1?alt=media");
    }

    [Fact]
    public async Task DownloadThumbnailAsync_AsksForTheRequestedSizeWithoutTheApiKey()
    {
        _drive.Content("https://lh3.example/thumb=s300", [9]);
        var file = new DriveFileInfo("f1", "1.pdf", "application/pdf", "A", 1, null, null, "https://lh3.example/thumb=s220", null);

        var thumbnail = await CreateClient().DownloadThumbnailAsync(file, 300);

        thumbnail.Should().NotBeNull();
        _drive.Requests.Single().ApiKey.Should().BeNull();
    }

    [Fact]
    public async Task DownloadThumbnailAsync_RefusedThumbnail_ReturnsNull()
    {
        _drive.Fail(HttpStatusCode.Forbidden, "");
        var file = new DriveFileInfo("f1", "1.pdf", "application/pdf", "A", 1, null, null, "https://lh3.example/thumb=s220", null);

        (await CreateClient().DownloadThumbnailAsync(file, 300)).Should().BeNull();
    }

    // Serves canned Drive API responses and records what was asked for.
    private sealed class FakeDrive : HttpMessageHandler
    {
        private readonly Dictionary<string, List<(string? PageToken, object[] Files)>> _folders = [];
        private readonly Dictionary<string, byte[]> _content = [];
        private (HttpStatusCode Status, string Body)? _failure;

        public List<(HttpMethod Method, string Url, string? ApiKey, string? ResourceKeys)> Requests { get; } = [];

        public void Folder(string id, params object[] files) => _folders[id] = [(null, files)];

        public void NextPage(string id, string pageToken, params object[] files) => _folders[id].Add((pageToken, files));

        public void Content(string idOrUrl, byte[] bytes) => _content[idOrUrl] = bytes;

        public void Fail(HttpStatusCode status, string body) => _failure = (status, body);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var url = request.RequestUri!.AbsoluteUri;
            Requests.Add((request.Method, url, Header(request, "X-Goog-Api-Key"), Header(request, GoogleDriveClient.ResourceKeysHeader)));

            if (_failure is { } failure)
                return Task.FromResult(new HttpResponseMessage(failure.Status) { Content = new StringContent(failure.Body) });

            if (_content.TryGetValue(url, out var direct))
                return Task.FromResult(Bytes(direct));

            var path = request.RequestUri.AbsolutePath;
            if (path.StartsWith("/drive/v3/files/"))
                return Task.FromResult(Bytes(_content[path["/drive/v3/files/".Length..]]));

            var query = Uri.UnescapeDataString(request.RequestUri.Query);
            var folderId = query.Split('\'')[1];
            var pageToken = query.Contains("pageToken=") ? query.Split("pageToken=")[1].Split('&')[0] : null;
            var pages = _folders.GetValueOrDefault(folderId) ?? [(null, [])];
            var index = pageToken is null ? 0 : pages.FindIndex(p => p.PageToken == pageToken);
            var next = index + 1 < pages.Count ? pages[index + 1].PageToken : null;

            var json = JsonSerializer.Serialize(new { nextPageToken = next, files = pages[index].Files });
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            });
        }

        private static HttpResponseMessage Bytes(byte[] bytes) => new(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) };

        private static string? Header(HttpRequestMessage request, string name) =>
            request.Headers.TryGetValues(name, out var values) ? string.Join(',', values) : null;
    }
}
