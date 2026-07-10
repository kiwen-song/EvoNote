using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EvoNote.Core;
using EvoNote.Infrastructure;
using Microsoft.Win32;

namespace EvoNote.App;

public sealed class MainViewModel : ObservableObject
{
    private const double PdfRenderQualityScale = 3d;
    private const double MaximumPdfRenderZoom = 5d;
    private readonly IDocumentService _documents;
    private readonly IPdfPageRenderer _renderer;
    private EvoDocument? _document;
    private PageInfo? _currentPage;
    private ImageSource? _currentPageImage;
    private EvoLayer? _selectedLayer;
    private InkTool _selectedTool = InkTool.Pen;
    private InkColor _selectedColor = InkColor.Black;
    private double _strokeWidth = 2.8d;
    private double _strokeOpacity = 1d;
    private double _zoom = 1.15d;
    private string _statusText = "新建空白笔记，或打开 PDF 开始批注。";
    private bool _isBusy;
    private InkSelectionMode _selectionMode = InkSelectionMode.Rectangle;
    private PageTemplateOption? _selectedPageTemplate;

    public MainViewModel()
        : this(new PdfDocumentService(), new PdfPageRenderer())
    {
    }

    public MainViewModel(IDocumentService documents, IPdfPageRenderer renderer)
    {
        _documents = documents;
        _renderer = renderer;

        NewBlankCommand = new RelayCommand(NewBlank, CanRunDocumentCommand);
        OpenCommand = new AsyncRelayCommand(OpenAsync, CanRunDocumentCommand);
        SaveCommand = new AsyncRelayCommand(SaveAsync, CanSave);
        SaveAsCommand = new AsyncRelayCommand(SaveAsAsync, CanSave);
        ExportPdfCommand = new AsyncRelayCommand(ExportPdfAsync, CanSave);
        AddPageCommand = new RelayCommand(AddPage, HasDocument);
        InsertPageBeforeCommand = new RelayCommand(InsertPageBefore, HasCurrentPage);
        InsertPageAfterCommand = new RelayCommand(InsertPageAfter, HasCurrentPage);
        DuplicatePageCommand = new RelayCommand(DuplicatePage, HasCurrentPage);
        DeletePageCommand = new RelayCommand(DeletePage, CanDeleteCurrentPage);
        MovePageUpCommand = new RelayCommand(() => MoveCurrentPage(-1), CanMoveCurrentPageUp);
        MovePageDownCommand = new RelayCommand(() => MoveCurrentPage(1), CanMoveCurrentPageDown);
        UndoCommand = new RelayCommand(Undo, () => Document?.Annotations.CanUndo == true);
        RedoCommand = new RelayCommand(Redo, () => Document?.Annotations.CanRedo == true);
        DeleteSelectionCommand = new RelayCommand(DeleteSelection, () => HasSelection);
        DuplicateSelectionCommand = new RelayCommand(DuplicateSelection, () => HasSelection);
        AddLayerCommand = new RelayCommand(AddLayer, HasCurrentPage);
        DeleteLayerCommand = new RelayCommand(DeleteLayer, CanDeleteSelectedLayer);
        MoveLayerUpCommand = new RelayCommand(() => MoveSelectedLayer(-1), CanMoveSelectedLayerUp);
        MoveLayerDownCommand = new RelayCommand(() => MoveSelectedLayer(1), CanMoveSelectedLayerDown);
        ToggleLayerVisibilityCommand = new RelayCommand(ToggleSelectedLayerVisibility, () => SelectedLayer is not null);
        ZoomInCommand = new RelayCommand(() => Zoom = Math.Min(3d, Zoom + 0.15d));
        ZoomOutCommand = new RelayCommand(() => Zoom = Math.Max(0.35d, Zoom - 0.15d));
        SelectPenCommand = new RelayCommand(() => SelectTool(InkTool.Pen));
        SelectHighlighterCommand = new RelayCommand(() => SelectTool(InkTool.Highlighter));
        SelectEraserCommand = new RelayCommand(() => SelectTool(InkTool.Eraser));
        SelectSelectorCommand = new RelayCommand(() => SelectTool(InkTool.Selector));
        SelectColorCommand = new RelayCommand<ColorOption>(SelectColor);
        ApplyToolPresetCommand = new RelayCommand<ToolPresetOption>(ApplyToolPreset);
        UseRectangleSelectionCommand = new RelayCommand(() => SelectionMode = InkSelectionMode.Rectangle);
        UseLassoSelectionCommand = new RelayCommand(() => SelectionMode = InkSelectionMode.Lasso);

        SelectedStrokeIds.CollectionChanged += OnSelectedStrokeIdsChanged;
        SelectedPageTemplate = PageTemplates.First(option => option.Template == EvoDocument.DefaultBlankTemplate);
    }

