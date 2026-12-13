using ElectronicLibrary.Domain.Common;
using ElectronicLibrary.Domain.Enums;

namespace ElectronicLibrary.Domain.Entities;

public class Asset : BaseEntity<Guid>
{
    public AssetType Type { get; set; }
    public AssetStatus Status { get; set; }
    public AssetSource Source { get; set; }

    // Null for Google Drive assets: the file stays on Drive and only its metadata and thumbnail are kept here.
    public string? BlobName { get; set; }
    public string Title { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public string UploadedBy { get; set; } = string.Empty;
    public string? ThumbnailBlobName { get; set; }

    // A large render of the first page for the click-to-enlarge preview (Google Drive assets only, for now).
    public string? PreviewBlobName { get; set; }

    // Which version of the thumbnail/preview processing produced the images above. Bumping the current version in
    // DriveSyncService makes the sync redo every row once, e.g. after a change in how images are rendered.
    public int RenderVersion { get; set; }

    // Google Drive only: the Drive file id, its webViewLink, a change marker (md5Checksum, or modifiedTime for
    // files without one), and the folder path below the synced root (e.g. "A" or "A/Chopin").
    public string? ExternalId { get; set; }
    public string? ExternalUrl { get; set; }
    public string? ExternalChecksum { get; set; }
    public string? Folder { get; set; }
}
