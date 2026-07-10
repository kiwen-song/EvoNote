using EvoNote.Core;
using EvoNote.Infrastructure;

namespace EvoNote.Tests;

public sealed class NoteDocumentRepositoryTests
{
    [Fact]
    public async Task SaveAndLoad_RoundTripsLayersAndElements()
    {
        var repository = new NoteDocumentRepository();
        var path = Path.Combine(Path.GetTempPath(), $"evonote-project-{Guid.NewGuid():N}.evonote");
        var stroke = InkStroke.Create(0, InkTool.Pen, InkColor.Black, 2, 1, [new StrokePoint(10, 10), new StrokePoint(20, 20)]);
        var page = PageInfo.A4(0, PageTemplate.Grid);
        page.CurrentLayer.Elements.Add(EvoElement.FromStroke(stroke));
        page.CurrentLayer.Elements.Add(EvoElement.CreateText(0, "Hello", 40, 50, 120, 32, "Segoe UI", 14, InkColor.Blue));
        page.CurrentLayer.Elements.Add(EvoElement.CreateShape(0, ShapeKind.Rectangle, new StrokePoint(60, 60), new StrokePoint(160, 120), InkColor.Red, 2, 1));
        var document = new EvoDocument(null, null, [page], []);

        try
        {
            await repository.SaveAsync(document, path);
            var loaded = await repository.LoadAsync(path);

            Assert.Equal(path, loaded.ProjectPath);
            var loadedPage = Assert.Single(loaded.Pages);
            Assert.Equal(PageTemplate.Grid, loadedPage.Template);
            var loadedLayer = Assert.Single(loadedPage.Layers);
            Assert.Equal(3, loadedLayer.Elements.Count);
            Assert.Single(loaded.Annotations.Strokes);
            Assert.Contains(loadedLayer.Elements, element => element.Type == EvoElementType.Text);
            Assert.Contains(loadedLayer.Elements, element => element.Type == EvoElementType.Shape);
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }
}
