using EvoNote.Core;

namespace EvoNote.Tests;

public sealed class EvoDocumentTests
{
    [Fact]
    public void InsertPage_ShiftsFollowingStrokePageIndexes()
    {
        var stroke = InkStroke.Create(1, InkTool.Pen, InkColor.Black, 2, 1, [new StrokePoint(10, 10)]);
        var document = new EvoDocument(null, null, [PageInfo.A4(0), PageInfo.A4(1)], [stroke]);

        document.InsertPage(1, PageInfo.A4(1, PageTemplate.Grid));

        Assert.Equal([0, 1, 2], document.Pages.Select(page => page.Index));
        Assert.Equal(2, document.Annotations.Strokes[0].PageIndex);
        Assert.Equal(PageTemplate.Grid, document.Pages[1].Template);
    }

    [Fact]
    public void DeletePage_RemovesPageStrokesAndShiftsFollowingStrokes()
    {
        var deleted = InkStroke.Create(1, InkTool.Pen, InkColor.Black, 2, 1, [new StrokePoint(10, 10)]);
        var shifted = InkStroke.Create(2, InkTool.Pen, InkColor.Blue, 2, 1, [new StrokePoint(20, 20)]);
        var document = new EvoDocument(null, null, [PageInfo.A4(0), PageInfo.A4(1), PageInfo.A4(2)], [deleted, shifted]);

        Assert.True(document.DeletePage(1));

        var stroke = Assert.Single(document.Annotations.Strokes);
        Assert.Equal(shifted.Id, stroke.Id);
        Assert.Equal(1, stroke.PageIndex);
    }

    [Fact]
    public void MovePage_ReindexesPagesAndStrokes()
    {
        var first = InkStroke.Create(0, InkTool.Pen, InkColor.Black, 2, 1, [new StrokePoint(10, 10)]);
        var third = InkStroke.Create(2, InkTool.Pen, InkColor.Blue, 2, 1, [new StrokePoint(20, 20)]);
        var document = new EvoDocument(null, null, [PageInfo.A4(0), PageInfo.A4(1), PageInfo.A4(2)], [first, third]);

        document.MovePage(2, 0);

        Assert.Equal([0, 1, 2], document.Pages.Select(page => page.Index));
        Assert.Equal(1, document.Annotations.Strokes.Single(stroke => stroke.Id == first.Id).PageIndex);
        Assert.Equal(0, document.Annotations.Strokes.Single(stroke => stroke.Id == third.Id).PageIndex);
    }

    [Fact]
    public void DuplicatePage_CopiesPageStrokesWithNewIds()
    {
        var stroke = InkStroke.Create(0, InkTool.Pen, InkColor.Black, 2, 1, [new StrokePoint(10, 10)]);
        var document = new EvoDocument(null, null, [PageInfo.A4(0)], [stroke]);

        document.DuplicatePage(0);

        Assert.Equal(2, document.Pages.Count);
        Assert.Equal(2, document.Annotations.Strokes.Count);
        Assert.Contains(document.Annotations.Strokes, item => item.Id == stroke.Id && item.PageIndex == 0);
        Assert.Contains(document.Annotations.Strokes, item => item.Id != stroke.Id && item.PageIndex == 1);
    }

    [Fact]
    public void SetPageTemplate_PreservesPdfSourcePageIndex()
    {
        var document = new EvoDocument("source.pdf", "render.pdf", [new PageInfo(0, 595, 842, PageTemplate.PdfBackground, 4)], []);

        document.SetPageTemplate(0, PageTemplate.Grid);
        document.SetPageTemplate(0, PageTemplate.PdfBackground);

        Assert.Equal(4, document.Pages[0].SourcePageIndex);
        Assert.Equal(PageTemplate.PdfBackground, document.Pages[0].Template);
    }

    [Fact]
    public void ToggleLayerVisibility_ExcludesHiddenLayerFromVisibleStrokes()
    {
        var visible = InkStroke.Create(0, InkTool.Pen, InkColor.Black, 2, 1, [new StrokePoint(10, 10)]);
        var hidden = InkStroke.Create(0, InkTool.Pen, InkColor.Blue, 2, 1, [new StrokePoint(20, 20)]);
        var page = PageInfo.A4(0);
        page.CurrentLayer.Elements.Add(EvoElement.FromStroke(visible));
        var secondLayer = new EvoLayer(Guid.NewGuid(), "Hidden", true, [EvoElement.FromStroke(hidden)]);
        page.Layers.Add(secondLayer);
        var document = new EvoDocument(null, null, [page], []);

        Assert.True(document.ToggleLayerVisibility(0, secondLayer.Id));

        var stroke = Assert.Single(document.GetVisibleStrokes());
        Assert.Equal(visible.Id, stroke.Id);
        Assert.Equal(2, document.GetAllStrokes().Count);
    }
}
