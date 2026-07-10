namespace EvoNote.Core;

public sealed record PageBackground(PageTemplate Template, int? PdfPageIndex = null)
{
    public static PageBackground Blank(PageTemplate template = PageTemplate.Ruled)
    {
        return new PageBackground(template);
    }

    public static PageBackground Pdf(int pageIndex)
    {
        if (pageIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(pageIndex), "PDF page index cannot be negative.");
        }

        return new PageBackground(PageTemplate.PdfBackground, pageIndex);
    }
}
