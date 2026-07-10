namespace EvoNote.Core;

public interface IPdfExportService
{
    Task ExportAsync(EvoDocument document, string destinationPath, CancellationToken cancellationToken = default);
}
