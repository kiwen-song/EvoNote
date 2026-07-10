using EvoNote.Core;
using iText.IO.Font.Constants;
using iText.Kernel.Colors;
using iText.Kernel.Font;
using iText.Kernel.Pdf;
using iText.Kernel.Pdf.Canvas;

namespace EvoNote.Infrastructure;

public sealed class PdfExportService(IPdfAnnotationRepository annotationRepository) : IPdfExportService
{
    public PdfExportService()
        : this(new PdfAnnotationRepository())
    {
    }

    public async Task ExportAsync(EvoDocument document, string destinationPath, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);

        await annotationRepository.SaveAsync(
            document.PdfSourcePath,
            destinationPath,
            document.Pages,
            document.GetVisibleStrokes(),
            cancellationToken);

        var drawableElements = document.VisibleElements
            .Where(element => element.Type is EvoElementType.Text or EvoElementType.Shape)
            .ToArray();
        if (drawableElements.Length == 0)
        {
            return;
        }

        var directory = Path.GetDirectoryName(Path.GetFullPath(destinationPath));
        var tempPath = Path.Combine(directory ?? Path.GetTempPath(), $"evonote-export-{Guid.NewGuid():N}.pdf");
        try
        {
            await Task.Run(() =>
            {
                using var reader = new PdfReader(destinationPath);
                using var writer = new PdfWriter(tempPath);
                using var pdf = new PdfDocument(reader, writer);
                DrawElements(pdf, drawableElements);
            }, cancellationToken);

            File.Move(tempPath, destinationPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
        }
    }

    private static void DrawElements(PdfDocument pdf, IReadOnlyList<EvoElement> elements)
    {
        var font = PdfFontFactory.CreateFont(StandardFonts.HELVETICA);
        foreach (var element in elements)
        {
            if (element.PageIndex < 0 || element.PageIndex >= pdf.GetNumberOfPages())
            {
                continue;
            }

            var page = pdf.GetPage(element.PageIndex + 1);
            var canvas = new PdfCanvas(page);
            if (element.Type == EvoElementType.Text && element.Text is not null)
            {
                DrawText(canvas, font, element.Text);
            }
            else if (element.Type == EvoElementType.Shape && element.Shape is not null)
            {
                DrawShape(canvas, element.Shape);
            }
        }
    }

    private static void DrawText(PdfCanvas canvas, PdfFont font, TextElementData text)
    {
        canvas.SaveState();
        canvas.SetFillColor(ToColor(text.Color));
        canvas.BeginText();
        canvas.SetFontAndSize(font, (float)Math.Max(1d, text.FontSize));
        canvas.MoveText(text.X, text.Y);
        canvas.ShowText(text.Text);
        canvas.EndText();
        canvas.RestoreState();
    }

    private static void DrawShape(PdfCanvas canvas, ShapeElementData shape)
    {
        canvas.SaveState();
        canvas.SetStrokeColor(ToColor(shape.Color));
        canvas.SetLineWidth((float)Math.Max(0.1d, shape.Width));

        var left = Math.Min(shape.Start.X, shape.End.X);
        var right = Math.Max(shape.Start.X, shape.End.X);
        var bottom = Math.Min(shape.Start.Y, shape.End.Y);
        var top = Math.Max(shape.Start.Y, shape.End.Y);

        if (shape.Kind == ShapeKind.Rectangle)
        {
            canvas.Rectangle(left, bottom, right - left, top - bottom);
            canvas.Stroke();
        }
        else if (shape.Kind == ShapeKind.Ellipse)
        {
            canvas.Ellipse(left, bottom, right, top);
            canvas.Stroke();
        }
        else
        {
            canvas.MoveTo(shape.Start.X, shape.Start.Y);
            canvas.LineTo(shape.End.X, shape.End.Y);
            canvas.Stroke();
            if (shape.Kind == ShapeKind.Arrow)
            {
                DrawArrowHead(canvas, shape);
            }
        }

        canvas.RestoreState();
    }

    private static void DrawArrowHead(PdfCanvas canvas, ShapeElementData shape)
    {
        var dx = shape.End.X - shape.Start.X;
        var dy = shape.End.Y - shape.Start.Y;
        var length = Math.Sqrt(dx * dx + dy * dy);
        if (length <= 0)
        {
            return;
        }

        var ux = dx / length;
        var uy = dy / length;
        var size = Math.Max(8d, shape.Width * 4d);
        var leftX = shape.End.X - ux * size - uy * size * 0.45d;
        var leftY = shape.End.Y - uy * size + ux * size * 0.45d;
        var rightX = shape.End.X - ux * size + uy * size * 0.45d;
        var rightY = shape.End.Y - uy * size - ux * size * 0.45d;

        canvas.MoveTo(shape.End.X, shape.End.Y);
        canvas.LineTo(leftX, leftY);
        canvas.MoveTo(shape.End.X, shape.End.Y);
        canvas.LineTo(rightX, rightY);
        canvas.Stroke();
    }

    private static DeviceRgb ToColor(InkColor color)
    {
        return new DeviceRgb(color.R, color.G, color.B);
    }
}
