using EvoNote.Core;
using EvoNote.Infrastructure;

namespace EvoNote.Tests;

public sealed class PdfPageRendererTests
{
    [Fact]
    public async Task Render_ReturnsBgraPixelsForSavedPdf()
    {
        var repository = new PdfAnnotationRepository();
        var renderer = new PdfPageRenderer();
        var path = Path.Combine(Path.GetTempPath(), $"evonote-render-{Guid.NewGuid():N}.pdf");

        try
        {
            await repository.SaveAsync(null, path, [PageInfo.A4(0)], []);

            var rendered = renderer.Render(path, 0, 1);

            Assert.True(rendered.Width > 0);
            Assert.True(rendered.Height > 0);
            Assert.Equal(rendered.Width * rendered.Height * 4, rendered.BgraPixels.Length);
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
