namespace EvoNote.Core;

public sealed class EvoLayer
{
    public EvoLayer()
    {
    }

    public EvoLayer(Guid id, string name, bool isVisible, IEnumerable<EvoElement> elements)
    {
        Id = id;
        Name = string.IsNullOrWhiteSpace(name) ? "Layer" : name;
        IsVisible = isVisible;
        Elements.AddRange(elements);
    }

    public Guid Id { get; set; } = Guid.NewGuid();

    public string Name { get; set; } = "Layer";

    public bool IsVisible { get; set; } = true;

    public List<EvoElement> Elements { get; } = [];

    public EvoLayer CloneForPage(int pageIndex, bool newElementIds)
    {
        return new EvoLayer(
            Guid.NewGuid(),
            Name,
            IsVisible,
            Elements.Select(element => element.CloneForPage(pageIndex, newElementIds)));
    }
}
