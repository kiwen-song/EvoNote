using Docnet.Core;
using Docnet.Core.Models;
using EvoNote.Core;

namespace EvoNote.Infrastructure;

public sealed class PdfPageRenderer : IPdfPageRenderer
{
    public RenderedPage Render(string pdfPath, int pageIndex, double zoom)
    {
        if (string.IsNullOrWhiteSpace(pdfPath))
        {
            throw new ArgumentException("PDF path is required.", nameof(pdfPath));
        }

        if (pageIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(pageIndex), "Page index cannot be negative.");
        }

        if (zoom <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(zoom), "Zoom must be greater than zero.");
        }

        using var reader = DocLib.Instance.GetDocReader(pdfPath, new PageDimensions(zoom));
        if (pageIndex >= reader.GetPageCount())
        {
            throw new ArgumentOutOfRangeException(nameof(pageIndex), "Page index is outside the PDF page range.");
        }

        using var pageReader = reader.GetPageReader(pageIndex);
        var width = pageReader.GetPageWidth();
        var height = pageReader.GetPageHeight();
        var pixels = pageReader.GetImage(RenderFlags.RenderAnnotations);
        return new RenderedPage(pageIndex, width, height, pixels);
    }
}
