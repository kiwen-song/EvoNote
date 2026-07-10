namespace EvoNote.Core;

public interface IPdfPageRenderer
{
    RenderedPage Render(string pdfPath, int pageIndex, double zoom);
}
