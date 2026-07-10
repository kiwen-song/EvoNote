using EvoNote.Core;

namespace EvoNote.Infrastructure;

public sealed class PdfDocumentService(
    IPdfAnnotationRepository annotationRepository,
    INoteDocumentRepository noteRepository,
    IPdfExportService pdfExportService) : IDocumentService
{
    public PdfDocumentService()
        : this(new PdfAnnotationRepository())
    {
    }

    public PdfDocumentService(IPdfAnnotationRepository annotationRepository)
        : this(annotationRepository, new NoteDocumentRepository(), new PdfExportService(annotationRepository))
    {
    }

    public Task<EvoDocument> OpenAsync(string path, CancellationToken cancellationToken = default)
    {
        if (string.Equals(Path.GetExtension(path), ".evonote", StringComparison.OrdinalIgnoreCase))
        {
            return OpenProjectAsync(path, cancellationToken);
        }

        return ImportPdfAsync(path, cancellationToken);
    }

    public async Task<EvoDocument> ImportPdfAsync(string pdfPath, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(pdfPath))
        {
            throw new ArgumentException("PDF path is required.", nameof(pdfPath));
        }

        if (!File.Exists(pdfPath))
        {
            throw new FileNotFoundException("PDF file was not found.", pdfPath);
        }

        var loadResult = await annotationRepository.LoadAsync(pdfPath, cancellationToken);
        var renderPath = await annotationRepository.CreateRenderCopyAsync(pdfPath, cancellationToken);
        var document = new EvoDocument(pdfPath, renderPath, loadResult.Pages, loadResult.Strokes)
        {
            SourcePath = pdfPath,
            PdfSourcePath = pdfPath,
            RenderPath = renderPath
        };
        return document;
    }

    public async Task<EvoDocument> OpenProjectAsync(string projectPath, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(projectPath))
        {
            throw new ArgumentException("Project path is required.", nameof(projectPath));
        }

        if (!File.Exists(projectPath))
        {
            throw new FileNotFoundException("Project file was not found.", projectPath);
        }

        var document = await noteRepository.LoadAsync(projectPath, cancellationToken);
        if (!string.IsNullOrWhiteSpace(document.PdfSourcePath) && File.Exists(document.PdfSourcePath))
        {
            document.RenderPath = await annotationRepository.CreateRenderCopyAsync(document.PdfSourcePath, cancellationToken);
        }

        document.ProjectPath = projectPath;
        document.IsDirty = false;
        return document;
    }

    public EvoDocument CreateBlank(int pageCount = 1)
    {
        if (pageCount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(pageCount), "Page count must be greater than zero.");
        }

        var pages = Enumerable.Range(0, pageCount).Select(index => PageInfo.A4(index, EvoDocument.DefaultBlankTemplate));
        return new EvoDocument(null, null, pages, []);
    }

    public async Task SaveProjectAsync(EvoDocument document, string projectPath, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);

        await noteRepository.SaveAsync(document, projectPath, cancellationToken);
    }

    public Task ExportPdfAsync(EvoDocument document, string destinationPath, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);

        return pdfExportService.ExportAsync(document, destinationPath, cancellationToken);
    }
}
