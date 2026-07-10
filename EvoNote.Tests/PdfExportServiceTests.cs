using EvoNote.Core;
using EvoNote.Infrastructure;
using iText.Kernel.Pdf;

namespace EvoNote.Tests;

public sealed class PdfExportServiceTests
{
    [Fact]
    public async Task ExportAsync_WritesReadablePdfWithTextAndShapeElements()
    {
        var exportService = new PdfExportService();
        var path = Path.Combine(Path.GetTempPath(), $"evonote-export-{Guid.NewGuid():N}.pdf");
        var page = PageInfo.A4(0, PageTemplate.Blank);
        page.CurrentLayer.Elements.Add(EvoElement.CreateText(0, "Exported", 72, 720, 160, 24, "Segoe UI", 14, InkColor.Black));
        page.CurrentLayer.Elements.Add(EvoElement.CreateShape(0, ShapeKind.Rectangle, new StrokePoint(72, 650), new StrokePoint(180, 700), InkColor.Red, 2, 1));
        var document = new EvoDocument(null, null, [page], []);

        try
        {
            await exportService.ExportAsync(document, path);

            using var reader = new PdfReader(path);
            using var pdf = new PdfDocument(reader);
            Assert.Equal(1, pdf.GetNumberOfPages());
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }

            if (File.Exists(path + ".bak"))
            {
                File.Delete(path + ".bak");
            }
        }
    }
}
