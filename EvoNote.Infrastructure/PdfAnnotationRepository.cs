using EvoNote.Core;
using iText.Kernel.Colors;
using iText.Kernel.Pdf.Canvas;
using iText.Kernel.Pdf;
using iText.Kernel.Pdf.Annot;
using PdfPageSize = iText.Kernel.Geom.PageSize;

namespace EvoNote.Infrastructure;

public sealed class PdfAnnotationRepository : IPdfAnnotationRepository
{
    private const string MarkerPrefix = "EvoNote:";
    private const double PageMargin = 42d;
    private const double RuledLineSpacing = 28d;
    private const double GridSpacing = 28d;
    private const double DotGridSpacing = 24d;
    private static readonly DeviceRgb TemplateLineColor = new(214, 223, 236);
    private static readonly DeviceRgb TemplateDotColor = new(176, 188, 204);
    private static readonly PdfName TypeName = new("Type");
    private static readonly PdfName AnnotName = new("Annot");
    private static readonly PdfName SubtypeName = new("Subtype");
    private static readonly PdfName InkName = new("Ink");
    private static readonly PdfName RectName = new("Rect");
    private static readonly PdfName InkListName = new("InkList");
    private static readonly PdfName ColorName = new("C");
    private static readonly PdfName BorderName = new("Border");
    private static readonly PdfName NameName = new("NM");
    private static readonly PdfName ContentsName = new("Contents");
    private static readonly PdfName OpacityName = new("CA");
    private static readonly PdfName ToolName = new("EvoNoteTool");
    private static readonly PdfName WidthName = new("EvoNoteWidth");
    private static readonly PdfName PressureName = new("EvoNotePressure");

