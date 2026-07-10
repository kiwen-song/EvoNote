namespace EvoNote.Core;

public interface IPdfAnnotationRepository
{
    Task<PdfLoadResult> LoadAsync(string pdfPath, CancellationToken cancellationToken = default);

    Task<string> CreateRenderCopyAsync(string pdfPath, CancellationToken cancellationToken = default);

    Task SaveAsync(string? sourcePath, string destinationPath, IReadOnlyList<PageInfo> pages, IReadOnlyList<InkStroke> strokes, CancellationToken cancellationToken = default);
}
