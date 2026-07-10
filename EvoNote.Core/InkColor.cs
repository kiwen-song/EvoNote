namespace EvoNote.Core;

public readonly record struct InkColor(byte R, byte G, byte B, byte A = 255)
{
    public static InkColor Black { get; } = new(20, 20, 20);

    public static InkColor Red { get; } = new(220, 48, 48);

    public static InkColor Blue { get; } = new(35, 94, 220);

    public static InkColor Yellow { get; } = new(255, 214, 64);
}
