namespace ElectronicLibrary.Application.Interfaces;

public enum RenderedImageFormat
{
    // Lossless; used for small thumbnails.
    Png,

    // Much smaller for scanned pages; used for the large preview.
    Jpeg
}

public interface IPdfPageRenderer
{
    // Renders the first page of a PDF at the given width (height follows the page's aspect ratio). Returns null instead
    // of throwing for a corrupt or unreadable file: a missing image only falls back to a placeholder in the client.
    // The PDF stream is left open, so one download can be rendered several times.
    Task<Stream?> RenderFirstPageAsync(Stream pdf, int width, RenderedImageFormat format, CancellationToken ct = default);
}
