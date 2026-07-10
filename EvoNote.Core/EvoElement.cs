namespace EvoNote.Core;

public sealed record EvoElement(
    Guid Id,
    EvoElementType Type,
    InkStroke? Stroke = null,
    TextElementData? Text = null,
    ImageElementData? Image = null,
    ShapeElementData? Shape = null)
{
    public static EvoElement FromStroke(InkStroke stroke)
    {
        ArgumentNullException.ThrowIfNull(stroke);

        return new EvoElement(stroke.Id, EvoElementType.Stroke, Stroke: stroke);
    }

    public static EvoElement CreateText(int pageIndex, string text, double x, double y, double width, double height, string fontFamily, double fontSize, InkColor color)
    {
        if (pageIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(pageIndex), "Page index cannot be negative.");
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            throw new ArgumentException("Text cannot be empty.", nameof(text));
        }

        return new EvoElement(
            Guid.NewGuid(),
            EvoElementType.Text,
            Text: new TextElementData(pageIndex, text, x, y, width, height, fontFamily, fontSize, color));
    }

    public static EvoElement CreateShape(int pageIndex, ShapeKind kind, StrokePoint start, StrokePoint end, InkColor color, double width, double opacity)
    {
        if (pageIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(pageIndex), "Page index cannot be negative.");
        }

        return new EvoElement(
            Guid.NewGuid(),
            EvoElementType.Shape,
            Shape: new ShapeElementData(pageIndex, kind, start, end, color, width, opacity));
    }

    public static EvoElement CreateImage(int pageIndex, string assetName, double x, double y, double width, double height, double opacity = 1d)
    {
        if (pageIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(pageIndex), "Page index cannot be negative.");
        }

        if (string.IsNullOrWhiteSpace(assetName))
        {
            throw new ArgumentException("Image asset name is required.", nameof(assetName));
        }

        return new EvoElement(
            Guid.NewGuid(),
            EvoElementType.Image,
            Image: new ImageElementData(pageIndex, assetName, x, y, width, height, Math.Clamp(opacity, 0.05d, 1d)));
    }

    public int PageIndex => Type switch
    {
        EvoElementType.Stroke => Stroke?.PageIndex ?? 0,
        EvoElementType.Text => Text?.PageIndex ?? 0,
        EvoElementType.Image => Image?.PageIndex ?? 0,
        EvoElementType.Shape => Shape?.PageIndex ?? 0,
        _ => 0
    };

    public EvoElement WithPageIndex(int pageIndex)
    {
        if (pageIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(pageIndex), "Page index cannot be negative.");
        }

        return Type switch
        {
            EvoElementType.Stroke when Stroke is not null => this with { Stroke = Stroke.WithPageIndex(pageIndex) },
            EvoElementType.Text when Text is not null => this with { Text = Text with { PageIndex = pageIndex } },
            EvoElementType.Image when Image is not null => this with { Image = Image with { PageIndex = pageIndex } },
            EvoElementType.Shape when Shape is not null => this with { Shape = Shape with { PageIndex = pageIndex } },
            _ => this
        };
    }

    public EvoElement CloneForPage(int pageIndex, bool newId)
    {
        var clone = WithPageIndex(pageIndex);
        if (!newId)
        {
            return clone;
        }

        return clone.Type == EvoElementType.Stroke && clone.Stroke is not null
            ? FromStroke(clone.Stroke.CopyToPage(pageIndex))
            : clone with { Id = Guid.NewGuid() };
    }
}

public enum EvoElementType
{
    Stroke,
    Text,
    Image,
    Shape
}

public enum ShapeKind
{
    Line,
    Arrow,
    Rectangle,
    Ellipse
}

public sealed record TextElementData(
    int PageIndex,
    string Text,
    double X,
    double Y,
    double Width,
    double Height,
    string FontFamily,
    double FontSize,
    InkColor Color);

public sealed record ImageElementData(
    int PageIndex,
    string AssetName,
    double X,
    double Y,
    double Width,
    double Height,
    double Opacity);

public sealed record ShapeElementData(
    int PageIndex,
    ShapeKind Kind,
    StrokePoint Start,
    StrokePoint End,
    InkColor Color,
    double Width,
    double Opacity);
