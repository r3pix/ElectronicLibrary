using ElectronicLibrary.Application.Models;

namespace ElectronicLibrary.Application.Interfaces;

// Read-only access to a Drive folder shared by link ("anyone with the link can view"). No Google account is
// involved: requests carry only an API key, which identifies the app to Google but unlocks nothing.
public interface IGoogleDriveClient
{
    // Every non-folder file below the root folder, at any depth. Google-native documents and shortcuts are skipped.
    IAsyncEnumerable<DriveFileInfo> ListFilesRecursiveAsync(DriveFolderLink root, CancellationToken ct = default);

    // The thumbnail Drive generated for the file, or null when it has none or won't serve it.
    Task<DriveThumbnail?> DownloadThumbnailAsync(DriveFileInfo file, int size, CancellationToken ct = default);

    Task<Stream> DownloadContentAsync(DriveFileInfo file, CancellationToken ct = default);
}
