using EvoNote.Core;

namespace EvoNote.Tests;

public sealed class AnnotationSessionTests
{
    [Fact]
    public void UndoRedo_RestoresAddedStroke()
    {
        var session = new AnnotationSession();
        var stroke = InkStroke.Create(0, InkTool.Pen, InkColor.Black, 2, 1, [new StrokePoint(10, 10), new StrokePoint(20, 20)]);

        session.AddStroke(stroke);
        Assert.Single(session.Strokes);

        Assert.True(session.Undo());
        Assert.Empty(session.Strokes);

        Assert.True(session.Redo());
        Assert.Single(session.Strokes);
        Assert.Equal(stroke.Id, session.Strokes[0].Id);
    }

    [Fact]
    public void RemoveStroke_IsUndoable()
    {
        var session = new AnnotationSession();
        var stroke = InkStroke.Create(0, InkTool.Pen, InkColor.Blue, 3, 1, [new StrokePoint(10, 10)]);
        session.AddStroke(stroke);

        Assert.True(session.RemoveStroke(stroke.Id));
        Assert.Empty(session.Strokes);

        Assert.True(session.Undo());
        Assert.Single(session.Strokes);
    }

    [Fact]
    public void ReplaceStrokes_IsUndoable()
    {
        var session = new AnnotationSession();
        var stroke = InkStroke.Create(0, InkTool.Pen, InkColor.Black, 2, 1, [new StrokePoint(10, 10), new StrokePoint(20, 20)]);
        session.AddStroke(stroke);

        var moved = stroke.MoveBy(5, -3);

        Assert.True(session.ReplaceStrokes([stroke], [moved]));
        Assert.Equal(15, session.Strokes[0].Points[0].X);
        Assert.Equal(7, session.Strokes[0].Points[0].Y);

        Assert.True(session.Undo());
        Assert.Equal(10, session.Strokes[0].Points[0].X);
        Assert.Equal(10, session.Strokes[0].Points[0].Y);

        Assert.True(session.Redo());
        Assert.Equal(15, session.Strokes[0].Points[0].X);
        Assert.Equal(7, session.Strokes[0].Points[0].Y);
    }

    [Fact]
    public void RemoveStrokes_RemovesBatchAsSingleUndoStep()
    {
        var session = new AnnotationSession();
        var first = InkStroke.Create(0, InkTool.Pen, InkColor.Black, 2, 1, [new StrokePoint(10, 10)]);
        var second = InkStroke.Create(0, InkTool.Pen, InkColor.Blue, 2, 1, [new StrokePoint(20, 20)]);
        session.AddStrokes([first, second]);

        Assert.True(session.RemoveStrokes([first.Id, second.Id]));
        Assert.Empty(session.Strokes);

        Assert.True(session.Undo());
        Assert.Equal(2, session.Strokes.Count);
    }
}