    public ObservableCollection<PageInfo> Pages { get; } = [];

    public ObservableCollection<InkStroke> CurrentPageStrokes { get; } = [];

    public ObservableCollection<Guid> SelectedStrokeIds { get; } = [];

    public ObservableCollection<EvoLayer> CurrentPageLayers { get; } = [];

    public ObservableCollection<ColorOption> Colors { get; } =
    [
        new("黑色", InkColor.Black),
        new("蓝色", InkColor.Blue),
        new("红色", InkColor.Red),
        new("黄色", InkColor.Yellow)
    ];

    public ObservableCollection<ToolPresetOption> ToolPresets { get; } =
    [
        new("细笔", InkTool.Pen, InkColor.Black, 1.4d, 1d),
        new("常用笔", InkTool.Pen, InkColor.Black, 2.8d, 1d),
        new("粗笔", InkTool.Pen, InkColor.Blue, 5.5d, 1d),
        new("荧光笔", InkTool.Highlighter, InkColor.Yellow, 11d, 0.35d)
    ];

    public ObservableCollection<PageTemplateOption> PageTemplates { get; } =
    [
        new("空白纸", PageTemplate.Blank),
        new("横线纸", PageTemplate.Ruled),
        new("方格纸", PageTemplate.Grid),
        new("点阵纸", PageTemplate.DotGrid),
        new("PDF 背景", PageTemplate.PdfBackground)
    ];

    public RelayCommand NewBlankCommand { get; }

    public AsyncRelayCommand OpenCommand { get; }

    public AsyncRelayCommand SaveCommand { get; }

    public AsyncRelayCommand SaveAsCommand { get; }

    public AsyncRelayCommand ExportPdfCommand { get; }

    public RelayCommand AddPageCommand { get; }

    public RelayCommand InsertPageBeforeCommand { get; }

    public RelayCommand InsertPageAfterCommand { get; }

    public RelayCommand DuplicatePageCommand { get; }

    public RelayCommand DeletePageCommand { get; }

    public RelayCommand MovePageUpCommand { get; }

    public RelayCommand MovePageDownCommand { get; }

    public RelayCommand UndoCommand { get; }

    public RelayCommand RedoCommand { get; }

    public RelayCommand DeleteSelectionCommand { get; }

    public RelayCommand DuplicateSelectionCommand { get; }

    public RelayCommand AddLayerCommand { get; }

    public RelayCommand DeleteLayerCommand { get; }

    public RelayCommand MoveLayerUpCommand { get; }

    public RelayCommand MoveLayerDownCommand { get; }

    public RelayCommand ToggleLayerVisibilityCommand { get; }

    public RelayCommand ZoomInCommand { get; }

    public RelayCommand ZoomOutCommand { get; }

    public RelayCommand SelectPenCommand { get; }

    public RelayCommand SelectHighlighterCommand { get; }

    public RelayCommand SelectEraserCommand { get; }

    public RelayCommand SelectSelectorCommand { get; }

    public RelayCommand<ColorOption> SelectColorCommand { get; }

    public RelayCommand<ToolPresetOption> ApplyToolPresetCommand { get; }

    public RelayCommand UseRectangleSelectionCommand { get; }

    public RelayCommand UseLassoSelectionCommand { get; }

    public bool IsPenSelected => SelectedTool == InkTool.Pen;

    public bool IsHighlighterSelected => SelectedTool == InkTool.Highlighter;

    public bool IsEraserSelected => SelectedTool == InkTool.Eraser;

    public bool IsSelectorSelected => SelectedTool == InkTool.Selector;

    public bool IsRectangleSelectionSelected => SelectionMode == InkSelectionMode.Rectangle;

