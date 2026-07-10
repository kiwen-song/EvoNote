using EvoNote.Core;

namespace EvoNote.Tests;

public sealed class CoordinateMapperTests
{
    [Fact]
    public void ScreenToPdf_FlipsYAxisAndAppliesZoom()
    {
        var page = new PageInfo(0, 100, 200);

        var pdfPoint = CoordinateMapper.ScreenToPdf(new StrokePoint(50, 40, 0.25d), page, 2);

        Assert.Equal(25, pdfPoint.X);
        Assert.Equal(180, pdfPoint.Y);
        Assert.Equal(0.25d, pdfPoint.Pressure);
    }

    [Fact]
    public void PdfToScreen_IsInverseOfScreenToPdf()
    {
        var page = new PageInfo(0, 595, 842);
        var original = new StrokePoint(128, 256, 0.8d);

        var screen = CoordinateMapper.PdfToScreen(original, page, 1.75);
        var roundTrip = CoordinateMapper.ScreenToPdf(screen, page, 1.75);

        Assert.Equal(original.X, roundTrip.X, 4);
        Assert.Equal(original.Y, roundTrip.Y, 4);
        Assert.Equal(original.Pressure, roundTrip.Pressure);
    }
}
