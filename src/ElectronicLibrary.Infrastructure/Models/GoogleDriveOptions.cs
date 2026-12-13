using ElectronicLibrary.Application.Models;

namespace ElectronicLibrary.Infrastructure.Models;

public class GoogleDriveOptions
{
    // The folder's share link, as copied from Drive (with ?resourcekey=... if it has one), or a bare folder id.
    // The folder must be shared as "anyone with the link can view".
    public string? FolderUrl { get; set; }

    // A Google Cloud API key restricted to the Google Drive API. It only identifies the app to Google; access comes
    // from the link. Keep it out of the repo anyway (user secrets / Key Vault), since quota is billed to it.
    public string? ApiKey { get; set; }

    // Caps the image work per run (each file is downloaded once to render its preview), so the first import spreads
    // over several runs instead of hitting the function timeout.
    public int MaxThumbnailsPerRun { get; set; } = 100;

    // Longest side of the list thumbnail, in pixels. The list shows it at about 64-80px, so this covers 2x screens.
    public int ThumbnailSize { get; set; } = 320;

    // Width of the rendered first-page preview, in pixels. Sharp at most of a screen's height on 2x displays.
    public int PreviewWidth { get; set; } = 1600;

    public DriveFolderLink? RootFolder => DriveFolderLink.TryParse(FolderUrl);

    public bool IsConfigured => RootFolder is not null && !string.IsNullOrWhiteSpace(ApiKey);
}
