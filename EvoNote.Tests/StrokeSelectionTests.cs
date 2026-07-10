using EvoNote.Core;

namespace EvoNote.Tests;

public sealed class StrokeSelectionTests
{
    [Fact]
    public void SelectByRectangle_ReturnsIntersectingStrokes()
    {
        var inside = InkStroke.Create(0, InkTool.Pen, InkColor.Black, 2, 1, [new StrokePoint(10, 10), new StrokePoint(20, 20)]);
        var outside = InkStroke.Create(0, InkTool.Pen, InkColor.Blue, 2, 1, [new StrokePoint(80, 80), new StrokePoint(90, 90)]);

        var selected = StrokeSelection.SelectByRectangle([inside, outside], new StrokeBounds(0, 0, 30, 30));

        var stroke = Assert.Single(selected);
        Assert.Equal(inside.Id, stroke.Id);
    }

    [Fact]
    public void SelectByLasso_ReturnsStrokesWithPointsInsidePolygon()
    {
        var inside = InkStroke.Create(0, InkTool.Pen, InkColor.Black, 2, 1, [new StrokePoint(10, 10), new StrokePoint(20, 20)]);
        var outside = InkStroke.Create(0, InkTool.Pen, InkColor.Blue, 2, 1, [new StrokePoint(80, 80), new StrokePoint(90, 90)]);
        var lasso = new[]
        {
            new StrokePoint(0, 0),
            new StrokePoint(40, 0),
            new StrokePoint(40, 40),
            new StrokePoint(0, 40)
        };

        var selected = StrokeSelection.SelectByLasso([inside, outside], lasso);

        var stroke = Assert.Single(selected);
        Assert.Equal(inside.Id, stroke.Id);
    }
}
