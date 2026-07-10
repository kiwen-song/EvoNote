using EvoNote.Core;

namespace EvoNote.Tests;

public sealed class InkStrokeTests
{
    [Fact]
    public void Create_NormalizesPressure()
    {
        var stroke = InkStroke.Create(
            0,
            InkTool.Pen,
            InkColor.Black,
            2,
            1,
            [new StrokePoint(1, 1, -10), new StrokePoint(2, 2, 10)]);

        Assert.Equal(0.05d, stroke.Points[0].Pressure);
        Assert.Equal(1d, stroke.Points[1].Pressure);
    }
}
