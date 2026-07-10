namespace EvoNote.Core;

public sealed record PageInfo(
    int Index,
    double Width,
    double Height,
    PageTemplate Template = PageTemplate.Blank,
    int? SourcePageIndex = null)
{
    public List<EvoLayer> Layers { get; init; } = [CreateDefaultLayer()];

    public int CurrentLayerIndex { get; set; }

    public string DisplayName => $"第 {Index + 1} 页";

    public static PageInfo A4(int index, PageTemplate template = PageTemplate.Blank)
    {
        return new PageInfo(index, 595, 842, template);
    }

    public PageInfo WithIndex(int index)
    {
        var copy = CopyForIndex(index, newElementIds: false);
        copy.CurrentLayerIndex = CurrentLayerIndex;
        return copy;
    }

    public EvoLayer CurrentLayer
    {
        get
        {
            EnsureLayer();
            CurrentLayerIndex = Math.Clamp(CurrentLayerIndex, 0, Layers.Count - 1);
            return Layers[CurrentLayerIndex];
        }
    }

    public PageBackground Background => Template == PageTemplate.PdfBackground && SourcePageIndex is { } sourcePageIndex
        ? PageBackground.Pdf(sourcePageIndex)
        : PageBackground.Blank(Template);

    public PageInfo CopyForIndex(int index, bool newElementIds)
    {
        var clone = this with
        {
            Index = index,
            Layers = Layers.Select(layer => layer.CloneForPage(index, newElementIds)).ToList()
        };
        clone.CurrentLayerIndex = Math.Clamp(CurrentLayerIndex, 0, Math.Max(0, clone.Layers.Count - 1));
        clone.EnsureLayer();
        return clone;
    }

    public void EnsureLayer()
    {
        if (Layers.Count == 0)
        {
            Layers.Add(CreateDefaultLayer());
            CurrentLayerIndex = 0;
        }
    }

    public static EvoLayer CreateDefaultLayer()
    {
        return new EvoLayer(Guid.NewGuid(), "Layer 1", true, []);
    }
}
