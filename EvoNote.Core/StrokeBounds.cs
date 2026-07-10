namespace EvoNote.Core;

public sealed record StrokeBounds(double Left, double Bottom, double Right, double Top)
{
    public bool IsEmpty => Right <= Left || Top <= Bottom;

    public bool Contains(StrokePoint point)
    {
        return point.X >= Left &&
            point.X <= Right &&
            point.Y >= Bottom &&
            point.Y <= Top;
    }

    public bool Intersects(StrokeBounds other)
    {
        ArgumentNullException.ThrowIfNull(other);

        return !IsEmpty &&
            !other.IsEmpty &&
            Left <= other.Right &&
            Right >= other.Left &&
            Bottom <= other.Top &&
            Top >= other.Bottom;
    }

    public static StrokeBounds FromPoints(IEnumerable<StrokePoint> points)
    {
        ArgumentNullException.ThrowIfNull(points);

        var pointList = points.ToArray();
        if (pointList.Length == 0)
        {
            return new StrokeBounds(0, 0, 0, 0);
        }

        return new StrokeBounds(
            pointList.Min(point => point.X),
            pointList.Min(point => point.Y),
            pointList.Max(point => point.X),
            pointList.Max(point => point.Y));
    }
}
