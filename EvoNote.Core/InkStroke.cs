namespace EvoNote.Core;

public sealed record InkStroke(
    Guid Id,
    int PageIndex,
    InkTool Tool,
    InkColor Color,
    double Width,
    double Opacity,
    IReadOnlyList<StrokePoint> Points)
{
    public static InkStroke Create(int pageIndex, InkTool tool, InkColor color, double width, double opacity, IEnumerable<StrokePoint> points)
    {
        ArgumentNullException.ThrowIfNull(points);

        var pointList = points
            .Select(point => point with { Pressure = StrokePoint.NormalizePressure(point.Pressure) })
            .ToArray();
        if (pageIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(pageIndex), "Page index cannot be negative.");
        }

        if (width <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width), "Stroke width must be greater than zero.");
        }

        if (opacity <= 0 || opacity > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(opacity), "Opacity must be in the range (0, 1].");
        }

        if (pointList.Length == 0)
        {
            throw new ArgumentException("A stroke must contain at least one point.", nameof(points));
        }

        return new InkStroke(Guid.NewGuid(), pageIndex, tool, color, width, opacity, pointList);
    }

    public InkStroke WithPageIndex(int pageIndex)
    {
        if (pageIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(pageIndex), "Page index cannot be negative.");
        }

        return this with { PageIndex = pageIndex };
    }

    public InkStroke MoveBy(double deltaX, double deltaY)
    {
        var movedPoints = Points
            .Select(point => point with { X = point.X + deltaX, Y = point.Y + deltaY })
            .ToArray();

        return this with { Points = movedPoints };
    }

    public InkStroke CopyToPage(int pageIndex, double deltaX = 0, double deltaY = 0)
    {
        if (pageIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(pageIndex), "Page index cannot be negative.");
        }

        var copiedPoints = Points
            .Select(point => point with { X = point.X + deltaX, Y = point.Y + deltaY })
            .ToArray();

        return this with
        {
            Id = Guid.NewGuid(),
            PageIndex = pageIndex,
            Points = copiedPoints
        };
    }

    public StrokeBounds GetBounds()
    {
        var minX = Points.Min(point => point.X);
        var maxX = Points.Max(point => point.X);
        var minY = Points.Min(point => point.Y);
        var maxY = Points.Max(point => point.Y);
        var padding = Width / 2d + 2d;

        return new StrokeBounds(
            Math.Max(0, minX - padding),
            Math.Max(0, minY - padding),
            maxX + padding,
            maxY + padding);
    }
}