    public bool IsLassoSelectionSelected => SelectionMode == InkSelectionMode.Lasso;

    public bool HasSelection => SelectedStrokeIds.Count > 0;

    public EvoDocument? Document
    {
        get => _document;
        private set
        {
            if (SetProperty(ref _document, value))
            {
                NotifyCommandState();
            }
        }
    }

    public PageInfo? CurrentPage
    {
        get => _currentPage;
        set
        {
            if (SetProperty(ref _currentPage, value))
            {
                SyncSelectedPageTemplate();
                RefreshCurrentPageLayers();
                ClearSelection();
                _ = RefreshCurrentPageAsync();
                NotifyCommandState();
            }
        }
    }

    public ImageSource? CurrentPageImage
    {
        get => _currentPageImage;
        private set => SetProperty(ref _currentPageImage, value);
    }

    public EvoLayer? SelectedLayer
    {
        get => _selectedLayer;
        set
        {
            if (SetProperty(ref _selectedLayer, value))
            {
                if (Document is not null && CurrentPage is not null && value is not null)
                {
                    Document.SelectLayer(CurrentPage.Index, value.Id);
                }

                NotifyCommandState();
            }
        }
    }

    public InkTool SelectedTool
    {
        get => _selectedTool;
        set
        {
            if (SetProperty(ref _selectedTool, value))
            {
                OnPropertyChanged(nameof(IsPenSelected));
                OnPropertyChanged(nameof(IsHighlighterSelected));
                OnPropertyChanged(nameof(IsEraserSelected));
                OnPropertyChanged(nameof(IsSelectorSelected));
            }
        }
    }

    public InkSelectionMode SelectionMode
    {
        get => _selectionMode;
        set
        {
            if (SetProperty(ref _selectionMode, value))
            {
                OnPropertyChanged(nameof(IsRectangleSelectionSelected));
                OnPropertyChanged(nameof(IsLassoSelectionSelected));
            }
        }
    }

    public InkColor SelectedColor
    {
        get => _selectedColor;
        set => SetProperty(ref _selectedColor, value);
    }

    public double StrokeWidth
    {
        get => _strokeWidth;
        set => SetProperty(ref _strokeWidth, Math.Clamp(value, 0.5d, 24d));
    }

    public double StrokeOpacity
    {
        get => _strokeOpacity;
        set => SetProperty(ref _strokeOpacity, Math.Clamp(value, 0.1d, 1d));
    }

    public double Zoom
    {
        get => _zoom;
        set
        {
            if (SetProperty(ref _zoom, Math.Clamp(value, 0.35d, 3d)))
            {
                _ = RefreshCurrentPageAsync();
            }
        }
    }

    public PageTemplateOption? SelectedPageTemplate
    {
        get => _selectedPageTemplate;
        set
        {
            if (!SetProperty(ref _selectedPageTemplate, value) || value is null)
            {
                return;
            }

            if (Document is null || CurrentPage is null || CurrentPage.Template == value.Template)
            {
                return;
            }

            Document.SetPageTemplate(CurrentPage.Index, value.Template);
            RefreshPages(CurrentPage.Index);
            StatusText = $"当前页面已切换为{value.Name}。";
            _ = RefreshCurrentPageAsync();
        }
    }

