namespace EvoNote.Core;

public sealed record RenderedPage(int PageIndex, int Width, int Height, byte[] BgraPixels);
