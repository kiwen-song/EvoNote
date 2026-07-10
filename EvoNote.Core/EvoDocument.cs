namespace EvoNote.Core;

public sealed class EvoDocument
{
    public const PageTemplate DefaultBlankTemplate = PageTemplate.Ruled;

    public EvoDocument(string? sourcePath, string? renderPath, IEnumerable<PageInfo> pages, IEnumerable<InkStroke> strokes)
    {
        SourcePath = sourcePath;
        PdfSourcePath = sourcePath;
        RenderPath = renderPath;
        Pages.AddRange(pages);
        foreach (var page in Pages)
        {
            page.EnsureLayer();
        }

        var strokeList = strokes.ToArray();
        if (strokeList.Length > 0)
        {
            AddStrokeElementsToLayers(strokeList);
        }

        LoadAnnotationsFromLayers();
    }

    public string? SourcePath { get; set; }

    public string? ProjectPath { get; set; }

    public string? PdfSourcePath { get; set; }

    public string? RenderPath { get; set; }

    public List<PageInfo> Pages { get; } = [];

    public AnnotationSession Annotations { get; } = new();

    public bool HasSourceFile => !string.IsNullOrWhiteSpace(SourcePath);

    public bool HasProjectFile => !string.IsNullOrWhiteSpace(ProjectPath);

    public bool HasPdfSource => !string.IsNullOrWhiteSpace(PdfSourcePath);

    public bool IsDirty { get; set; }

    public IEnumerable<EvoElement> Elements => Pages.SelectMany(page => page.Layers.SelectMany(layer => layer.Elements));

    public IEnumerable<EvoElement> VisibleElements => Pages.SelectMany(page => page.Layers.Where(layer => layer.IsVisible).SelectMany(layer => layer.Elements));

    public IReadOnlyList<InkStroke> GetAllStrokes()
    {
        return Elements
            .Where(element => element.Type == EvoElementType.Stroke && element.Stroke is not null)
            .Select(element => element.Stroke!)
            .ToArray();
    }

    public IReadOnlyList<InkStroke> GetVisibleStrokes()
    {
        return Pages
            .SelectMany(page => page.Layers.Where(layer => layer.IsVisible))
            .SelectMany(layer => layer.Elements)
            .Where(element => element.Type == EvoElementType.Stroke && element.Stroke is not null)
            .Select(element => element.Stroke!)
            .ToArray();
    }

    public PageInfo AddPage(PageTemplate template = DefaultBlankTemplate)
    {
        return InsertPage(Pages.Count, PageInfo.A4(Pages.Count, template));
    }

    public PageInfo InsertPage(int pageIndex, PageInfo page)
    {
        ArgumentNullException.ThrowIfNull(page);

        if (pageIndex < 0 || pageIndex > Pages.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(pageIndex), "Page index must be inside the document page range.");
        }