    public string StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                NotifyCommandState();
            }
        }
    }

    public void AddStroke(InkStroke stroke)
    {
        if (Document is null)
        {
            return;
        }

        ClearSelection();
        Document.AddStroke(stroke);
        RefreshCurrentPageStrokes();
        StatusText = "已添加笔迹。";
        NotifyCommandState();
    }

    public void RemoveStroke(Guid strokeId)
    {
        if (Document?.RemoveStroke(strokeId) == true)
        {
            RemoveSelectionId(strokeId);
            RefreshCurrentPageStrokes();
            StatusText = "已擦除笔迹。";
            NotifyCommandState();
        }
    }

    public void SetSelection(IEnumerable<Guid> strokeIds)
    {
        ArgumentNullException.ThrowIfNull(strokeIds);

        var ids = strokeIds.Distinct().ToArray();
        SelectedStrokeIds.Clear();
        foreach (var id in ids)
        {
            SelectedStrokeIds.Add(id);
        }

        StatusText = ids.Length == 0 ? "未选中笔迹。" : $"已选中 {ids.Length} 条笔迹。";
    }

    public void MoveSelectedStrokes(IReadOnlyList<Guid> strokeIds, double deltaX, double deltaY)
    {
        if (Document is null || strokeIds.Count == 0 || deltaX == 0 && deltaY == 0)
        {
            return;
        }

        var ids = strokeIds.ToHashSet();
        var oldStrokes = Document.Annotations.Strokes
            .Where(stroke => ids.Contains(stroke.Id))
            .ToArray();
        if (oldStrokes.Length == 0)
        {
            ClearSelection();
            return;
        }

        var movedStrokes = oldStrokes
            .Select(stroke => stroke.MoveBy(deltaX, deltaY))
            .ToArray();
        Document.ReplaceStrokes(oldStrokes, movedStrokes);
        SetSelection(movedStrokes.Select(stroke => stroke.Id));
        RefreshCurrentPageStrokes();
        StatusText = $"已移动 {movedStrokes.Length} 条笔迹。";
        NotifyCommandState();
    }

    private void NewBlank()
    {
        SetDocument(_documents.CreateBlank());
        StatusText = "已创建横线纸笔记。";
    }

    private async Task OpenAsync()
    {
        var dialog = new OpenFileDialog
        {
            Filter = "EvoNote 工程或 PDF (*.evonote;*.pdf)|*.evonote;*.pdf|EvoNote 工程 (*.evonote)|*.evonote|PDF 文件 (*.pdf)|*.pdf",
            Title = "打开工程或 PDF"
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        await RunBusyAsync(async () =>
        {
            var document = await _documents.OpenAsync(dialog.FileName);
            SetDocument(document);
            StatusText = $"已打开 {Path.GetFileName(dialog.FileName)}。";
        });
    }

    private async Task SaveAsync()
    {
        if (Document is null)
        {
            return;
        }

        if (!Document.HasProjectFile)
        {
            await SaveAsAsync();
            return;
        }

        await SaveProjectToAsync(Document.ProjectPath!);
    }

    private async Task SaveAsAsync()
    {
        if (Document is null)
        {
            return;
        }

        var dialog = new SaveFileDialog
        {
            Filter = "EvoNote 工程 (*.evonote)|*.evonote",
            Title = "保存 EvoNote 工程",
            FileName = Document.HasProjectFile ? Path.GetFileName(Document.ProjectPath) : "EvoNote.evonote"
        };

        if (dialog.ShowDialog() == true && !string.IsNullOrWhiteSpace(dialog.FileName))
        {
            await SaveProjectToAsync(dialog.FileName);
        }
    }

    private async Task SaveProjectToAsync(string path)
    {
        if (Document is null)
        {
            return;
        }

        await RunBusyAsync(async () =>
        {
            await _documents.SaveProjectAsync(Document, path);
            StatusText = $"已保存工程 {Path.GetFileName(path)}。";
            await RefreshCurrentPageAsync();
        });
    }

    private async Task ExportPdfAsync()
    {
        if (Document is null)
        {
            return;
        }

        var dialog = new SaveFileDialog
        {
            Filter = "PDF 文件 (*.pdf)|*.pdf",
            Title = "导出 PDF",
            FileName = Document.HasProjectFile ? Path.GetFileNameWithoutExtension(Document.ProjectPath) + ".pdf" : "EvoNote.pdf"
        };

        if (dialog.ShowDialog() != true || string.IsNullOrWhiteSpace(dialog.FileName))
        {
            return;
        }

        await RunBusyAsync(async () =>
        {
            await _documents.ExportPdfAsync(Document, dialog.FileName);
            StatusText = $"已导出 PDF {Path.GetFileName(dialog.FileName)}。";
        });
    }

    private void AddPage()
    {
        if (Document is null)
        {
            return;
        }

        var page = Document.AddPage(CurrentTemplateOrDefault());
        RefreshPages(page.Index);
        StatusText = "已添加页面。";
    }

    private void InsertPageBefore()
    {
        InsertPage(CurrentPage?.Index ?? 0);
    }

    private void InsertPageAfter()
    {
        InsertPage((CurrentPage?.Index ?? -1) + 1);
    }

    private void InsertPage(int pageIndex)
    {
        if (Document is null)
        {
            return;
        }

        var page = Document.InsertPage(pageIndex, PageInfo.A4(pageIndex, CurrentTemplateOrDefault()));
        RefreshPages(page.Index);
        StatusText = "已插入页面。";
    }

    private void DuplicatePage()
    {
        if (Document is null || CurrentPage is null)
        {
            return;
        }

        var page = Document.DuplicatePage(CurrentPage.Index);
        RefreshPages(page.Index);
        StatusText = "已复制当前页面。";
    }

    private void DeletePage()
    {
        if (Document is null || CurrentPage is null)
        {
            return;
        }

        var nextIndex = Math.Min(CurrentPage.Index, Document.Pages.Count - 2);
        if (Document.DeletePage(CurrentPage.Index))
        {
            RefreshPages(Math.Max(0, nextIndex));
            StatusText = "已删除页面。";
        }
    }

    private void MoveCurrentPage(int offset)
    {
        if (Document is null || CurrentPage is null)
        {
            return;
        }

        var nextIndex = CurrentPage.Index + offset;
        Document.MovePage(CurrentPage.Index, nextIndex);
        RefreshPages(nextIndex);
        StatusText = "已移动页面。";
    }

    private void Undo()
    {
        if (Document?.Annotations.Undo() == true)
        {
            Document.SyncStrokeElementsFromAnnotations();
            ClearSelection();
            RefreshCurrentPageStrokes();
            StatusText = "已撤销。";
            NotifyCommandState();
        }
    }

    private void Redo()
    {
        if (Document?.Annotations.Redo() == true)
        {
            Document.SyncStrokeElementsFromAnnotations();
            ClearSelection();
            RefreshCurrentPageStrokes();
            StatusText = "已重做。";
            NotifyCommandState();
        }
    }

    private void DeleteSelection()
    {
        if (Document is null || !HasSelection)
        {
            return;
        }

        var selectedCount = SelectedStrokeIds.Count;
        if (Document.RemoveStrokes(SelectedStrokeIds))
        {
            ClearSelection();
            RefreshCurrentPageStrokes();
            StatusText = $"已删除 {selectedCount} 条笔迹。";
            NotifyCommandState();
        }
    }

    private void DuplicateSelection()
    {
        if (Document is null || CurrentPage is null || !HasSelection)
        {
            return;
        }

        var ids = SelectedStrokeIds.ToHashSet();
        var copied = Document.Annotations.Strokes
            .Where(stroke => stroke.PageIndex == CurrentPage.Index && ids.Contains(stroke.Id))
            .Select(stroke => stroke.CopyToPage(CurrentPage.Index, 12d, -12d))
            .ToArray();
        if (copied.Length == 0)
        {
            ClearSelection();
            return;
        }

        Document.ReplaceStrokes([], copied);
        RefreshCurrentPageStrokes();
        SetSelection(copied.Select(stroke => stroke.Id));
        StatusText = $"已复制 {copied.Length} 条笔迹。";
        NotifyCommandState();
    }

    private void AddLayer()
    {
        if (Document is null || CurrentPage is null)
        {
            return;
        }

        var layer = Document.AddLayer(CurrentPage.Index, $"图层 {CurrentPage.Layers.Count + 1}");
        RefreshCurrentPageLayers();
        SelectedLayer = layer;
        StatusText = "已添加图层。";
        NotifyCommandState();
    }

    private void DeleteLayer()
    {
        if (Document is null || CurrentPage is null || SelectedLayer is null)
        {
            return;
        }

        if (Document.DeleteLayer(CurrentPage.Index, SelectedLayer.Id))
        {
            RefreshCurrentPageLayers();
            RefreshCurrentPageStrokes();
            StatusText = "已删除图层。";
            NotifyCommandState();
        }
    }

    private void MoveSelectedLayer(int offset)
    {
        if (Document is null || CurrentPage is null || SelectedLayer is null)
        {
            return;
        }

        if (Document.MoveLayer(CurrentPage.Index, SelectedLayer.Id, offset))
        {
            RefreshCurrentPageLayers();
            RefreshCurrentPageStrokes();
            StatusText = "已移动图层。";
            NotifyCommandState();
        }
    }

    private void ToggleSelectedLayerVisibility()
    {
        if (Document is null || CurrentPage is null || SelectedLayer is null)
        {
            return;
        }

        if (Document.ToggleLayerVisibility(CurrentPage.Index, SelectedLayer.Id))
        {
            RefreshCurrentPageLayers();
            RefreshCurrentPageStrokes();
            StatusText = "已切换图层可见性。";
            NotifyCommandState();
        }
    }

    private void SelectTool(InkTool tool)
    {
        SelectedTool = tool;
        if (tool != InkTool.Selector)
        {
            ClearSelection();
        }

        if (tool == InkTool.Highlighter)
        {
            SelectedColor = InkColor.Yellow;
            StrokeWidth = Math.Max(StrokeWidth, 8d);
            StrokeOpacity = 0.35d;
            return;
        }

        if (tool == InkTool.Pen)
        {
            StrokeOpacity = 1d;
        }
    }

    private void ApplyToolPreset(ToolPresetOption? preset)
    {
        if (preset is null)
        {
            return;
        }

        SelectedTool = preset.Tool;
        SelectedColor = preset.Color;
        StrokeWidth = preset.Width;
        StrokeOpacity = preset.Opacity;
        if (preset.Tool != InkTool.Selector)
        {
            ClearSelection();
        }
    }

    private void SelectColor(ColorOption? option)
    {
        if (option is null)
        {
            return;
        }

        SelectedColor = option.Color;
    }

    private void SetDocument(EvoDocument document)
    {
        Document = document;
        Document.LoadAnnotationsFromLayers();
        RefreshPages(0);
        RefreshCurrentPageStrokes();
    }

    private void RefreshPages(int selectedIndex)
    {
        Pages.Clear();
        if (Document is null)
        {
            CurrentPage = null;
            return;
        }

        foreach (var page in Document.Pages)
        {
            Pages.Add(page);
        }

        CurrentPage = Pages.Count == 0 ? null : Pages[Math.Clamp(selectedIndex, 0, Pages.Count - 1)];
        NotifyCommandState();
    }

    private async Task RefreshCurrentPageAsync()
    {
        RefreshCurrentPageStrokes();

        if (Document?.RenderPath is null || CurrentPage is null || CurrentPage.Template != PageTemplate.PdfBackground)
        {
            CurrentPageImage = null;
            return;
        }

        try
        {
            var pageIndex = CurrentPage.Index;
            var zoom = Zoom;
            var renderZoom = Math.Min(MaximumPdfRenderZoom, zoom * PdfRenderQualityScale);
            var renderPath = Document.RenderPath;
            var rendered = await Task.Run(() => _renderer.Render(renderPath, pageIndex, renderZoom));
            CurrentPageImage = BitmapSource.Create(
                rendered.Width,
                rendered.Height,
                96,
                96,
                PixelFormats.Bgra32,
                null,
                rendered.BgraPixels,
                rendered.Width * 4);
            CurrentPageImage.Freeze();
        }
        catch (Exception ex)
        {
            StatusText = ex.Message;
            CurrentPageImage = null;
        }
    }

    private void RefreshCurrentPageStrokes()
    {
        CurrentPageStrokes.Clear();
        if (Document is null || CurrentPage is null)
        {
            return;
        }

        var strokes = CurrentPage.Layers
            .Where(layer => layer.IsVisible)
            .SelectMany(layer => layer.Elements)
            .Where(element => element.Type == EvoElementType.Stroke && element.Stroke is not null)
            .Select(element => element.Stroke!)
            .Where(stroke => stroke.PageIndex == CurrentPage.Index);
        foreach (var stroke in strokes)
        {
            CurrentPageStrokes.Add(stroke);
        }
    }

    private void RefreshCurrentPageLayers()
    {
        CurrentPageLayers.Clear();
        SelectedLayer = null;
        if (CurrentPage is null)
        {
            return;
        }

        CurrentPage.EnsureLayer();
        foreach (var layer in CurrentPage.Layers)
        {
            CurrentPageLayers.Add(layer);
        }

        SelectedLayer = CurrentPage.Layers[Math.Clamp(CurrentPage.CurrentLayerIndex, 0, CurrentPage.Layers.Count - 1)];
    }

    private async Task RunBusyAsync(Func<Task> action)
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        try
        {
            await action();
        }
        catch (Exception ex)
        {
            StatusText = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private PageTemplate CurrentTemplateOrDefault()
    {
        var template = SelectedPageTemplate?.Template;
        return template is PageTemplate.PdfBackground or null
            ? EvoDocument.DefaultBlankTemplate
            : template.Value;
    }

    private void SyncSelectedPageTemplate()
    {
        if (CurrentPage is null)
        {
            return;
        }

        var option = PageTemplates.First(item => item.Template == CurrentPage.Template);
        SetProperty(ref _selectedPageTemplate, option, nameof(SelectedPageTemplate));
    }

    private void ClearSelection()
    {
        if (SelectedStrokeIds.Count > 0)
        {
            SelectedStrokeIds.Clear();
        }
    }

    private void RemoveSelectionId(Guid strokeId)
    {
        if (SelectedStrokeIds.Contains(strokeId))
        {
            SelectedStrokeIds.Remove(strokeId);
        }
    }

    private void OnSelectedStrokeIdsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        OnPropertyChanged(nameof(HasSelection));
        DeleteSelectionCommand.NotifyCanExecuteChanged();
        DuplicateSelectionCommand.NotifyCanExecuteChanged();
    }

    private bool CanRunDocumentCommand()
    {
        return !IsBusy;
    }

    private bool CanSave()
    {
        return !IsBusy && Document is not null;
    }

    private bool HasDocument()
    {
        return Document is not null;
    }

    private bool HasCurrentPage()
    {
        return Document is not null && CurrentPage is not null;
    }

    private bool CanDeleteCurrentPage()
    {
        return Document?.Pages.Count > 1 && CurrentPage is not null;
    }

    private bool CanMoveCurrentPageUp()
    {
        return CurrentPage?.Index > 0;
    }

    private bool CanMoveCurrentPageDown()
    {
        return Document is not null && CurrentPage is not null && CurrentPage.Index < Document.Pages.Count - 1;
    }

    private bool CanDeleteSelectedLayer()
    {
        return CurrentPage?.Layers.Count > 1 && SelectedLayer is not null;
    }

    private bool CanMoveSelectedLayerUp()
    {
        return CurrentPage is not null &&
            SelectedLayer is not null &&
            CurrentPage.Layers.FindIndex(layer => layer.Id == SelectedLayer.Id) > 0;
    }

    private bool CanMoveSelectedLayerDown()
    {
        if (CurrentPage is null || SelectedLayer is null)
        {
            return false;
        }

        var index = CurrentPage.Layers.FindIndex(layer => layer.Id == SelectedLayer.Id);
        return index >= 0 && index < CurrentPage.Layers.Count - 1;
    }

    private void NotifyCommandState()
    {
        NewBlankCommand.NotifyCanExecuteChanged();
        OpenCommand.NotifyCanExecuteChanged();
        SaveCommand.NotifyCanExecuteChanged();
        SaveAsCommand.NotifyCanExecuteChanged();
        ExportPdfCommand.NotifyCanExecuteChanged();
        AddPageCommand.NotifyCanExecuteChanged();
        InsertPageBeforeCommand.NotifyCanExecuteChanged();
        InsertPageAfterCommand.NotifyCanExecuteChanged();
        DuplicatePageCommand.NotifyCanExecuteChanged();
        DeletePageCommand.NotifyCanExecuteChanged();
        MovePageUpCommand.NotifyCanExecuteChanged();
        MovePageDownCommand.NotifyCanExecuteChanged();
        UndoCommand.NotifyCanExecuteChanged();
        RedoCommand.NotifyCanExecuteChanged();
        DeleteSelectionCommand.NotifyCanExecuteChanged();
        DuplicateSelectionCommand.NotifyCanExecuteChanged();
        AddLayerCommand.NotifyCanExecuteChanged();
        DeleteLayerCommand.NotifyCanExecuteChanged();
        MoveLayerUpCommand.NotifyCanExecuteChanged();
        MoveLayerDownCommand.NotifyCanExecuteChanged();
        ToggleLayerVisibilityCommand.NotifyCanExecuteChanged();
    }
}
