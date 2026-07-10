namespace EvoNote.Core;

public static class CoordinateMapper
{
    public static StrokePoint ScreenToPdf(StrokePoint screenPoint, PageInfo page, double zoom)
    {
        ArgumentNullException.ThrowIfNull(page);

        if (zoom <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(zoom), "Zoom must be greater than zero.");
        }

        var x = Clamp(screenPoint.X / zoom, 0, page.Width);
        var y = Clamp(page.Height - screenPoint.Y / zoom, 0, page.Height);
        return new StrokePoint(x, y, screenPoint.Pressure);
    }

    public static StrokePoint PdfToScreen(StrokePoint pdfPoint, PageInfo page, double zoom)
    {
        ArgumentNullException.ThrowIfNull(page);

        if (zoom <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(zoom), "Zoom must be greater than zero.");
        }

        var x = Clamp(pdfPoint.X, 0, page.Width) * zoom;
        var y = (page.Height - Clamp(pdfPoint.Y, 0, page.Height)) * zoom;
        return new StrokePoint(x, y, pdfPoint.Pressure);
    }

    private static double Clamp(double value, double minimum, double maximum)
    {
        if (value < minimum)
        {
            return minimum;
        }

        return value > maximum ? maximum : value;
    }
}
