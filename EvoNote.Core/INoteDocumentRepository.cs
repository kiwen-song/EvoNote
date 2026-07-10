namespace EvoNote.Core;

public interface INoteDocumentRepository
{
    Task<EvoDocument> LoadAsync(string projectPath, CancellationToken cancellationToken = default);

    Task SaveAsync(EvoDocument document, string projectPath, CancellationToken cancellationToken = default);
}

