using EvoNote.Core;
using EvoNote.Infrastructure;

namespace EvoNote.Tests;

public sealed class PdfAnnotationRepositoryTests
{
    [Fact]
    public async Task SaveAndLoad_RoundTripsEvoNoteInkAnnotation()
    {
        var repository = new PdfAnnotationRepository();
        var path = Path.Combine(Path.GetTempPath(), $"evonote-test-{Guid.NewGuid():N}.pdf");
        var pages = new[] { PageInfo.A4(0) };
        var stroke = InkStroke.Create(
            0,
            InkTool.Highlighter,
            InkColor.Yellow,
            8,
            0.35,
            [new StrokePoint(100, 100, 0.2d), new StrokePoint(160, 180, 0.7d), new StrokePoint(220, 120, 1d)]);

        try
        {
            await repository.SaveAsync(null, path, pages, [stroke]);
            var loadResult = await repository.LoadAsync(path);

            Assert.Single(loadResult.Pages);
            var loadedStroke = Assert.Single(loadResult.Strokes);
            Assert.Equal(stroke.Id, loadedStroke.Id);
            Assert.Equal(stroke.Tool, loadedStroke.Tool);
            Assert.Equal(stroke.Points.Count, loadedStroke.Points.Count);
            Assert.Equal(stroke.Width, loadedStroke.Width, 2);
            Assert.Equal(stroke.Opacity, loadedStroke.Opacity, 2);
            Assert.Equal(stroke.Points.Select(point => point.Pressure), loadedStroke.Points.Select(point => point.Pressure));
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

    [Fact]
    public async Task SaveAndLoad_RoundTripsTemplatePagesAsPdfBackground()
    {
        var repository = new PdfAnnotationRepository();
        var path = Path.Combine(Path.GetTempPath(), $"evonote-template-test-{Guid.NewGuid():N}.pdf");
        var pages = new[]
        {
            PageInfo.A4(0, PageTemplate.Ruled),
            PageInfo.A4(1, PageTemplate.Grid),
            PageInfo.A4(2, PageTemplate.DotGrid)
        };

        try
        {
            await repository.SaveAsync(null, path, pages, []);
            var loadResult = await repository.LoadAsync(path);

            Assert.Equal(3, loadResult.Pages.Count);
            Assert.All(loadResult.Pages, page => Assert.Equal(PageTemplate.PdfBackground, page.Template));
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
