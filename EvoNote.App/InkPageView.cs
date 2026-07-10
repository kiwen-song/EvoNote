using System.Collections;
using System.Collections.Specialized;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using EvoNote.Core;

namespace EvoNote.App;

public sealed class InkPageView : FrameworkElement
{
    private const double PromotedMouseIgnoreMilliseconds = 800;
    private const double MinimumPointDistance = 0.18d;

    public static readonly DependencyProperty PageProperty = DependencyProperty.Register(
        nameof(Page),
        typeof(PageInfo),
        typeof(InkPageView),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.AffectsMeasure));

    public static readonly DependencyProperty PageImageProperty = DependencyProperty.Register(
        nameof(PageImage),
        typeof(ImageSource),
        typeof(InkPageView),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty StrokesProperty = DependencyProperty.Register(
        nameof(Strokes),
        typeof(IEnumerable),
        typeof(InkPageView),
        new FrameworkPropertyMetadata(null, OnStrokesChanged));

    public static readonly DependencyProperty ZoomProperty = DependencyProperty.Register(
        nameof(Zoom),
        typeof(double),
        typeof(InkPageView),
        new FrameworkPropertyMetadata(1d, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.AffectsMeasure));

    public static readonly DependencyProperty ToolProperty = DependencyProperty.Register(
        nameof(Tool),
        typeof(InkTool),
        typeof(InkPageView),
        new FrameworkPropertyMetadata(InkTool.Pen));

    public static readonly DependencyProperty StrokeInkColorProperty = DependencyProperty.Register(
        nameof(StrokeInkColor),
        typeof(InkColor),
        typeof(InkPageView),
        new FrameworkPropertyMetadata(InkColor.Black));

    public static readonly DependencyProperty StrokeWidthProperty = DependencyProperty.Register(
        nameof(StrokeWidth),
        typeof(double),
        typeof(InkPageView),
        new FrameworkPropertyMetadata(2.5d));

    public static readonly DependencyProperty StrokeOpacityProperty = DependencyProperty.Register(
        nameof(StrokeOpacity),
        typeof(double),
        typeof(InkPageView),
        new FrameworkPropertyMetadata(1d));

    public static readonly DependencyProperty SelectionModeProperty = DependencyProperty.Register(
        nameof(SelectionMode),
        typeof(InkSelectionMode),
        typeof(InkPageView),
        new FrameworkPropertyMetadata(InkSelectionMode.Rectangle));

    public static readonly DependencyProperty SelectedStrokeIdsProperty = DependencyProperty.Register(
        nameof(SelectedStrokeIds),
        typeof(IEnumerable),
        typeof(InkPageView),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnSelectedStrokeIdsChanged));

    private readonly List<StrokePoint> _currentPoints = [];
    private readonly List<StrokePoint> _selectionPoints = [];
    private readonly SolidColorBrush _pageBrush = Brushes.White;
    private readonly Pen _pageBorderPen = new(new SolidColorBrush(Color.FromRgb(210, 215, 222)), 1);
    private InkTool _activeTool = InkTool.Pen;
    private DateTime _lastStylusInputUtc = DateTime.MinValue;
    private bool _isDrawing;
    private bool _stylusButtonEraser;
    private SelectionInteraction _selectionInteraction = SelectionInteraction.None;
    private StrokePoint? _selectionStart;
    private StrokePoint? _selectionCurrent;
    private IReadOnlyList<Guid> _movingStrokeIds = [];
    private double _moveDeltaX;
    private double _moveDeltaY;

    public InkPageView()
    {
        Focusable = true;
        ClipToBounds = false;
        Cursor = Cursors.Pen;
        SnapsToDevicePixels = true;
        UseLayoutRounding = true;
        DisableStylusGestures(this);

        Loaded += (_, _) =>
        {
            DisableStylusGestures(this);
            WarmUpDrawingResources();
        };
    }

    public event EventHandler<StrokeCreatedEventArgs>? StrokeCreated;

    public event EventHandler<StrokeErasedEventArgs>? StrokeErased;

    public event EventHandler<StrokeSelectionChangedEventArgs>? StrokeSelectionChanged;

    public event EventHandler<StrokeSelectionMovedEventArgs>? StrokeSelectionMoved;

    public PageInfo? Page
    {
        get => (PageInfo?)GetValue(PageProperty);
        set => SetValue(PageProperty, value);
    }

    public ImageSource? PageImage
    {
        get => (ImageSource?)GetValue(PageImageProperty);
        set => SetValue(PageImageProperty, value);
    }

    public IEnumerable? Strokes
    {
        get => (IEnumerable?)GetValue(StrokesProperty);
        set => SetValue(StrokesProperty, value);
    }

    public double Zoom
    {
        get => (double)GetValue(ZoomProperty);
        set => SetValue(ZoomProperty, value);
    }

    public InkTool Tool
    {
        get => (InkTool)GetValue(ToolProperty);
        set => SetValue(ToolProperty, value);
    }

    public InkColor StrokeInkColor
    {
        get => (InkColor)GetValue(StrokeInkColorProperty);
        set => SetValue(StrokeInkColorProperty, value);
    }

    public double StrokeWidth
    {
        get => (double)GetValue(StrokeWidthProperty);
        set => SetValue(StrokeWidthProperty, value);
    }

    public double StrokeOpacity
    {
        get => (double)GetValue(StrokeOpacityProperty);
        set => SetValue(StrokeOpacityProperty, value);
    }

    public InkSelectionMode SelectionMode
    {
        get => (InkSelectionMode)GetValue(SelectionModeProperty);
        set => SetValue(SelectionModeProperty, value);
    }

    public IEnumerable? SelectedStrokeIds
    {
        get => (IEnumerable?)GetValue(SelectedStrokeIdsProperty);
        set => SetValue(SelectedStrokeIdsProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        return Page is null ? new Size(900, 640) : new Size(Page.Width * Zoom, Page.Height * Zoom);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);

        if (Page is null)
        {
            DrawEmptyState(drawingContext);
            return;
        }

        var pageRect = new Rect(0, 0, Page.Width * Zoom, Page.Height * Zoom);
        drawingContext.DrawRectangle(_pageBrush, _pageBorderPen, pageRect);
        DrawPageTemplate(drawingContext);

        if (PageImage is not null)
        {
            drawingContext.DrawImage(PageImage, pageRect);
        }

        var selectedIds = GetSelectedStrokeIdSet();
        foreach (var stroke in EnumerateStrokes())
        {
            var visibleStroke = _selectionInteraction == SelectionInteraction.Move && selectedIds.Contains(stroke.Id)
                ? stroke.MoveBy(_moveDeltaX, _moveDeltaY)
                : stroke;
            DrawStroke(drawingContext, visibleStroke);
        }

        DrawSelectedBounds(drawingContext, selectedIds);
        DrawSelectionShape(drawingContext);

        if (_currentPoints.Count > 0 && _activeTool != InkTool.Eraser)
        {
            DrawStrokePoints(drawingContext, _currentPoints, _activeTool, StrokeInkColor, StrokeWidth, StrokeOpacity);
        }
    }

    protected override void OnPreviewStylusButtonDown(StylusButtonEventArgs e)
    {
        if (IsEraserStylusButton(e.StylusButton))
        {
            _stylusButtonEraser = true;
            e.Handled = true;
        }

        base.OnPreviewStylusButtonDown(e);
    }

    protected override void OnPreviewStylusButtonUp(StylusButtonEventArgs e)
    {
        if (IsEraserStylusButton(e.StylusButton))
        {
            _stylusButtonEraser = HasPressedEraserButton(e.StylusDevice);
            e.Handled = true;
        }

        base.OnPreviewStylusButtonUp(e);
    }

    protected override void OnStylusDown(StylusDownEventArgs e)
    {
        MarkStylusInput();
        Focus();
        CaptureStylus();
        BeginStylusInput(e);
        e.Handled = true;
        base.OnStylusDown(e);
    }

    protected override void OnStylusMove(StylusEventArgs e)
    {
        MarkStylusInput();
        ContinueInput(GetStylusPoints(e));
        e.Handled = true;
        base.OnStylusMove(e);
    }

    protected override void OnStylusUp(StylusEventArgs e)
    {
        MarkStylusInput();
        EndInput(GetStylusPoints(e));
        ReleaseStylusCapture();
        _stylusButtonEraser = false;
        e.Handled = true;
        base.OnStylusUp(e);
    }

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        if (ShouldIgnorePromotedMouse())
        {
            e.Handled = true;
            return;
        }

        Focus();
        CaptureMouse();
        var tool = e.ChangedButton == MouseButton.Right ? InkTool.Eraser : Tool;
        BeginInput([ToStrokePoint(e.GetPosition(this), StrokePoint.DefaultPressure)], tool);
        e.Handled = true;
        base.OnMouseDown(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (ShouldIgnorePromotedMouse())
        {
            e.Handled = true;
            return;
        }

        if (e.LeftButton == MouseButtonState.Pressed || e.RightButton == MouseButtonState.Pressed)
        {
            ContinueInput([ToStrokePoint(e.GetPosition(this), StrokePoint.DefaultPressure)]);
            e.Handled = true;
        }

        base.OnMouseMove(e);
    }

    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        if (ShouldIgnorePromotedMouse())
        {
            e.Handled = true;
            return;
        }

        EndInput([ToStrokePoint(e.GetPosition(this), StrokePoint.DefaultPressure)]);
        ReleaseMouseCapture();
        e.Handled = true;
        base.OnMouseUp(e);
    }

    private static void OnStrokesChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is INotifyCollectionChanged oldCollection)
        {
            oldCollection.CollectionChanged -= ((InkPageView)dependencyObject).OnStrokeCollectionChanged;
        }

        if (e.NewValue is INotifyCollectionChanged newCollection)
        {
            newCollection.CollectionChanged += ((InkPageView)dependencyObject).OnStrokeCollectionChanged;
        }

        ((InkPageView)dependencyObject).InvalidateVisual();
    }

    private static void OnSelectedStrokeIdsChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is INotifyCollectionChanged oldCollection)
        {
            oldCollection.CollectionChanged -= ((InkPageView)dependencyObject).OnSelectedStrokeIdsCollectionChanged;
        }

        if (e.NewValue is INotifyCollectionChanged newCollection)
        {
            newCollection.CollectionChanged += ((InkPageView)dependencyObject).OnSelectedStrokeIdsCollectionChanged;
        }

        ((InkPageView)dependencyObject).InvalidateVisual();
    }

    private static void DisableStylusGestures(DependencyObject element)
    {
        Stylus.SetIsPressAndHoldEnabled(element, false);
        Stylus.SetIsFlicksEnabled(element, false);
        Stylus.SetIsTapFeedbackEnabled(element, false);
        Stylus.SetIsTouchFeedbackEnabled(element, false);
    }

    private void OnStrokeCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        InvalidateVisual();
    }

    private void OnSelectedStrokeIdsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        InvalidateVisual();
    }

    private void BeginStylusInput(StylusEventArgs e)
    {
        _activeTool = GetEffectiveTool(e.StylusDevice);
        BeginInput(GetStylusPoints(e), _activeTool);
    }

    private void BeginInput(IReadOnlyList<StrokePoint> points, InkTool tool)
    {
        if (Page is null || points.Count == 0)
        {
            return;
        }

        _activeTool = tool;
        if (_activeTool == InkTool.Selector)
        {
            BeginSelectionInput(points[0]);
            return;
        }

        if (_activeTool == InkTool.Eraser)
        {
            EraseAt(points);
            return;
        }

        _isDrawing = true;
        _currentPoints.Clear();
        AddPoints(points);
    }

    private void ContinueInput(IReadOnlyList<StrokePoint> points)
    {
        if (Page is null || points.Count == 0)
        {
            return;
        }

        if (_activeTool == InkTool.Eraser)
        {
            EraseAt(points);
            return;
        }

        if (_activeTool == InkTool.Selector)
        {
            ContinueSelectionInput(points[0]);
            return;
        }

        if (_isDrawing)
        {
            AddPoints(points);
        }
    }

    private void EndInput(IReadOnlyList<StrokePoint> points)
    {
        if (Page is null)
        {
            ResetInputState();
            return;
        }

        if (_activeTool == InkTool.Selector)
        {
            EndSelectionInput(points.Count == 0 ? null : points[0]);
            return;
        }

        if (_activeTool == InkTool.Eraser || !_isDrawing)
        {
            ResetInputState();
            return;
        }

        AddPoints(points);
        _isDrawing = false;

        if (_currentPoints.Count > 0)
        {
            var stroke = InkStroke.Create(Page.Index, _activeTool, StrokeInkColor, StrokeWidth, StrokeOpacity, _currentPoints);
            StrokeCreated?.Invoke(this, new StrokeCreatedEventArgs(stroke));
        }

        _currentPoints.Clear();
        InvalidateVisual();
    }

    private void BeginSelectionInput(StrokePoint screenPoint)
    {
        if (Page is null)
        {
            return;
        }

        var pdfPoint = CoordinateMapper.ScreenToPdf(screenPoint, Page, Zoom);
        var selectedIds = GetSelectedStrokeIdSet();
        if (selectedIds.Count > 0 && HitSelectedStroke(pdfPoint, selectedIds))
        {
            _selectionInteraction = SelectionInteraction.Move;
            _selectionStart = pdfPoint;
            _selectionCurrent = pdfPoint;
            _movingStrokeIds = selectedIds.ToArray();
            _moveDeltaX = 0;
            _moveDeltaY = 0;
            InvalidateVisual();
            return;
        }

        _selectionInteraction = SelectionInteraction.Select;
        _selectionStart = pdfPoint;
        _selectionCurrent = pdfPoint;
        _selectionPoints.Clear();
        _selectionPoints.Add(pdfPoint);
        _movingStrokeIds = [];
        _moveDeltaX = 0;
        _moveDeltaY = 0;
        InvalidateVisual();
    }

    private void ContinueSelectionInput(StrokePoint screenPoint)
    {
        if (Page is null || _selectionInteraction == SelectionInteraction.None || _selectionStart is null)
        {
            return;
        }

        var pdfPoint = CoordinateMapper.ScreenToPdf(screenPoint, Page, Zoom);
        _selectionCurrent = pdfPoint;

        if (_selectionInteraction == SelectionInteraction.Move)
        {
            _moveDeltaX = pdfPoint.X - _selectionStart.Value.X;
            _moveDeltaY = pdfPoint.Y - _selectionStart.Value.Y;
            InvalidateVisual();
            return;
        }

        if (SelectionMode == InkSelectionMode.Lasso)
        {
            _selectionPoints.Add(pdfPoint);
        }

        InvalidateVisual();
    }

    private void EndSelectionInput(StrokePoint? screenPoint)
    {
        if (Page is null)
        {
            ResetSelectionState();
            return;
        }

        if (screenPoint is not null)
        {
            ContinueSelectionInput(screenPoint.Value);
        }

        if (_selectionInteraction == SelectionInteraction.Move)
        {
            var movedIds = _movingStrokeIds;
            var deltaX = _moveDeltaX;
            var deltaY = _moveDeltaY;
            ResetSelectionState();
            if (movedIds.Count > 0 && (deltaX != 0 || deltaY != 0))
            {
                StrokeSelectionMoved?.Invoke(this, new StrokeSelectionMovedEventArgs(movedIds, deltaX, deltaY));
            }

            InvalidateVisual();
            return;
        }

        var selected = ResolveSelectedStrokes();
        ResetSelectionState();
        StrokeSelectionChanged?.Invoke(this, new StrokeSelectionChangedEventArgs(selected.Select(stroke => stroke.Id).ToArray()));
        InvalidateVisual();
    }

    private void AddPoints(IReadOnlyList<StrokePoint> screenPoints)
    {
        if (Page is null)
        {
            return;
        }

        foreach (var screenPoint in screenPoints)
        {
            var pdfPoint = CoordinateMapper.ScreenToPdf(screenPoint, Page, Zoom);
            if (_currentPoints.Count > 0 && Distance(_currentPoints[^1], pdfPoint) < MinimumPointDistance)
            {
                continue;
            }

            _currentPoints.Add(pdfPoint);
        }

        InvalidateVisual();
    }

    private void EraseAt(IReadOnlyList<StrokePoint> screenPoints)
    {
        if (Page is null)
        {
            return;
        }

        foreach (var screenPoint in screenPoints)
        {
            var pdfPoint = CoordinateMapper.ScreenToPdf(screenPoint, Page, Zoom);
            var hit = EnumerateStrokes().FirstOrDefault(stroke => stroke.PageIndex == Page.Index && HitTest(stroke, pdfPoint));
            if (hit is not null)
            {
                StrokeErased?.Invoke(this, new StrokeErasedEventArgs(hit.Id));
                return;
            }
        }
    }

    private IReadOnlyList<InkStroke> ResolveSelectedStrokes()
    {
        if (Page is null || _selectionStart is null || _selectionCurrent is null)
        {
            return [];
        }

        var pageStrokes = EnumerateStrokes()
            .Where(stroke => stroke.PageIndex == Page.Index)
            .ToArray();
        if (SelectionMode == InkSelectionMode.Lasso)
        {
            return StrokeSelection.SelectByLasso(pageStrokes, _selectionPoints);
        }

        var bounds = NormalizeBounds(_selectionStart.Value, _selectionCurrent.Value);
        if (Math.Abs(bounds.Right - bounds.Left) < 3 / Zoom && Math.Abs(bounds.Top - bounds.Bottom) < 3 / Zoom)
        {
            var hit = pageStrokes.LastOrDefault(stroke => HitTest(stroke, _selectionCurrent.Value));
            return hit is null ? [] : [hit];
        }

        return StrokeSelection.SelectByRectangle(pageStrokes, bounds);
    }

    private IEnumerable<InkStroke> EnumerateStrokes()
    {
        if (Strokes is null)
        {
            yield break;
        }

        foreach (var item in Strokes)
        {
            if (item is InkStroke stroke)
            {
                yield return stroke;
            }
        }
    }

    private void DrawStroke(DrawingContext drawingContext, InkStroke stroke)
    {
        DrawStrokePoints(drawingContext, stroke.Points, stroke.Tool, stroke.Color, stroke.Width, stroke.Opacity);
    }

    private void DrawPageTemplate(DrawingContext drawingContext)
    {
        if (Page is null || Page.Template is PageTemplate.Blank or PageTemplate.PdfBackground)
        {
            return;
        }

        var lineBrush = new SolidColorBrush(Color.FromRgb(214, 223, 236));
        lineBrush.Freeze();
        var dotBrush = new SolidColorBrush(Color.FromRgb(176, 188, 204));
        dotBrush.Freeze();
        var pen = new Pen(lineBrush, 0.8);
        pen.Freeze();
        var margin = 42d * Zoom;

        if (Page.Template == PageTemplate.Ruled)
        {
            for (var y = (42d + 28d) * Zoom; y < Page.Height * Zoom - margin; y += 28d * Zoom)
            {
                drawingContext.DrawLine(pen, new Point(margin, y), new Point(Page.Width * Zoom - margin, y));
            }

            return;
        }

        if (Page.Template == PageTemplate.Grid)
        {
            for (var x = margin; x < Page.Width * Zoom - margin; x += 28d * Zoom)
            {
                drawingContext.DrawLine(pen, new Point(x, margin), new Point(x, Page.Height * Zoom - margin));
            }

            for (var y = margin; y < Page.Height * Zoom - margin; y += 28d * Zoom)
            {
                drawingContext.DrawLine(pen, new Point(margin, y), new Point(Page.Width * Zoom - margin, y));
            }

            return;
        }

        for (var x = margin; x < Page.Width * Zoom - margin; x += 24d * Zoom)
        {
            for (var y = margin; y < Page.Height * Zoom - margin; y += 24d * Zoom)
            {
                drawingContext.DrawEllipse(dotBrush, null, new Point(x, y), 1.1, 1.1);
            }
        }
    }

    private void DrawSelectedBounds(DrawingContext drawingContext, ISet<Guid> selectedIds)
    {
        if (Page is null || selectedIds.Count == 0)
        {
            return;
        }

        var selectedStrokes = EnumerateStrokes()
            .Where(stroke => selectedIds.Contains(stroke.Id))
            .Select(stroke => _selectionInteraction == SelectionInteraction.Move ? stroke.MoveBy(_moveDeltaX, _moveDeltaY) : stroke)
            .ToArray();
        if (selectedStrokes.Length == 0)
        {
            return;
        }

        var bounds = UnionBounds(selectedStrokes.Select(stroke => stroke.GetBounds()));
        DrawBounds(drawingContext, bounds, Color.FromRgb(47, 111, 237), 1.4d);
    }

    private void DrawSelectionShape(DrawingContext drawingContext)
    {
        if (Page is null || _selectionInteraction != SelectionInteraction.Select || _selectionStart is null || _selectionCurrent is null)
        {
            return;
        }

        if (SelectionMode == InkSelectionMode.Rectangle)
        {
            DrawBounds(drawingContext, NormalizeBounds(_selectionStart.Value, _selectionCurrent.Value), Color.FromRgb(47, 111, 237), 1.2d);
            return;
        }

        if (_selectionPoints.Count < 2)
        {
            return;
        }

        var brush = new SolidColorBrush(Color.FromRgb(47, 111, 237));
        brush.Freeze();
        var pen = new Pen(brush, 1.2) { DashStyle = DashStyles.Dash };
        pen.Freeze();

        for (var index = 0; index + 1 < _selectionPoints.Count; index++)
        {
            drawingContext.DrawLine(pen, ToScreenPoint(_selectionPoints[index]), ToScreenPoint(_selectionPoints[index + 1]));
        }
    }

    private void DrawBounds(DrawingContext drawingContext, StrokeBounds bounds, Color color, double width)
    {
        if (Page is null || bounds.IsEmpty)
        {
            return;
        }

        var brush = new SolidColorBrush(color);
        brush.Freeze();
        var pen = new Pen(brush, width) { DashStyle = DashStyles.Dash };
        pen.Freeze();
        var topLeft = CoordinateMapper.PdfToScreen(new StrokePoint(bounds.Left, bounds.Top), Page, Zoom);
        var bottomRight = CoordinateMapper.PdfToScreen(new StrokePoint(bounds.Right, bounds.Bottom), Page, Zoom);
        var rect = new Rect(new Point(topLeft.X, topLeft.Y), new Point(bottomRight.X, bottomRight.Y));
        drawingContext.DrawRectangle(null, pen, rect);
    }

    private void DrawStrokePoints(DrawingContext drawingContext, IReadOnlyList<StrokePoint> points, InkTool tool, InkColor color, double width, double opacity)
    {
        if (Page is null || points.Count == 0)
        {
            return;
        }

        var brush = new SolidColorBrush(ToWpfColor(color, opacity));
        brush.Freeze();

        if (points.Count == 1)
        {
            var point = CoordinateMapper.PdfToScreen(points[0], Page, Zoom);
            var radius = EffectiveWidth(width, points[0].Pressure, tool) * Zoom / 2d;
            drawingContext.DrawEllipse(brush, null, new Point(point.X, point.Y), radius, radius);
            return;
        }

        for (var index = 0; index + 1 < points.Count; index++)
        {
            var first = CoordinateMapper.PdfToScreen(points[index], Page, Zoom);
            var second = CoordinateMapper.PdfToScreen(points[index + 1], Page, Zoom);
            var pressure = (points[index].Pressure + points[index + 1].Pressure) / 2d;
            var pen = new Pen(brush, EffectiveWidth(width, pressure, tool) * Zoom)
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round,
                LineJoin = PenLineJoin.Round
            };
            pen.Freeze();

            drawingContext.DrawLine(pen, new Point(first.X, first.Y), new Point(second.X, second.Y));
        }
    }

    private InkTool GetEffectiveTool(StylusDevice stylusDevice)
    {
        if (stylusDevice.Inverted || _stylusButtonEraser || HasPressedEraserButton(stylusDevice))
        {
            return InkTool.Eraser;
        }

        return Tool;
    }

    private static bool HasPressedEraserButton(StylusDevice stylusDevice)
    {
        return stylusDevice.StylusButtons
            .Cast<StylusButton>()
            .Any(button => button.StylusButtonState == StylusButtonState.Down && IsEraserStylusButton(button));
    }

    private static bool IsEraserStylusButton(StylusButton button)
    {
        var name = button.Name?.ToLowerInvariant() ?? string.Empty;
        if (name.Length == 0)
        {
            return false;
        }

        if (name.Contains("tip", StringComparison.Ordinal) ||
            name.Contains("touch", StringComparison.Ordinal) ||
            name.Contains("contact", StringComparison.Ordinal) ||
            name.Contains("primary", StringComparison.Ordinal))
        {
            return false;
        }

        return true;
    }

    private IReadOnlyList<StrokePoint> GetStylusPoints(StylusEventArgs e)
    {
        return e.GetStylusPoints(this)
            .Select(point => ToStrokePoint(point.ToPoint(), point.PressureFactor))
            .ToArray();
    }

    private StrokePoint ToStrokePoint(Point point, double pressure)
    {
        return new StrokePoint(point.X, point.Y, StrokePoint.NormalizePressure(pressure));
    }

    private static bool HitTest(InkStroke stroke, StrokePoint point)
    {
        var threshold = Math.Max(stroke.Width * 1.8d, 8d);
        if (stroke.Points.Count == 1)
        {
            return Distance(stroke.Points[0], point) <= threshold;
        }

        for (var index = 0; index + 1 < stroke.Points.Count; index++)
        {
            if (DistanceToSegment(point, stroke.Points[index], stroke.Points[index + 1]) <= threshold)
            {
                return true;
            }
        }

        return false;
    }

    private static double DistanceToSegment(StrokePoint point, StrokePoint start, StrokePoint end)
    {
        var dx = end.X - start.X;
        var dy = end.Y - start.Y;
        if (dx == 0 && dy == 0)
        {
            return Distance(point, start);
        }

        var t = ((point.X - start.X) * dx + (point.Y - start.Y) * dy) / (dx * dx + dy * dy);
        t = Math.Clamp(t, 0, 1);
        var projection = new StrokePoint(start.X + t * dx, start.Y + t * dy, point.Pressure);
        return Distance(point, projection);
    }

    private static double Distance(StrokePoint first, StrokePoint second)
    {
        var dx = first.X - second.X;
        var dy = first.Y - second.Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }

    private Point ToScreenPoint(StrokePoint pdfPoint)
    {
        if (Page is null)
        {
            return new Point();
        }

        var screen = CoordinateMapper.PdfToScreen(pdfPoint, Page, Zoom);
        return new Point(screen.X, screen.Y);
    }

    private bool HitSelectedStroke(StrokePoint point, ISet<Guid> selectedIds)
    {
        return EnumerateStrokes()
            .Any(stroke => selectedIds.Contains(stroke.Id) && HitTest(stroke, point));
    }

    private HashSet<Guid> GetSelectedStrokeIdSet()
    {
        var ids = new HashSet<Guid>();
        if (SelectedStrokeIds is null)
        {
            return ids;
        }

        foreach (var item in SelectedStrokeIds)
        {
            if (item is Guid id)
            {
                ids.Add(id);
            }
        }

        return ids;
    }

    private void ResetInputState()
    {
        _isDrawing = false;
        _currentPoints.Clear();
        ResetSelectionState();
    }

    private void ResetSelectionState()
    {
        _selectionInteraction = SelectionInteraction.None;
        _selectionStart = null;
        _selectionCurrent = null;
        _selectionPoints.Clear();
        _movingStrokeIds = [];
        _moveDeltaX = 0;
        _moveDeltaY = 0;
    }

    private static StrokeBounds NormalizeBounds(StrokePoint first, StrokePoint second)
    {
        return new StrokeBounds(
            Math.Min(first.X, second.X),
            Math.Min(first.Y, second.Y),
            Math.Max(first.X, second.X),
            Math.Max(first.Y, second.Y));
    }

    private static StrokeBounds UnionBounds(IEnumerable<StrokeBounds> bounds)
    {
        var boundList = bounds.ToArray();
        if (boundList.Length == 0)
        {
            return new StrokeBounds(0, 0, 0, 0);
        }

        return new StrokeBounds(
            boundList.Min(bound => bound.Left),
            boundList.Min(bound => bound.Bottom),
            boundList.Max(bound => bound.Right),
            boundList.Max(bound => bound.Top));
    }

    private static double EffectiveWidth(double baseWidth, double pressure, InkTool tool)
    {
        if (tool == InkTool.Highlighter)
        {
            return baseWidth;
        }

        var normalized = StrokePoint.NormalizePressure(pressure);
        return baseWidth * (0.4d + normalized * 0.95d);
    }

    private static Color ToWpfColor(InkColor color, double opacity)
    {
        var alpha = (byte)Math.Round(Math.Clamp(opacity, 0, 1) * color.A);
        return Color.FromArgb(alpha, color.R, color.G, color.B);
    }

    private void MarkStylusInput()
    {
        _lastStylusInputUtc = DateTime.UtcNow;
    }

    private bool ShouldIgnorePromotedMouse()
    {
        return (DateTime.UtcNow - _lastStylusInputUtc).TotalMilliseconds < PromotedMouseIgnoreMilliseconds;
    }

    private void WarmUpDrawingResources()
    {
        var visual = new DrawingVisual();
        using var context = visual.RenderOpen();
        var brush = new SolidColorBrush(ToWpfColor(InkColor.Black, 1));
        brush.Freeze();
        var pen = new Pen(brush, 1)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round
        };
        pen.Freeze();
        context.DrawLine(pen, new Point(0, 0), new Point(1, 1));
    }

    private static void DrawEmptyState(DrawingContext drawingContext)
    {
        var rect = new Rect(0, 0, 900, 640);
        drawingContext.DrawRectangle(new SolidColorBrush(Color.FromRgb(248, 250, 252)), new Pen(Brushes.LightGray, 1), rect);
        var dpi = VisualTreeHelper.GetDpi(Application.Current.MainWindow).PixelsPerDip;
        var text = new FormattedText(
            "打开 PDF 或新建空白笔记",
            System.Globalization.CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            new Typeface("Segoe UI"),
            18,
            Brushes.Gray,
            dpi);

        drawingContext.DrawText(text, new Point(300, 300));
    }
}

public sealed class StrokeCreatedEventArgs(InkStroke stroke) : EventArgs
{
    public InkStroke Stroke { get; } = stroke;
}

public sealed class StrokeErasedEventArgs(Guid strokeId) : EventArgs
{
    public Guid StrokeId { get; } = strokeId;
}

public sealed class StrokeSelectionChangedEventArgs(IReadOnlyList<Guid> strokeIds) : EventArgs
{
    public IReadOnlyList<Guid> StrokeIds { get; } = strokeIds;
}

public sealed class StrokeSelectionMovedEventArgs(IReadOnlyList<Guid> strokeIds, double deltaX, double deltaY) : EventArgs
{
    public IReadOnlyList<Guid> StrokeIds { get; } = strokeIds;

    public double DeltaX { get; } = deltaX;

    public double DeltaY { get; } = deltaY;
}

internal enum SelectionInteraction
{
    None,
    Select,
    Move
}
