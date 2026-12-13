using System.Text.RegularExpressions;

namespace ElectronicLibrary.Application.Models;

// A Google Drive folder as its share link identifies it. Folders shared by link before 2021 also need their
// resource key, which the link carries as ?resourcekey=...; without it Drive answers 404 to anyone outside the
// folder's sharing list.
public partial record DriveFolderLink(string Id, string? ResourceKey)
{
    // Accepts a share link (https://drive.google.com/drive/folders/<id>?resourcekey=<key>, also with /u/0/ or other
    // query parameters) or a bare folder id.
    public static DriveFolderLink? TryParse(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        value = value.Trim();
        if (BareId().IsMatch(value))
            return new DriveFolderLink(value, null);

        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri))
            return null;

        var id = FolderPath().Match(uri.AbsolutePath);
        if (!id.Success)
            return null;

        var resourceKey = uri.Query.TrimStart('?')
            .Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(part => part.Split('=', 2))
            .Where(part => part.Length == 2 && part[0].Equals("resourcekey", StringComparison.OrdinalIgnoreCase))
            .Select(part => Uri.UnescapeDataString(part[1]))
            .FirstOrDefault(key => key.Length > 0);

        return new DriveFolderLink(id.Groups[1].Value, resourceKey);
    }

    [GeneratedRegex("^[A-Za-z0-9_-]{10,}$")]
    private static partial Regex BareId();

    [GeneratedRegex("/folders/([A-Za-z0-9_-]+)")]
    private static partial Regex FolderPath();
}
