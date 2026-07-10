namespace EvoNote.Core;

public sealed record PdfLoadResult(IReadOnlyList<PageInfo> Pages, IReadOnlyList<InkStroke> Strokes);