    public Task<PdfLoadResult> LoadAsync(string pdfPath, CancellationToken cancellationToken = default)
    {
        return Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            using var reader = new PdfReader(pdfPath);
            using var pdf = new PdfDocument(reader);

            var pages = new List<PageInfo>();
            var strokes = new List<InkStroke>();

            for (var pageIndex = 0; pageIndex < pdf.GetNumberOfPages(); pageIndex++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var page = pdf.GetPage(pageIndex + 1);
                var size = page.GetPageSize();
                pages.Add(new PageInfo(pageIndex, size.GetWidth(), size.GetHeight(), PageTemplate.PdfBackground, pageIndex));

                foreach (var annotation in page.GetAnnotations())
                {
                    if (TryReadStroke(annotation, pageIndex, out var stroke))
                    {
                        strokes.Add(stroke);
                    }
                }
            }

            return new PdfLoadResult(pages, strokes);
        }, cancellationToken);
    }

    public async Task<string> CreateRenderCopyAsync(string pdfPath, CancellationToken cancellationToken = default)
    {
        var tempPath = CreateTempPdfPath();

        await Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            using var reader = new PdfReader(pdfPath);
            using var writer = new PdfWriter(tempPath);
            using var pdf = new PdfDocument(reader, writer);
            RemoveOwnAnnotations(pdf);
        }, cancellationToken);

        return tempPath;
    }

    public async Task SaveAsync(string? sourcePath, string destinationPath, IReadOnlyList<PageInfo> pages, IReadOnlyList<InkStroke> strokes, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(destinationPath);
        ArgumentNullException.ThrowIfNull(pages);
        ArgumentNullException.ThrowIfNull(strokes);

        if (pages.Count == 0)
        {
            throw new InvalidOperationException("Cannot save a document with no pages.");
        }

        var destinationDirectory = Path.GetDirectoryName(Path.GetFullPath(destinationPath));
        if (!string.IsNullOrWhiteSpace(destinationDirectory))
        {
            Directory.CreateDirectory(destinationDirectory);
        }

        var tempOutput = CreateTempPdfPath(destinationDirectory);

        await Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (string.IsNullOrWhiteSpace(sourcePath))
            {
                WriteBlankDocument(tempOutput, pages, strokes);
            }
            else
            {
                WriteExistingDocument(sourcePath, tempOutput, pages, strokes);
            }

            ValidatePdf(tempOutput);
            ReplaceDestination(tempOutput, destinationPath);
        }, cancellationToken);
    }

    private static void WriteBlankDocument(string outputPath, IReadOnlyList<PageInfo> pages, IReadOnlyList<InkStroke> strokes)
    {
        using var writer = new PdfWriter(outputPath);
        using var pdf = new PdfDocument(writer);

        foreach (var page in pages)
        {
            var pdfPage = pdf.AddNewPage(new PdfPageSize((float)page.Width, (float)page.Height));
            DrawPageTemplate(pdfPage, page);
        }

        AddStrokes(pdf, strokes);
    }

    private static void WriteExistingDocument(string sourcePath, string outputPath, IReadOnlyList<PageInfo> pages, IReadOnlyList<InkStroke> strokes)
    {
        using var reader = new PdfReader(sourcePath);
        using var sourcePdf = new PdfDocument(reader);
        using var writer = new PdfWriter(outputPath);
        using var pdf = new PdfDocument(writer);

        foreach (var page in pages)
        {
            if (page.Template == PageTemplate.PdfBackground &&
                page.SourcePageIndex is { } sourcePageIndex &&
                sourcePageIndex >= 0 &&
                sourcePageIndex < sourcePdf.GetNumberOfPages())
            {
                sourcePdf.CopyPagesTo(sourcePageIndex + 1, sourcePageIndex + 1, pdf);
            }
            else
            {
                var pdfPage = pdf.AddNewPage(new PdfPageSize((float)page.Width, (float)page.Height));
                DrawPageTemplate(pdfPage, page);
            }
        }

        RemoveOwnAnnotations(pdf);
        AddStrokes(pdf, strokes);
    }

    private static void DrawPageTemplate(PdfPage pdfPage, PageInfo page)
    {
        if (page.Template is PageTemplate.Blank or PageTemplate.PdfBackground)
        {
            return;
        }

        var canvas = new PdfCanvas(pdfPage);
        if (page.Template == PageTemplate.Ruled)
        {
            canvas.SetStrokeColor(TemplateLineColor);
            canvas.SetLineWidth(0.7f);
            for (var y = page.Height - PageMargin - RuledLineSpacing; y > PageMargin; y -= RuledLineSpacing)
            {
                canvas.MoveTo(PageMargin, y);
                canvas.LineTo(page.Width - PageMargin, y);
            }

            canvas.Stroke();
            return;
        }

        if (page.Template == PageTemplate.Grid)
        {
            canvas.SetStrokeColor(TemplateLineColor);
            canvas.SetLineWidth(0.5f);
            for (var x = PageMargin; x < page.Width - PageMargin; x += GridSpacing)
            {
                canvas.MoveTo(x, PageMargin);
                canvas.LineTo(x, page.Height - PageMargin);
            }

            for (var y = PageMargin; y < page.Height - PageMargin; y += GridSpacing)
            {
                canvas.MoveTo(PageMargin, y);
                canvas.LineTo(page.Width - PageMargin, y);
            }

            canvas.Stroke();
            return;
        }

        canvas.SetFillColor(TemplateDotColor);
        for (var x = PageMargin; x < page.Width - PageMargin; x += DotGridSpacing)
        {
            for (var y = PageMargin; y < page.Height - PageMargin; y += DotGridSpacing)
            {
                canvas.Circle(x, y, 0.9d);
                canvas.Fill();
            }
        }
    }

    private static void AddStrokes(PdfDocument pdf, IReadOnlyList<InkStroke> strokes)
    {
        foreach (var stroke in strokes)
        {
            if (stroke.PageIndex >= pdf.GetNumberOfPages())
            {
                throw new InvalidOperationException($"Stroke {stroke.Id} targets missing page {stroke.PageIndex + 1}.");
            }

            var page = pdf.GetPage(stroke.PageIndex + 1);
            page.AddAnnotation(CreateAnnotation(stroke));
        }
    }

    private static PdfAnnotation CreateAnnotation(InkStroke stroke)
    {
        var dictionary = new PdfDictionary();
        dictionary.Put(TypeName, AnnotName);
        dictionary.Put(SubtypeName, InkName);
        dictionary.Put(RectName, ToRectArray(stroke.GetBounds()));
        dictionary.Put(InkListName, ToInkList(stroke));
        dictionary.Put(ColorName, ToColorArray(stroke.Color));
        dictionary.Put(BorderName, ToBorderArray(stroke.Width));
        dictionary.Put(NameName, new PdfString(MarkerPrefix + stroke.Id));
        dictionary.Put(ContentsName, new PdfString("EvoNote ink stroke"));
        dictionary.Put(OpacityName, new PdfNumber(stroke.Opacity));
        dictionary.Put(ToolName, new PdfString(stroke.Tool.ToString()));
        dictionary.Put(WidthName, new PdfNumber(stroke.Width));
        dictionary.Put(PressureName, ToPressureArray(stroke));

        var annotation = PdfAnnotation.MakeAnnotation(dictionary);
        annotation.SetFlag(PdfAnnotation.PRINT);
        return annotation;
    }

    private static bool TryReadStroke(PdfAnnotation annotation, int pageIndex, out InkStroke stroke)
    {
        stroke = null!;
        var dictionary = annotation.GetPdfObject();

        if (!InkName.Equals(dictionary.GetAsName(SubtypeName)))
        {
            return false;
        }

        var name = dictionary.GetAsString(NameName)?.ToUnicodeString();
        if (name is null || !name.StartsWith(MarkerPrefix, StringComparison.Ordinal))
        {
            return false;
        }

        if (!Guid.TryParse(name[MarkerPrefix.Length..], out var id))
        {
            return false;
        }

        var points = ReadInkPoints(dictionary.GetAsArray(InkListName), dictionary.GetAsArray(PressureName));
        if (points.Count == 0)
        {
            return false;
        }

        var color = ReadColor(dictionary.GetAsArray(ColorName));
        var width = dictionary.GetAsNumber(WidthName)?.DoubleValue() ?? ReadBorderWidth(dictionary.GetAsArray(BorderName));
        var opacity = dictionary.GetAsNumber(OpacityName)?.DoubleValue() ?? color.A / 255d;
        var toolText = dictionary.GetAsString(ToolName)?.ToUnicodeString();
        var tool = Enum.TryParse<InkTool>(toolText, out var parsedTool) ? parsedTool : InkTool.Pen;

        stroke = new InkStroke(id, pageIndex, tool, color, width, opacity, points);
        return true;
    }

    private static List<StrokePoint> ReadInkPoints(PdfArray? inkList, PdfArray? pressureArray)
    {
        var points = new List<StrokePoint>();
        if (inkList is null || inkList.Size() == 0)
        {
            return points;
        }

        var firstPath = inkList.GetAsArray(0);
        if (firstPath is null)
        {
            return points;
        }

        for (var index = 0; index + 1 < firstPath.Size(); index += 2)
        {
            var x = firstPath.GetAsNumber(index)?.DoubleValue();
            var y = firstPath.GetAsNumber(index + 1)?.DoubleValue();
            if (x.HasValue && y.HasValue)
            {
                var pressure = pressureArray?.GetAsNumber(index / 2)?.DoubleValue() ?? StrokePoint.DefaultPressure;
                points.Add(new StrokePoint(x.Value, y.Value, StrokePoint.NormalizePressure(pressure)));
            }
        }

        return points;
    }

    private static InkColor ReadColor(PdfArray? colorArray)
    {
        if (colorArray is null || colorArray.Size() < 3)
        {
            return InkColor.Black;
        }

        var r = ToByte(colorArray.GetAsNumber(0)?.DoubleValue() ?? 0);
        var g = ToByte(colorArray.GetAsNumber(1)?.DoubleValue() ?? 0);
        var b = ToByte(colorArray.GetAsNumber(2)?.DoubleValue() ?? 0);
        return new InkColor(r, g, b);
    }

    private static double ReadBorderWidth(PdfArray? borderArray)
    {
        if (borderArray is null || borderArray.Size() < 3)
        {
            return 2d;
        }

        return Math.Max(0.1d, borderArray.GetAsNumber(2)?.DoubleValue() ?? 2d);
    }

    private static void RemoveOwnAnnotations(PdfDocument pdf)
    {
        for (var pageIndex = 1; pageIndex <= pdf.GetNumberOfPages(); pageIndex++)
        {
            var page = pdf.GetPage(pageIndex);
            var annotations = page.GetAnnotations().ToArray();
            foreach (var annotation in annotations)
            {
                var name = annotation.GetPdfObject().GetAsString(NameName)?.ToUnicodeString();
                if (name?.StartsWith(MarkerPrefix, StringComparison.Ordinal) == true)
                {
                    page.RemoveAnnotation(annotation);
                }
            }
        }
    }

    private static PdfArray ToRectArray(StrokeBounds bounds)
    {
        var array = new PdfArray();
        array.Add(new PdfNumber(bounds.Left));
        array.Add(new PdfNumber(bounds.Bottom));
        array.Add(new PdfNumber(bounds.Right));
        array.Add(new PdfNumber(bounds.Top));
        return array;
    }

    private static PdfArray ToInkList(InkStroke stroke)
    {
        var path = new PdfArray();
        var points = stroke.Points.Count == 1
            ? [stroke.Points[0], new StrokePoint(stroke.Points[0].X + 0.1, stroke.Points[0].Y + 0.1)]
            : stroke.Points;

        foreach (var point in points)
        {
            path.Add(new PdfNumber(point.X));
            path.Add(new PdfNumber(point.Y));
        }

        var inkList = new PdfArray();
        inkList.Add(path);
        return inkList;
    }

    private static PdfArray ToColorArray(InkColor color)
    {
        var array = new PdfArray();
        array.Add(new PdfNumber(color.R / 255d));
        array.Add(new PdfNumber(color.G / 255d));
        array.Add(new PdfNumber(color.B / 255d));
        return array;
    }

    private static PdfArray ToBorderArray(double width)
    {
        var array = new PdfArray();
        array.Add(new PdfNumber(0));
        array.Add(new PdfNumber(0));
        array.Add(new PdfNumber(width));
        return array;
    }

    private static PdfArray ToPressureArray(InkStroke stroke)
    {
        var array = new PdfArray();
        var points = stroke.Points.Count == 1
            ? [stroke.Points[0], stroke.Points[0]]
            : stroke.Points;

        foreach (var point in points)
        {
            array.Add(new PdfNumber(StrokePoint.NormalizePressure(point.Pressure)));
        }

        return array;
    }

    private static byte ToByte(double value)
    {
        var clamped = Math.Clamp(value, 0, 1);
        return (byte)Math.Round(clamped * 255d);
    }

    private static void ValidatePdf(string path)
    {
        using var reader = new PdfReader(path);
        using var pdf = new PdfDocument(reader);

        if (pdf.GetNumberOfPages() == 0)
        {
            throw new InvalidOperationException("The saved PDF contains no pages.");
        }
    }

    private static void ReplaceDestination(string tempOutput, string destinationPath)
    {
        var destinationFullPath = Path.GetFullPath(destinationPath);

        if (File.Exists(destinationFullPath))
        {
            File.Copy(destinationFullPath, destinationFullPath + ".bak", overwrite: true);
        }

        File.Move(tempOutput, destinationFullPath, overwrite: true);
    }

    private static string CreateTempPdfPath(string? directory = null)
    {
        var baseDirectory = string.IsNullOrWhiteSpace(directory) ? Path.GetTempPath() : directory;
        return Path.Combine(baseDirectory, $"evonote-{Guid.NewGuid():N}.pdf");
    }
}
