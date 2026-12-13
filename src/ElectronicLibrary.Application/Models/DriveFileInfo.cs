namespace ElectronicLibrary.Application.Models;

// A file found under the synced Google Drive folder. FolderPath is relative to the root folder ("A", "A/Chopin").
// ResourceKeys is what Drive needs in the X-Goog-Drive-Resource-Keys header to serve this file to someone who only
// has the link ("<id>/<key>" pairs for the file and the folders above it); null when none of them has a key.
public record DriveFileInfo(
    string Id,
    string Name,
    string MimeType,
    string FolderPath,
    long? Size,
    string? Md5Checksum,
    DateTimeOffset? ModifiedTime,
    string? ThumbnailLink,
    string? WebViewLink,
    string? ResourceKeys = null);

public record DriveThumbnail(Stream Content, string ContentType);
