using ElectronicLibrary.Application.Interfaces;
using ElectronicLibrary.Application.Models;
using ElectronicLibrary.Domain.Entities;
using ElectronicLibrary.Domain.Enums;
using ElectronicLibrary.Infrastructure.Models;
using ElectronicLibrary.Infrastructure.Services;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace ElectronicLibrary.Tests.Services;

public class DriveSyncServiceTests
{
    private const string RootFolderId = "rootfolder123";

    private readonly IAssetRepository _assets = Substitute.For<IAssetRepository>();
    private readonly IGoogleDriveClient _drive = Substitute.For<IGoogleDriveClient>();
    private readonly IBlobStorageService _blobStorage = Substitute.For<IBlobStorageService>();
    private readonly IPdfPageRenderer _renderer = Substitute.For<IPdfPageRenderer>();
    private readonly GoogleDriveOptions _options = new()
    {
        FolderUrl = $"https://drive.google.com/drive/folders/{RootFolderId}?resourcekey=0-key",
        ApiKey = "api-key",
        MaxThumbnailsPerRun = 50
    };

    // Image blobs present in storage. Row() registers its thumbnail and preview here, so rows start out consistent.
    private readonly HashSet<string> _storedThumbnails = [];

    public DriveSyncServiceTests()
    {
        _blobStorage.ListBlobNamesAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ => (IReadOnlySet<string>)new HashSet<string>(_storedThumbnails));

