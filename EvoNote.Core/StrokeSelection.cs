namespace EvoNote.Core;

public static class StrokeSelection
{
    public static IReadOnlyList<InkStroke> SelectByRectangle(IEnumerable<InkStroke> strokes, StrokeBounds bounds)
    {
        ArgumentNullException.ThrowIfNull(strokes);
        ArgumentNullException.ThrowIfNull(bounds);

        if (bounds.IsEmpty)
        {
            return [];
        }

        return strokes
            .Where(stroke => stroke.GetBounds().Intersects(bounds) || stroke.Points.Any(bounds.Contains))
            .ToArray();
    }

    public static IReadOnlyList<InkStroke> SelectByLasso(IEnumerable<InkStroke> strokes, IReadOnlyList<StrokePoint> polygon)
    {
        ArgumentNullException.ThrowIfNull(strokes);
        ArgumentNullException.ThrowIfNull(polygon);

        if (polygon.Count < 3)
        {
            return [];
        }

        return strokes
            .Where(stroke => stroke.Points.Any(point => ContainsPoint(polygon, point)))
            .ToArray();
    }

    public static bool ContainsPoint(IReadOnlyList<StrokePoint> polygon, StrokePoint point)
    {
        ArgumentNullException.ThrowIfNull(polygon);

        if (polygon.Count < 3)
        {
            return false;
        }

        var inside = false;
        for (var index = 0; index < polygon.Count; index++)
        {
            var previousIndex = index == 0 ? polygon.Count - 1 : index - 1;
            var current = polygon[index];
            var previous = polygon[previousIndex];
            var crosses = current.Y > point.Y != previous.Y > point.Y;
            if (!crosses)
            {
                continue;
            }

            var x = (previous.X - current.X) * (point.Y - current.Y) / (previous.Y - current.Y) + current.X;
            if (point.X < x)
            {
                inside = !inside;
            }
        }

        return inside;
    }
}
