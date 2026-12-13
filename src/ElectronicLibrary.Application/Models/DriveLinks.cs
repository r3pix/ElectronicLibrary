namespace ElectronicLibrary.Application.Models;

public static class DriveLinks
{
    // A direct download of a Drive file shared by link: Drive answers with the file as an attachment. A file with its
    // own resource key needs it here too, or Drive serves an HTML page instead of the file; the stored view link
    // carries the key when the file has one (GoogleDriveClient adds it).
    public static string DownloadUrl(string fileId, string? viewUrl)
    {
        var url = $"https://drive.google.com/uc?export=download&id={Uri.EscapeDataString(fileId)}";
        var resourceKey = ResourceKeyOf(viewUrl);
        return resourceKey is null ? url : $"{url}&resourcekey={Uri.EscapeDataString(resourceKey)}";
    }

    private static string? ResourceKeyOf(string? url)
    {
        if (url is null || !Uri.TryCreate(url, UriKind.Absolute, out var uri))
            return null;

        return uri.Query.TrimStart('?')
            .Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(part => part.Split('=', 2))
            .Where(part => part.Length == 2 && part[0].Equals("resourcekey", StringComparison.OrdinalIgnoreCase))
            .Select(part => Uri.UnescapeDataString(part[1]))
            .FirstOrDefault(key => key.Length > 0);
    }
}