        // By default every PDF downloads and renders fine.
        _drive.DownloadContentAsync(Arg.Any<DriveFileInfo>(), Arg.Any<CancellationToken>())
            .Returns(_ => new MemoryStream([1]));
        _renderer.RenderFirstPageAsync(Arg.Any<Stream>(), Arg.Any<int>(), Arg.Any<RenderedImageFormat>(), Arg.Any<CancellationToken>())
            .Returns(_ => new MemoryStream([2]));
    }

    private DriveSyncService CreateService() =>
        new(_assets, _drive, _blobStorage, _renderer, _options, NullLogger<DriveSyncService>.Instance);

    private static DriveFileInfo File(
        string id,
        string name = "score.pdf",
        string folder = "A",
        string? md5 = "md5-1",
        string? thumbnailLink = "https://lh3.example/thumb=s220") =>
        new(id, name, "application/pdf", folder, 1024, md5, DateTimeOffset.UnixEpoch, thumbnailLink,
            $"https://drive.google.com/file/d/{id}/view");

    private Asset Row(string externalId, string checksum = "md5-1", bool isActive = true)
    {
        _storedThumbnails.Add($"thumbnails/gdrive/{externalId}");
        _storedThumbnails.Add($"previews/gdrive/{externalId}");
        return NewRow(externalId, checksum, isActive);
    }

    private static Asset NewRow(string externalId, string checksum, bool isActive) => new()
    {
        Id = Guid.NewGuid(),
        Source = AssetSource.GoogleDrive,
        Type = AssetType.Score,
        Status = AssetStatus.Ready,
        ExternalId = externalId,
        ExternalChecksum = checksum,
        ExternalUrl = $"https://drive.google.com/file/d/{externalId}/view",
        Title = "score.pdf",
        Folder = "A",
        ContentType = "application/pdf",
        SizeBytes = 1024,
        ThumbnailBlobName = $"thumbnails/gdrive/{externalId}",
        PreviewBlobName = $"previews/gdrive/{externalId}",
        RenderVersion = DriveSyncService.CurrentRenderVersion,
        IsActive = isActive
    };

    private void GivenDriveFiles(params DriveFileInfo[] files) =>
        _drive.ListFilesRecursiveAsync(new DriveFolderLink(RootFolderId, "0-key"), Arg.Any<CancellationToken>()).Returns(files.ToAsyncEnumerable());

    private void GivenRows(params Asset[] rows) =>
        _assets.GetBySourceIncludingDeletedAsync(AssetSource.GoogleDrive, Arg.Any<CancellationToken>())
            .Returns(rows.ToList());

    private void GivenDriveThumbnail() =>
        _drive.DownloadThumbnailAsync(Arg.Any<DriveFileInfo>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(_ => new DriveThumbnail(new MemoryStream([1, 2, 3]), "image/png"));

    [Fact]
    public async Task SyncAsync_WhenNotConfigured_DoesNothing()
    {
        _options.ApiKey = null;

        var result = await CreateService().SyncAsync();

        result.Should().Be(DriveSyncResult.Skipped);
        _drive.DidNotReceiveWithAnyArgs().ListFilesRecursiveAsync(default!, default);
    }

    [Fact]
    public async Task SyncAsync_NewFile_InsertsRowAndMakesItsThumbnail()
    {
        GivenDriveFiles(File("f1", name: "Nocturne.pdf", folder: "N/Chopin"));
        GivenRows();
        GivenDriveThumbnail();

        var result = await CreateService().SyncAsync();

        result.Added.Should().Be(1);
        await _assets.Received(1).AddRangeAsync(
            Arg.Is<IEnumerable<Asset>>(a => a.Single().ExternalId == "f1"
                && a.Single().Title == "Nocturne.pdf"
                && a.Single().Folder == "N/Chopin"
                && a.Single().Source == AssetSource.GoogleDrive
                && a.Single().Type == AssetType.Score
                && a.Single().BlobName == null
                && a.Single().ExternalUrl == "https://drive.google.com/file/d/f1/view"),
            Arg.Any<CancellationToken>());
        await _blobStorage.Received(1).UploadAsync("thumbnails/gdrive/f1", Arg.Any<Stream>(), "image/png", Arg.Any<CancellationToken>());
        await _assets.Received(1).UpdateRangeAsync(
            Arg.Is<IEnumerable<Asset>>(a => a.Single().Status == AssetStatus.Ready
                && a.Single().ThumbnailBlobName == "thumbnails/gdrive/f1"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SyncAsync_UnchangedFile_TouchesNothing()
    {
        GivenDriveFiles(File("f1"));
        GivenRows(Row("f1"));

        var result = await CreateService().SyncAsync();

        result.Should().Be(new DriveSyncResult(0, 0, 0, 0, 0));
        await _assets.DidNotReceiveWithAnyArgs().AddRangeAsync(default!, default);
        await _assets.DidNotReceiveWithAnyArgs().UpdateRangeAsync(default!, default);
    }

    [Fact]
    public async Task SyncAsync_ChangedChecksum_QueuesThumbnailAgain()
    {
        var row = Row("f1", checksum: "old");
        GivenDriveFiles(File("f1", md5: "new"));
        GivenRows(row);
        GivenDriveThumbnail();

        var result = await CreateService().SyncAsync();

        result.Updated.Should().Be(1);
        result.Thumbnails.Should().Be(1);
        row.ExternalChecksum.Should().Be("new");
        row.Status.Should().Be(AssetStatus.Ready);
        await _blobStorage.Received(1).UploadAsync("thumbnails/gdrive/f1", Arg.Any<Stream>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SyncAsync_RenamedFile_UpdatesMetadataButKeepsThumbnail()
    {
        var row = Row("f1");
        GivenDriveFiles(File("f1", name: "Renamed.pdf", folder: "R"));
        GivenRows(row);

        var result = await CreateService().SyncAsync();

        result.Updated.Should().Be(1);
        result.Thumbnails.Should().Be(0);
        row.Title.Should().Be("Renamed.pdf");
        row.Folder.Should().Be("R");
        row.Status.Should().Be(AssetStatus.Ready);
        row.ThumbnailBlobName.Should().Be("thumbnails/gdrive/f1");
    }

    [Fact]
    public async Task SyncAsync_FileMissingFromDrive_RemovesItsMetadataAndThumbnail()
    {
        var row = Row("gone");
        GivenDriveFiles(File("f1"));
        GivenRows(Row("f1"), row);

        var result = await CreateService().SyncAsync();

        result.Removed.Should().Be(1);
        row.ThumbnailBlobName.Should().BeNull();
        await _blobStorage.Received(1).DeleteIfExistsAsync("thumbnails/gdrive/gone", Arg.Any<CancellationToken>());
        await _blobStorage.Received(1).DeleteIfExistsAsync("previews/gdrive/gone", Arg.Any<CancellationToken>());
        row.PreviewBlobName.Should().BeNull();
        await _assets.Received(1).DeleteRangeAsync(
            Arg.Is<IEnumerable<Asset>>(a => a.Single() == row), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SyncAsync_EmptyListing_RemovesEverything()
    {
        GivenDriveFiles();
        GivenRows(Row("f1"), Row("f2"));

        var result = await CreateService().SyncAsync();

        result.Removed.Should().Be(2);
        await _assets.Received(1).DeleteRangeAsync(
            Arg.Is<IEnumerable<Asset>>(a => a.Count() == 2), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SyncAsync_ListingFails_RemovesNothing()
    {
        _drive.ListFilesRecursiveAsync(new DriveFolderLink(RootFolderId, "0-key"), Arg.Any<CancellationToken>())
            .Returns(_ => throw new HttpRequestException("403"));
        GivenRows(Row("f1"));

        var act = () => CreateService().SyncAsync();

        await act.Should().ThrowAsync<HttpRequestException>();
        await _assets.DidNotReceiveWithAnyArgs().DeleteRangeAsync(default!, default);
    }

    [Fact]
    public async Task SyncAsync_NeverChangesAnythingOnDrive()
    {
        GivenDriveFiles(File("f1"));
        GivenRows(Row("gone"));
        GivenDriveThumbnail();

        await CreateService().SyncAsync();

        // The client interface is read-only by design; only listing and downloads may be called.
        _drive.ReceivedCalls().Select(c => c.GetMethodInfo().Name).Should().OnlyContain(name =>
            name == nameof(IGoogleDriveClient.ListFilesRecursiveAsync)
            || name == nameof(IGoogleDriveClient.DownloadThumbnailAsync)
            || name == nameof(IGoogleDriveClient.DownloadContentAsync));
    }

    [Fact]
    public async Task SyncAsync_FileOfSoftDeletedRow_RevivesItInsteadOfInserting()
    {
        var row = Row("f1", isActive: false);
        GivenDriveFiles(File("f1"));
        GivenRows(row);
        GivenDriveThumbnail();

        var result = await CreateService().SyncAsync();

        result.Added.Should().Be(0);
        row.IsActive.Should().BeTrue();
        row.Status.Should().Be(AssetStatus.Ready);
        await _assets.DidNotReceiveWithAnyArgs().AddRangeAsync(default!, default);
    }

    [Fact]
    public async Task SyncAsync_ThumbnailMissingFromStorage_IsMadeAgain()
    {
        var row = Row("f1");
        _storedThumbnails.Clear();
        GivenDriveFiles(File("f1"));
        GivenRows(row);
        GivenDriveThumbnail();

        var result = await CreateService().SyncAsync();

        result.Thumbnails.Should().Be(1);
        row.Status.Should().Be(AssetStatus.Ready);
        row.ThumbnailBlobName.Should().Be("thumbnails/gdrive/f1");
        await _blobStorage.Received(1).ListBlobNamesAsync("thumbnails/gdrive/", Arg.Any<CancellationToken>());
        await _blobStorage.Received(1).UploadAsync("thumbnails/gdrive/f1", Arg.Any<Stream>(), "image/png", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SyncAsync_RowWithoutThumbnail_IsNotRequeued()
    {
        var row = Row("f1");
        row.ThumbnailBlobName = null;
        GivenDriveFiles(File("f1"));
        GivenRows(row);

        var result = await CreateService().SyncAsync();

        result.Thumbnails.Should().Be(0);
        row.Status.Should().Be(AssetStatus.Ready);
    }

    [Fact]
    public async Task SyncAsync_NewPdf_RendersALargeJpegPreview()
    {
        GivenDriveFiles(File("f1"));
        GivenRows();
        GivenDriveThumbnail();

        await CreateService().SyncAsync();

        await _renderer.Received(1).RenderFirstPageAsync(Arg.Any<Stream>(), 1600, RenderedImageFormat.Jpeg, Arg.Any<CancellationToken>());
        await _blobStorage.Received(1).UploadAsync("previews/gdrive/f1", Arg.Any<Stream>(), "image/jpeg", Arg.Any<CancellationToken>());
        await _assets.Received(1).UpdateRangeAsync(
            Arg.Is<IEnumerable<Asset>>(a => a.Single().PreviewBlobName == "previews/gdrive/f1"
                && a.Single().ThumbnailBlobName == "thumbnails/gdrive/f1"
                && a.Single().RenderVersion == DriveSyncService.CurrentRenderVersion),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SyncAsync_PreviewFails_KeepsTheThumbnail()
    {
        GivenDriveFiles(File("f1"));
        GivenRows();
        GivenDriveThumbnail();
        _renderer.RenderFirstPageAsync(Arg.Any<Stream>(), Arg.Any<int>(), RenderedImageFormat.Jpeg, Arg.Any<CancellationToken>())
            .Returns((Stream?)null);

        await CreateService().SyncAsync();

        await _assets.Received(1).UpdateRangeAsync(
            Arg.Is<IEnumerable<Asset>>(a => a.Single().PreviewBlobName == null
                && a.Single().ThumbnailBlobName == "thumbnails/gdrive/f1"
                && a.Single().Status == AssetStatus.Ready),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SyncAsync_RowFromAnOlderRenderVersion_IsRedoneOnce()
    {
        var row = Row("f1");
        row.RenderVersion = 0;
        GivenDriveFiles(File("f1"));
        GivenRows(row);
        GivenDriveThumbnail();

        var first = await CreateService().SyncAsync();
        var second = await CreateService().SyncAsync();

        first.Thumbnails.Should().Be(1);
        second.Thumbnails.Should().Be(0);
        row.RenderVersion.Should().Be(DriveSyncService.CurrentRenderVersion);
    }

    [Fact]
    public async Task SyncAsync_PreviewMissingFromStorage_IsMadeAgain()
    {
        var row = Row("f1");
        _storedThumbnails.Remove("previews/gdrive/f1");
        GivenDriveFiles(File("f1"));
        GivenRows(row);
        GivenDriveThumbnail();

        var result = await CreateService().SyncAsync();

        result.Thumbnails.Should().Be(1);
        await _blobStorage.Received(1).UploadAsync("previews/gdrive/f1", Arg.Any<Stream>(), "image/jpeg", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SyncAsync_MoreThanTheCap_LeavesTheRestPending()
    {
        _options.MaxThumbnailsPerRun = 2;
        GivenDriveFiles(File("f1"), File("f2"), File("f3"));
        GivenRows();
        GivenDriveThumbnail();

        var result = await CreateService().SyncAsync();

        result.Thumbnails.Should().Be(2);
        result.PendingThumbnails.Should().Be(1);
        await _drive.Received(2).DownloadContentAsync(Arg.Any<DriveFileInfo>(), Arg.Any<CancellationToken>());
        await _blobStorage.Received(2).UploadAsync(
            Arg.Is<string>(n => n.StartsWith("thumbnails/")), Arg.Any<Stream>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SyncAsync_NoDriveThumbnailForPdf_RendersTheFirstPage()
    {
        GivenDriveFiles(File("f1", thumbnailLink: null));
        GivenRows();
        _drive.DownloadThumbnailAsync(Arg.Any<DriveFileInfo>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns((DriveThumbnail?)null);

        await CreateService().SyncAsync();

        await _renderer.Received(1).RenderFirstPageAsync(Arg.Any<Stream>(), 320, RenderedImageFormat.Png, Arg.Any<CancellationToken>());
        await _blobStorage.Received(1).UploadAsync("thumbnails/gdrive/f1", Arg.Any<Stream>(), "image/png", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SyncAsync_NoDriveThumbnailForNonPdf_SkipsRendering()
    {
        var image = File("f1", name: "scan.jpg", thumbnailLink: null) with { MimeType = "image/jpeg" };
        GivenDriveFiles(image);
        GivenRows();
        _drive.DownloadThumbnailAsync(Arg.Any<DriveFileInfo>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns((DriveThumbnail?)null);

        await CreateService().SyncAsync();

        await _drive.DidNotReceiveWithAnyArgs().DownloadContentAsync(default!, default);
        await _blobStorage.DidNotReceiveWithAnyArgs().UploadAsync(default!, default!, default!, default);
    }

    [Fact]
    public async Task SyncAsync_ThumbnailFails_StillMarksReady()
    {
        GivenDriveFiles(File("f1"));
        GivenRows();
        _drive.DownloadThumbnailAsync(Arg.Any<DriveFileInfo>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns<DriveThumbnail?>(_ => throw new HttpRequestException("boom"));

        var result = await CreateService().SyncAsync();

        result.Thumbnails.Should().Be(1);
        await _assets.Received(1).UpdateRangeAsync(
            Arg.Is<IEnumerable<Asset>>(a => a.Single().Status == AssetStatus.Ready && a.Single().ThumbnailBlobName == null),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SyncAsync_FileWithoutMd5_UsesModifiedTimeAsChecksum()
    {
        GivenDriveFiles(File("f1", md5: null));
        GivenRows();
        GivenDriveThumbnail();

        await CreateService().SyncAsync();

        await _assets.Received(1).AddRangeAsync(
            Arg.Is<IEnumerable<Asset>>(a => a.Single().ExternalChecksum == DateTimeOffset.UnixEpoch.UtcDateTime.ToString("O")),
            Arg.Any<CancellationToken>());
    }
}
