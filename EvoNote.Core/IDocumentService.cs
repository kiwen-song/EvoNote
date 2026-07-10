namespace EvoNote.Core;

public interface IDocumentService
{
    Task<EvoDocument> OpenAsync(string path, CancellationToken cancellationToken = default);

    Task<EvoDocument> ImportPdfAsync(string pdfPath, CancellationToken cancellationToken = default);

    Task<EvoDocument> OpenProjectAsync(string projectPath, CancellationToken cancellationToken = default);

    EvoDocument CreateBlank(int pageCount = 1);

    Task SaveProjectAsync(EvoDocument document, string projectPath, CancellationToken cancellationToken = default);

    Task ExportPdfAsync(EvoDocument document, string destinationPath, CancellationToken cancellationToken = default);
}
