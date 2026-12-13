using ElectronicLibrary.Application.Interfaces;
using ElectronicLibrary.Application.Models;
using ElectronicLibrary.Domain.Entities;
using ElectronicLibrary.Domain.Enums;
using ElectronicLibrary.Infrastructure.Models;
using Microsoft.Extensions.Logging;

namespace ElectronicLibrary.Infrastructure.Services;

// Keeps one Asset row per file in the Google Drive folder tree. The files stay on Drive; only their metadata, a small
// thumbnail and a large first-page preview (both in the assets container) live here. Every run is a full reconciliation (additions, changes and
// removals), so a failed run is repaired by the next one and no sync state has to be stored. The app is a read-only
// consumer: it never changes anything on Drive.
public class DriveSyncService(
    IAssetRepository assets,
    IGoogleDriveClient drive,
    IBlobStorageService blobStorage,
    IPdfPageRenderer pdfRenderer,
    GoogleDriveOptions options,
    ILogger<DriveSyncService> logger) : IDriveSyncService
{
    public const string ThumbnailsPrefix = "thumbnails/gdrive";
    public const string PreviewsPrefix = "previews/gdrive";
    public const string UploadedBy = "Google Drive";

    // Bump to make every row's images be made again once (see Asset.RenderVersion).
    // 1: own high-resolution first-page preview next to Drive's thumbnail.
    public const int CurrentRenderVersion = 1;

    private const int ThumbnailSaveBatchSize = 10;

    public async Task<DriveSyncResult> SyncAsync(CancellationToken ct = default)
    {
        if (options.RootFolder is not { } rootFolder || !options.IsConfigured)
        {
            logger.LogWarning("Google Drive sync skipped: GoogleDrive:FolderUrl or GoogleDrive:ApiKey is not set or invalid");
            return DriveSyncResult.Skipped;
        }

        var files = new Dictionary<string, DriveFileInfo>();
        await foreach (var file in drive.ListFilesRecursiveAsync(rootFolder, ct))
            files.TryAdd(file.Id, file);

        var rows = await assets.GetBySourceIncludingDeletedAsync(AssetSource.GoogleDrive, ct);
        var rowsById = rows
            .Where(r => r.ExternalId is not null)
            .ToDictionary(r => r.ExternalId!);

        var added = new List<Asset>();
        var updated = new List<Asset>();

        foreach (var file in files.Values)
        {
            if (!rowsById.TryGetValue(file.Id, out var row))
            {
                added.Add(CreateAsset(file));
                continue;
            }

            if (ApplyChanges(row, file))
                updated.Add(row);
        }

        // Drive is the source of truth: files gone from it lose their metadata here (soft delete) and their thumbnail,
        // even when that is every file. Nothing is ever deleted on Drive: the app only has read-only access and is a
        // pure consumer of the folder. A failed listing throws before this point, so it never empties the library.
        var removed = rows.Where(r => r.IsActive && (r.ExternalId is null || !files.ContainsKey(r.ExternalId))).ToList();

        if (added.Count > 0)
            await assets.AddRangeAsync(added, ct);
        if (updated.Count > 0)
            await assets.UpdateRangeAsync(updated, ct);
        if (removed.Count > 0)
            await RemoveAsync(removed, ct);

        var missing = await RequeueStaleImagesAsync(rows, ct);

        var (thumbnails, pending) = await ProcessPendingAsync(rows.Concat(added), files, ct);

        var result = new DriveSyncResult(added.Count, updated.Count, removed.Count, thumbnails, pending);
        logger.LogInformation(
            "Google Drive sync: {Files} files, {Added} added, {Updated} updated, {Removed} removed, " +
            "{Missing} requeued for missing or outdated images, {Thumbnails} processed, {Pending} still pending",
            files.Count, result.Added, result.Updated, result.Removed, missing, result.Thumbnails,
            result.PendingThumbnails);
        return result;
    }

    // Rows whose images have to be made again: they come from an older RenderVersion, or their blobs are gone because
    // storage was reset (a local Azurite without a volume, a new account) while the database was kept. One listing per
    // prefix per run finds them, so the list never keeps pointing at images that don't exist.
    private async Task<int> RequeueStaleImagesAsync(List<Asset> rows, CancellationToken ct)
    {
        var thumbnails = await blobStorage.ListBlobNamesAsync($"{ThumbnailsPrefix}/", ct);
        var previews = await blobStorage.ListBlobNamesAsync($"{PreviewsPrefix}/", ct);

        var stale = rows
            .Where(r => r.IsActive && r.Status == AssetStatus.Ready)
            .Where(r => r.RenderVersion < CurrentRenderVersion
                || (r.ThumbnailBlobName is { } thumbnail && !thumbnails.Contains(thumbnail))
                || (r.PreviewBlobName is { } preview && !previews.Contains(preview)))
            .ToList();
        if (stale.Count == 0)
            return 0;

        foreach (var row in stale)
            row.Status = AssetStatus.Pending;

        await assets.UpdateRangeAsync(stale, ct);
        return stale.Count;
    }

    private static Asset CreateAsset(DriveFileInfo file) => new()
    {
        Type = AssetType.Score,
        Status = AssetStatus.Pending,
        Source = AssetSource.GoogleDrive,
        ExternalId = file.Id,
        ExternalUrl = file.WebViewLink,
        ExternalChecksum = ChecksumOf(file),
        Folder = NullIfEmpty(file.FolderPath),
        Title = file.Name,
        ContentType = file.MimeType,
        SizeBytes = file.Size ?? 0,
        UploadedBy = UploadedBy
    };

    // Returns whether anything changed. New content (or a revived row) also queues the thumbnail again.
    private static bool ApplyChanges(Asset row, DriveFileInfo file)
    {
        var checksum = ChecksumOf(file);
        var contentChanged = !row.IsActive || row.ExternalChecksum != checksum;
        var folder = NullIfEmpty(file.FolderPath);

        var metadataChanged = row.Title != file.Name
            || row.Folder != folder
            || row.ExternalUrl != file.WebViewLink
            || row.ContentType != file.MimeType
            || row.SizeBytes != (file.Size ?? 0);

        if (!contentChanged && !metadataChanged)
            return false;

        row.IsActive = true;
        row.Title = file.Name;
        row.Folder = folder;
        row.ExternalUrl = file.WebViewLink;
        row.ContentType = file.MimeType;
        row.SizeBytes = file.Size ?? 0;

        if (contentChanged)
        {
            row.ExternalChecksum = checksum;
            row.Status = AssetStatus.Pending;
        }

        return true;
    }

    private async Task RemoveAsync(List<Asset> removed, CancellationToken ct)
    {
        foreach (var row in removed)
        {
            foreach (var blob in new[] { row.ThumbnailBlobName, row.PreviewBlobName }.OfType<string>())
                await blobStorage.DeleteIfExistsAsync(blob, ct);

            row.ThumbnailBlobName = null;
            row.PreviewBlobName = null;
        }

        await assets.DeleteRangeAsync(removed, ct);
    }

    private async Task<(int Processed, int Remaining)> ProcessPendingAsync(
        IEnumerable<Asset> candidates,
        IReadOnlyDictionary<string, DriveFileInfo> files,
        CancellationToken ct)
    {
        var pending = candidates
            .Where(a => a.IsActive && a.Status == AssetStatus.Pending && a.ExternalId is not null && files.ContainsKey(a.ExternalId))
            .OrderBy(a => a.CreateDate)
            .ToList();

        var batch = new List<Asset>();
        var processed = 0;

        foreach (var asset in pending.Take(Math.Max(0, options.MaxThumbnailsPerRun)))
        {
            (asset.ThumbnailBlobName, asset.PreviewBlobName) = await CreateImagesAsync(files[asset.ExternalId!], ct);

            // Ready either way: a missing thumbnail falls back to the placeholder icon, and a missing preview to the
            // thumbnail, as for uploads. The version is recorded either way, so a file that can't be rendered isn't
            // retried on every run; new content on Drive queues it again.
            asset.RenderVersion = CurrentRenderVersion;
            asset.Status = AssetStatus.Ready;
            batch.Add(asset);
            processed++;

            // Saved in small batches, so a run that hits the function timeout keeps the work it did.
            if (batch.Count == ThumbnailSaveBatchSize)
            {
                await assets.UpdateRangeAsync(batch, ct);
                batch.Clear();
            }
        }

        if (batch.Count > 0)
            await assets.UpdateRangeAsync(batch, ct);

        return (processed, pending.Count - processed);
    }

    // The preview is rendered from the PDF itself: Drive's own thumbnails top out at a size that is blurry when
    // enlarged. The list thumbnail stays Drive's (no rendering needed), unless Drive has none yet. Each part fails on
    // its own, so a broken preview doesn't cost the thumbnail.
    private async Task<(string? Thumbnail, string? Preview)> CreateImagesAsync(DriveFileInfo file, CancellationToken ct)
    {
        MemoryStream? pdf = null;
        try
        {
            if (IsPdf(file))
            {
                pdf = await TryAsync(file, "download", async () =>
                {
                    await using var content = await drive.DownloadContentAsync(file, ct);
                    var copy = new MemoryStream();
                    await content.CopyToAsync(copy, ct);
                    return copy;
                });
            }

            var preview = pdf is null
                ? null
                : await TryAsync(file, "preview", () => RenderAndUploadAsync(
                    pdf, options.PreviewWidth, RenderedImageFormat.Jpeg, $"{PreviewsPrefix}/{file.Id}", ct));

            var thumbnail = await TryAsync(file, "thumbnail", async () =>
            {
                var thumbnailBlobName = $"{ThumbnailsPrefix}/{file.Id}";
                var fromDrive = await drive.DownloadThumbnailAsync(file, options.ThumbnailSize, ct);
                if (fromDrive is not null)
                {
                    await using (fromDrive.Content)
                        await blobStorage.UploadAsync(thumbnailBlobName, fromDrive.Content, fromDrive.ContentType, ct);
                    return thumbnailBlobName;
                }

                // Drive generates thumbnails lazily, so a freshly added file may not have one yet.
                return pdf is null
                    ? null
                    : await RenderAndUploadAsync(pdf, options.ThumbnailSize, RenderedImageFormat.Png, thumbnailBlobName, ct);
            });

            return (thumbnail, preview);
        }
        finally
        {
            if (pdf is not null)
                await pdf.DisposeAsync();
        }
    }

    private async Task<string?> RenderAndUploadAsync(
        Stream pdf, int width, RenderedImageFormat format, string blobName, CancellationToken ct)
    {
        await using var image = await pdfRenderer.RenderFirstPageAsync(pdf, width, format, ct);
        if (image is null)
            return null;

        await blobStorage.UploadAsync(blobName, image, format == RenderedImageFormat.Jpeg ? "image/jpeg" : "image/png", ct);
        return blobName;
    }

    private async Task<T?> TryAsync<T>(DriveFileInfo file, string what, Func<Task<T?>> action) where T : class
    {
        try
        {
            return await action();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "{What} for Drive file {FileId} ({Name}) failed", what, file.Id, file.Name);
            return null;
        }
    }

    private static bool IsPdf(DriveFileInfo file) =>
        string.Equals(file.MimeType, "application/pdf", StringComparison.OrdinalIgnoreCase)
        || file.Name.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase);

    // md5Checksum is missing for some files; modifiedTime is the next best change marker.
    private static string? ChecksumOf(DriveFileInfo file) =>
        file.Md5Checksum ?? file.ModifiedTime?.UtcDateTime.ToString("O");

    private static string? NullIfEmpty(string value) => value.Length == 0 ? null : value;
}
