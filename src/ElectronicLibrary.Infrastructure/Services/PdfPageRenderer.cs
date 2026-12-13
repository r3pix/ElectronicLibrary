using ElectronicLibrary.Application.Interfaces;
using PDFtoImage;
using SkiaSharp;

namespace ElectronicLibrary.Infrastructure.Services;

public class PdfPageRenderer : IPdfPageRenderer
{
    private const int JpegQuality = 85;

    public async Task<Stream?> RenderFirstPageAsync(Stream pdf, int width, RenderedImageFormat format, CancellationToken ct = default)
    {
        try
        {
            // PDFium needs a seekable stream; blob and HTTP streams aren't always.
            var source = pdf;
            if (!pdf.CanSeek)
            {
                source = new MemoryStream();
                await pdf.CopyToAsync(source, ct);
            }

            source.Position = 0;

            // PDFtoImage's [SupportedOSPlatform] list is exactly Windows/Linux/macOS — the analyzer just
            // can't see that because this project targets net10.0, not a platform-suffixed TFM.
#pragma warning disable CA1416
            using var bitmap = Conversion.ToImage(
                source,
                page: 0,
                leaveOpen: true,
                password: null,
                options: new RenderOptions(Width: width, WithAspectRatio: true, BackgroundColor: SKColors.White));
#pragma warning restore CA1416

            using var data = bitmap.Encode(
                format == RenderedImageFormat.Jpeg ? SKEncodedImageFormat.Jpeg : SKEncodedImageFormat.Png,
                format == RenderedImageFormat.Jpeg ? JpegQuality : 100);

            var image = new MemoryStream();
            data.SaveTo(image);
            image.Position = 0;
            return image;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return null;
        }
    }
}
