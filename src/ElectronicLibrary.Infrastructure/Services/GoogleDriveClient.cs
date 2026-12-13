using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using ElectronicLibrary.Application.Interfaces;
using ElectronicLibrary.Application.Models;
using ElectronicLibrary.Infrastructure.Models;
using Microsoft.Extensions.Logging;

namespace ElectronicLibrary.Infrastructure.Services;

// Drive API v3 over plain HTTP, authenticated only by the folder's share link and an API key (no Google account or
// service account). Read-only by construction: it only ever sends GET requests.
public partial class GoogleDriveClient(HttpClient http, GoogleDriveOptions options, ILogger<GoogleDriveClient> logger)
    : IGoogleDriveClient
{
    public const string BaseAddress = "https://www.googleapis.com/drive/v3/";
    public const string ResourceKeysHeader = "X-Goog-Drive-Resource-Keys";

    // Sent as a header rather than ?key=, so it doesn't end up in logged request URLs.
    private const string ApiKeyHeader = "X-Goog-Api-Key";

    private const string FolderMimeType = "application/vnd.google-apps.folder";
    private const string GoogleNativePrefix = "application/vnd.google-apps.";
    private const string FileFields =
        "nextPageToken,files(id,name,mimeType,size,md5Checksum,modifiedTime,thumbnailLink,webViewLink,resourceKey)";

    public async IAsyncEnumerable<DriveFileInfo> ListFilesRecursiveAsync(
        DriveFolderLink root,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        // Each folder carries the resource keys needed to reach it: its own plus those of the folders above it.
        var folders = new Queue<(string Id, string Path, IReadOnlyList<string> Keys)>();
        folders.Enqueue((root.Id, string.Empty, KeysWith([], root.Id, root.ResourceKey)));

        // Old Drive items can have several parents, so the same folder can be reached twice.
        var visited = new HashSet<string>();
        var skipped = 0;

        while (folders.TryDequeue(out var folder))
        {
            if (!visited.Add(folder.Id))
                continue;

            string? pageToken = null;
            do
            {
                var query = $"'{folder.Id}' in parents and trashed = false";
                var url = $"files?q={Uri.EscapeDataString(query)}&fields={Uri.EscapeDataString(FileFields)}"
                    + "&pageSize=1000&supportsAllDrives=true&includeItemsFromAllDrives=true"
                    + (pageToken is null ? string.Empty : $"&pageToken={Uri.EscapeDataString(pageToken)}");

                using var request = CreateRequest(url, folder.Keys);
                using var response = await http.SendAsync(request, ct);
                await EnsureSuccessAsync(response, $"listing folder {folder.Id}", ct);

                var page = await response.Content.ReadFromJsonAsync<FileListResponse>(ct)
                    ?? throw new InvalidOperationException("Google Drive returned an empty file list response.");

                foreach (var file in page.Files ?? [])
                {
                    var keys = KeysWith(folder.Keys, file.Id, file.ResourceKey);

                    if (file.MimeType == FolderMimeType)
                    {
                        // "/" is allowed in Drive names but is the path separator here.
                        var name = file.Name.Replace('/', '-');
                        folders.Enqueue((file.Id, folder.Path.Length == 0 ? name : $"{folder.Path}/{name}", keys));
                        continue;
                    }

                    // Google Docs/Sheets have no binary content, and shortcuts point at files that may be outside
                    // the synced tree.
                    if (file.MimeType?.StartsWith(GoogleNativePrefix, StringComparison.Ordinal) == true)
                    {
                        skipped++;
                        continue;
                    }

                    yield return new DriveFileInfo(
                        file.Id,
                        file.Name,
                        file.MimeType ?? "application/octet-stream",
                        folder.Path,
                        long.TryParse(file.Size, out var size) ? size : null,
                        file.Md5Checksum,
                        file.ModifiedTime,
                        file.ThumbnailLink,
                        WithResourceKey(file.WebViewLink, file.ResourceKey),
                        keys.Count == 0 ? null : string.Join(',', keys));
                }

                pageToken = page.NextPageToken;
            } while (pageToken is not null);
        }

        if (skipped > 0)
            logger.LogInformation("Skipped {Count} Google-native documents or shortcuts", skipped);
    }

    public async Task<DriveThumbnail?> DownloadThumbnailAsync(DriveFileInfo file, int size, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(file.ThumbnailLink))
            return null;

        // thumbnailLink ends with a size suffix such as "=s220"; asking for another size is the documented trick.
        // It is a short-lived, pre-signed URL on another host, so it gets neither the API key nor resource keys.
        var url = ThumbnailSizeSuffix().Replace(file.ThumbnailLink, $"=s{size}");

        using var response = await http.GetAsync(url, ct);
        if (!response.IsSuccessStatusCode)
        {
            logger.LogInformation("Thumbnail for Drive file {FileId} returned {Status}", file.Id, (int)response.StatusCode);
            return null;
        }

        var content = new MemoryStream();
        await response.Content.CopyToAsync(content, ct);
        content.Position = 0;

        return new DriveThumbnail(content, response.Content.Headers.ContentType?.MediaType ?? "image/png");
    }

    public async Task<Stream> DownloadContentAsync(DriveFileInfo file, CancellationToken ct = default)
    {
        var keys = file.ResourceKeys?.Split(',', StringSplitOptions.RemoveEmptyEntries) ?? [];
        using var request = CreateRequest($"files/{Uri.EscapeDataString(file.Id)}?alt=media&supportsAllDrives=true", keys);
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        await EnsureSuccessAsync(response, $"downloading file {file.Id}", ct);

        var content = new MemoryStream();
        await response.Content.CopyToAsync(content, ct);
        content.Position = 0;
        return content;
    }

    private HttpRequestMessage CreateRequest(string relativeUrl, IReadOnlyCollection<string> resourceKeys)
    {
        if (string.IsNullOrWhiteSpace(options.ApiKey))
            throw new InvalidOperationException("GoogleDrive:ApiKey is not configured.");

        var request = new HttpRequestMessage(HttpMethod.Get, relativeUrl);
        request.Headers.Add(ApiKeyHeader, options.ApiKey);
        if (resourceKeys.Count > 0)
            request.Headers.Add(ResourceKeysHeader, string.Join(',', resourceKeys));
        return request;
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response, string action, CancellationToken ct)
    {
        if (response.IsSuccessStatusCode)
            return;

        // Drive's error body says what is wrong (API not enabled, bad key, missing resource key, ...).
        var body = await response.Content.ReadAsStringAsync(ct);
        throw new HttpRequestException(
            $"Google Drive returned {(int)response.StatusCode} while {action}: {body}", null, response.StatusCode);
    }

    private static IReadOnlyList<string> KeysWith(IReadOnlyList<string> keys, string id, string? resourceKey) =>
        string.IsNullOrEmpty(resourceKey) ? keys : [.. keys, $"{id}/{resourceKey}"];

    // A file with its own resource key needs it in the link too, or Drive shows "access denied" to people who
    // reach it only through the shared folder. Drive's webViewLink usually has it already.
    private static string? WithResourceKey(string? link, string? resourceKey)
    {
        if (link is null || string.IsNullOrEmpty(resourceKey)
            || link.Contains("resourcekey=", StringComparison.OrdinalIgnoreCase))
        {
            return link;
        }

        return $"{link}{(link.Contains('?') ? '&' : '?')}resourcekey={Uri.EscapeDataString(resourceKey)}";
    }

    [GeneratedRegex(@"=s\d+$")]
    private static partial Regex ThumbnailSizeSuffix();

    private sealed record FileListResponse(
        [property: JsonPropertyName("nextPageToken")] string? NextPageToken,
        [property: JsonPropertyName("files")] List<DriveFileResponse>? Files);

    private sealed record DriveFileResponse(
        [property: JsonPropertyName("id")] string Id,
        [property: JsonPropertyName("name")] string Name,
        [property: JsonPropertyName("mimeType")] string? MimeType,
        // int64 values come as JSON strings in Google APIs.
        [property: JsonPropertyName("size")] string? Size,
        [property: JsonPropertyName("md5Checksum")] string? Md5Checksum,
        [property: JsonPropertyName("modifiedTime")] DateTimeOffset? ModifiedTime,
        [property: JsonPropertyName("thumbnailLink")] string? ThumbnailLink,
        [property: JsonPropertyName("webViewLink")] string? WebViewLink,
        [property: JsonPropertyName("resourceKey")] string? ResourceKey);
}
