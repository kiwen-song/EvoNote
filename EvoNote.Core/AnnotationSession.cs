namespace EvoNote.Core;

public sealed class AnnotationSession
{
    private readonly List<InkStroke> _strokes = [];
    private readonly Stack<StrokeChange> _undo = [];
    private readonly Stack<StrokeChange> _redo = [];

    public IReadOnlyList<InkStroke> Strokes => _strokes;

    public bool CanUndo => _undo.Count > 0;

    public bool CanRedo => _redo.Count > 0;

    public void Load(IEnumerable<InkStroke> strokes)
    {
        ArgumentNullException.ThrowIfNull(strokes);

        _strokes.Clear();
        _strokes.AddRange(strokes);
        _undo.Clear();
        _redo.Clear();
    }

    public void AddStroke(InkStroke stroke)
    {
        ArgumentNullException.ThrowIfNull(stroke);

        AddStrokes([stroke]);
    }

    public void AddStrokes(IEnumerable<InkStroke> strokes)
    {
        ArgumentNullException.ThrowIfNull(strokes);

        var strokeList = strokes.ToArray();
        if (strokeList.Length == 0)
        {
            return;
        }

        _strokes.AddRange(strokeList);
        PushChange([], strokeList);
    }

    public bool RemoveStroke(Guid strokeId)
    {
        var stroke = _strokes.FirstOrDefault(item => item.Id == strokeId);
        if (stroke is null)
        {
            return false;
        }

        RemoveStrokes([stroke.Id]);
        return true;
    }

    public bool RemoveStrokes(IEnumerable<Guid> strokeIds)
    {
        ArgumentNullException.ThrowIfNull(strokeIds);

        var ids = strokeIds.ToHashSet();
        if (ids.Count == 0)
        {
            return false;
        }

        var removed = _strokes.Where(stroke => ids.Contains(stroke.Id)).ToArray();
        if (removed.Length == 0)
        {
            return false;
        }

        RemoveByIds(ids);
        PushChange(removed, []);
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

        RemoveByIds(removed.Select(stroke => stroke.Id).ToHashSet());
        _strokes.AddRange(added);
        PushChange(removed, added);
        return true;
    }

    public bool Undo()
    {
        if (!_undo.TryPop(out var operation))
        {
            return false;
        }

        ApplyInverse(operation);
        _redo.Push(operation);
        return true;
    }

    public bool Redo()
    {
        if (!_redo.TryPop(out var operation))
        {
            return false;
        }

        Apply(operation);
        _undo.Push(operation);
        return true;
    }

    private void Apply(StrokeChange operation)
    {
        RemoveByIds(operation.Removed.Select(stroke => stroke.Id).ToHashSet());
        _strokes.AddRange(operation.Added);
    }

    private void ApplyInverse(StrokeChange operation)
    {
        RemoveByIds(operation.Added.Select(stroke => stroke.Id).ToHashSet());
        _strokes.AddRange(operation.Removed);
    }

    private void PushChange(IReadOnlyList<InkStroke> removed, IReadOnlyList<InkStroke> added)
    {
        _undo.Push(new StrokeChange(removed, added));
        _redo.Clear();
    }

    private void RemoveByIds(ISet<Guid> ids)
    {
        if (ids.Count == 0)
        {
            return;
        }

        _strokes.RemoveAll(stroke => ids.Contains(stroke.Id));
    }

    private sealed record StrokeChange(IReadOnlyList<InkStroke> Removed, IReadOnlyList<InkStroke> Added);
}
