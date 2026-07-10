using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Serialization;
using EvoNote.Core;

namespace EvoNote.Infrastructure;

public sealed class NoteDocumentRepository : INoteDocumentRepository
{
    private const int CurrentVersion = 1;
    private const string DocumentEntryName = "document.json";
    private const string PdfEntryName = "background.pdf";
    private static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions();

    public async Task<EvoDocument> LoadAsync(string projectPath, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(projectPath))
        {
            throw new ArgumentException("Project path is required.", nameof(projectPath));
        }

        await using var stream = File.OpenRead(projectPath);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
        var documentEntry = archive.GetEntry(DocumentEntryName) ?? throw new InvalidDataException("The project does not contain document.json.");

        await using var documentStream = documentEntry.Open();
        var dto = await JsonSerializer.DeserializeAsync<DocumentDto>(documentStream, JsonOptions, cancellationToken)
            ?? throw new InvalidDataException("The project document is empty.");

        var pages = dto.Pages.Select(ToPage).ToArray();
        string? pdfPath = null;
        if (!string.IsNullOrWhiteSpace(dto.PdfAssetName))
        {
            var pdfEntry = archive.GetEntry(dto.PdfAssetName);
            if (pdfEntry is not null)
            {
                pdfPath = Path.Combine(Path.GetTempPath(), $"evonote-project-pdf-{Guid.NewGuid():N}.pdf");
                await using var pdfStream = pdfEntry.Open();
                await using var fileStream = File.Create(pdfPath);
                await pdfStream.CopyToAsync(fileStream, cancellationToken);
            }
        }

        var document = new EvoDocument(pdfPath, pdfPath, pages, []);
        document.ProjectPath = projectPath;
        document.SourcePath = pdfPath;
        document.PdfSourcePath = pdfPath;
        document.IsDirty = false;
        document.LoadAnnotationsFromLayers();
        return document;
    }

    public async Task SaveAsync(EvoDocument document, string projectPath, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (string.IsNullOrWhiteSpace(projectPath))
        {
            throw new ArgumentException("Project path is required.", nameof(projectPath));
        }

        var fullPath = Path.GetFullPath(projectPath);
        var directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var tempPath = Path.Combine(directory ?? Path.GetTempPath(), $"evonote-project-{Guid.NewGuid():N}.evonote");
        try
        {
            await using (var stream = File.Create(tempPath))
            using (var archive = new ZipArchive(stream, ZipArchiveMode.Create))
            {
                var pdfAssetName = TryGetExistingPdfPath(document, out var pdfPath) ? PdfEntryName : null;
                var dto = ToDocumentDto(document, pdfAssetName);
                var documentEntry = archive.CreateEntry(DocumentEntryName, CompressionLevel.Optimal);
                await using (var documentStream = documentEntry.Open())
                {
                    await JsonSerializer.SerializeAsync(documentStream, dto, JsonOptions, cancellationToken);
                }

                if (pdfAssetName is not null && pdfPath is not null)
                {
                    var pdfEntry = archive.CreateEntry(pdfAssetName, CompressionLevel.Optimal);
                    await using var entryStream = pdfEntry.Open();
                    await using var pdfStream = File.OpenRead(pdfPath);
                    await pdfStream.CopyToAsync(entryStream, cancellationToken);
                }
            }

            File.Move(tempPath, fullPath, overwrite: true);
            document.ProjectPath = fullPath;
            document.IsDirty = false;
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
        }
    }

    private static bool TryGetExistingPdfPath(EvoDocument document, out string? pdfPath)
    {
        pdfPath = document.PdfSourcePath;
        return !string.IsNullOrWhiteSpace(pdfPath) && File.Exists(pdfPath);
    }

    private static DocumentDto ToDocumentDto(EvoDocument document, string? pdfAssetName)
    {
        return new DocumentDto(
            CurrentVersion,
            pdfAssetName,
            document.Pages.Select(page => new PageDto(
                page.Index,
                page.Width,
                page.Height,
                page.Template,
                page.SourcePageIndex,
                page.CurrentLayerIndex,
                page.Layers.Select(layer => new LayerDto(
                    layer.Id,
                    layer.Name,
                    layer.IsVisible,
                    layer.Elements.Select(ToElementDto).ToArray())).ToArray())).ToArray());
    }

    private static PageInfo ToPage(PageDto dto)
    {
        var page = new PageInfo(dto.Index, dto.Width, dto.Height, dto.Template, dto.SourcePageIndex)
        {
            Layers = dto.Layers.Select(layer => new EvoLayer(
                layer.Id,
                layer.Name,
                layer.IsVisible,
                layer.Elements.Select(ToElement))).ToList(),
            CurrentLayerIndex = dto.CurrentLayerIndex
        };
        page.EnsureLayer();
        return page;
    }

    private static ElementDto ToElementDto(EvoElement element)
    {
        return new ElementDto(element.Id, element.Type, element.Stroke, element.Text, element.Image, element.Shape);
    }

    private static EvoElement ToElement(ElementDto dto)
    {
        return new EvoElement(dto.Id, dto.Type, dto.Stroke, dto.Text, dto.Image, dto.Shape);
    }

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }

    private sealed record DocumentDto(int Version, string? PdfAssetName, PageDto[] Pages);

    private sealed record PageDto(
        int Index,
        double Width,
        double Height,
        PageTemplate Template,
        int? SourcePageIndex,
        int CurrentLayerIndex,
        LayerDto[] Layers);

    private sealed record LayerDto(Guid Id, string Name, bool IsVisible, ElementDto[] Elements);

    private sealed record ElementDto(
        Guid Id,
        EvoElementType Type,
        InkStroke? Stroke,
        TextElementData? Text,
        ImageElementData? Image,
        ShapeElementData? Shape);
}