        Pages.Insert(pageIndex, page.CopyForIndex(pageIndex, newElementIds: false));
        ReindexPages();
        LoadAnnotationsFromLayers();
        IsDirty = true;
        return Pages[pageIndex];
    }

    public PageInfo DuplicatePage(int pageIndex)
    {
        ValidateExistingPageIndex(pageIndex);

        var insertIndex = pageIndex + 1;
        Pages.Insert(insertIndex, Pages[pageIndex].CopyForIndex(insertIndex, newElementIds: true));
        ReindexPages();
        LoadAnnotationsFromLayers();
        IsDirty = true;
        return Pages[insertIndex];
    }

    public bool DeletePage(int pageIndex)
    {
        ValidateExistingPageIndex(pageIndex);

        if (Pages.Count == 1)
        {
            return false;
        }

        Pages.RemoveAt(pageIndex);
        ReindexPages();
        LoadAnnotationsFromLayers();
        IsDirty = true;
        return true;
    }

    public void MovePage(int fromIndex, int toIndex)
    {
        ValidateExistingPageIndex(fromIndex);
        ValidateExistingPageIndex(toIndex);

        if (fromIndex == toIndex)
        {
            return;
        }

        var order = Enumerable.Range(0, Pages.Count).ToList();
        var moved = order[fromIndex];
        order.RemoveAt(fromIndex);
        order.Insert(toIndex, moved);

        var originalPages = Pages.ToArray();
        Pages.Clear();
        for (var newIndex = 0; newIndex < order.Count; newIndex++)
        {
            Pages.Add(originalPages[order[newIndex]]);
        }

        ReindexPages();
        LoadAnnotationsFromLayers();
        IsDirty = true;
    }

    public void SetPageTemplate(int pageIndex, PageTemplate template)
    {
        ValidateExistingPageIndex(pageIndex);

        Pages[pageIndex] = Pages[pageIndex] with { Template = template };
        ReindexPage(Pages[pageIndex], pageIndex);
        IsDirty = true;
    }

    public void RefreshPdfBackgroundSourceIndexes()
    {
        for (var index = 0; index < Pages.Count; index++)
        {
            if (Pages[index].Template == PageTemplate.PdfBackground)
            {
                Pages[index] = Pages[index] with { SourcePageIndex = index };
            }
        }
    }

    public EvoLayer AddLayer(int pageIndex, string? name = null)
    {
        ValidateExistingPageIndex(pageIndex);

        var page = Pages[pageIndex];
        var layer = new EvoLayer(Guid.NewGuid(), string.IsNullOrWhiteSpace(name) ? $"Layer {page.Layers.Count + 1}" : name, true, []);
        page.Layers.Add(layer);
        page.CurrentLayerIndex = page.Layers.Count - 1;
        IsDirty = true;
        return layer;
    }

    public bool DeleteLayer(int pageIndex, Guid layerId)
    {
        ValidateExistingPageIndex(pageIndex);

        var page = Pages[pageIndex];
        if (page.Layers.Count <= 1)
        {
            return false;
        }

        var index = page.Layers.FindIndex(layer => layer.Id == layerId);
        if (index < 0)
        {
            return false;
        }

        page.Layers.RemoveAt(index);
        page.CurrentLayerIndex = Math.Clamp(page.CurrentLayerIndex, 0, page.Layers.Count - 1);
        LoadAnnotationsFromLayers();
        IsDirty = true;
        return true;
    }

    public bool MoveLayer(int pageIndex, Guid layerId, int offset)
    {
        ValidateExistingPageIndex(pageIndex);

        var page = Pages[pageIndex];
        var index = page.Layers.FindIndex(layer => layer.Id == layerId);
        var target = index + offset;
        if (index < 0 || target < 0 || target >= page.Layers.Count)
        {
            return false;
        }

        var layer = page.Layers[index];
        page.Layers.RemoveAt(index);
        page.Layers.Insert(target, layer);
        page.CurrentLayerIndex = target;
        IsDirty = true;
        return true;
    }

    public bool ToggleLayerVisibility(int pageIndex, Guid layerId)
    {
        ValidateExistingPageIndex(pageIndex);

        var layer = Pages[pageIndex].Layers.FirstOrDefault(item => item.Id == layerId);
        if (layer is null)
        {
            return false;
        }

        layer.IsVisible = !layer.IsVisible;
        LoadAnnotationsFromLayers();
        IsDirty = true;
        return true;
    }

    public bool SelectLayer(int pageIndex, Guid layerId)
    {
        ValidateExistingPageIndex(pageIndex);

        var page = Pages[pageIndex];
        var index = page.Layers.FindIndex(layer => layer.Id == layerId);
        if (index < 0)
        {
            return false;
        }

        page.CurrentLayerIndex = index;
        return true;
    }

    public void AddStroke(InkStroke stroke)
    {
        ArgumentNullException.ThrowIfNull(stroke);
        ValidateExistingPageIndex(stroke.PageIndex);

        Pages[stroke.PageIndex].CurrentLayer.Elements.Add(EvoElement.FromStroke(stroke));
        Annotations.AddStroke(stroke);
        IsDirty = true;
    }

    public bool RemoveStroke(Guid strokeId)
    {
        var removed = RemoveStrokeElements([strokeId]);
        if (!removed)
        {
            return false;
        }

        Annotations.RemoveStroke(strokeId);
        IsDirty = true;
        return true;
    }

    public bool RemoveStrokes(IEnumerable<Guid> strokeIds)
    {
        ArgumentNullException.ThrowIfNull(strokeIds);

        var ids = strokeIds.ToArray();
        var removed = RemoveStrokeElements(ids);
        if (!removed)
        {
            return false;
        }

        Annotations.RemoveStrokes(ids);
        IsDirty = true;
        return true;
    }

    public bool ReplaceStrokes(IEnumerable<InkStroke> oldStrokes, IEnumerable<InkStroke> newStrokes)
    {
        ArgumentNullException.ThrowIfNull(oldStrokes);
        ArgumentNullException.ThrowIfNull(newStrokes);

        var removed = oldStrokes.ToArray();
        var added = newStrokes.ToArray();
        if (removed.Length == 0 && added.Length == 0)
        {
            return false;
        }

        RemoveStrokeElements(removed.Select(stroke => stroke.Id));
        AddStrokeElementsToLayers(added);
        var replaced = Annotations.ReplaceStrokes(removed, added);
        IsDirty = true;
        return replaced;
    }

    public void LoadAnnotationsFromLayers()
    {
        Annotations.Load(GetAllStrokes());
    }

    public void SyncStrokeElementsFromAnnotations()
    {
        foreach (var layer in Pages.SelectMany(page => page.Layers))
        {
            layer.Elements.RemoveAll(element => element.Type == EvoElementType.Stroke);
        }

        AddStrokeElementsToLayers(Annotations.Strokes);
        IsDirty = true;
    }

    private void ReindexPages()
    {
        for (var index = 0; index < Pages.Count; index++)
        {
            ReindexPage(Pages[index], index);
        }
    }

    private void ReindexPage(PageInfo page, int index)
    {
        Pages[index] = page with { Index = index };
        Pages[index].EnsureLayer();
        for (var layerIndex = 0; layerIndex < Pages[index].Layers.Count; layerIndex++)
        {
            var layer = Pages[index].Layers[layerIndex];
            for (var elementIndex = 0; elementIndex < layer.Elements.Count; elementIndex++)
            {
                layer.Elements[elementIndex] = layer.Elements[elementIndex].WithPageIndex(index);
            }
        }
    }

    private void AddStrokeElementsToLayers(IEnumerable<InkStroke> strokes)
    {
        foreach (var stroke in strokes)
        {
            if (stroke.PageIndex < 0 || stroke.PageIndex >= Pages.Count)
            {
                continue;
            }

            var page = Pages[stroke.PageIndex];
            page.EnsureLayer();
            if (page.Layers.SelectMany(layer => layer.Elements).Any(element => element.Id == stroke.Id))
            {
                continue;
            }

            page.CurrentLayer.Elements.Add(EvoElement.FromStroke(stroke));
        }
    }

    private bool RemoveStrokeElements(IEnumerable<Guid> strokeIds)
    {
        var ids = strokeIds.ToHashSet();
        if (ids.Count == 0)
        {
            return false;
        }

        var removed = false;
        foreach (var layer in Pages.SelectMany(page => page.Layers))
        {
            removed |= layer.Elements.RemoveAll(element => element.Type == EvoElementType.Stroke && ids.Contains(element.Id)) > 0;
        }

        return removed;
    }

    private void ValidateExistingPageIndex(int pageIndex)
    {
        if (pageIndex < 0 || pageIndex >= Pages.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(pageIndex), "Page index must reference an existing page.");
        }
    }
}
