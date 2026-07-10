namespace EvoNote.Core;

public readonly record struct StrokePoint(double X, double Y, double Pressure)
{
    public const double DefaultPressure = 0.65d;

    public StrokePoint(double x, double y)
        : this(x, y, DefaultPressure)
    {
    }

    public static double NormalizePressure(double pressure)
    {
        if (double.IsNaN(pressure) || double.IsInfinity(pressure))
        {
            return DefaultPressure;
        }

        return Math.Clamp(pressure, 0.05d, 1d);
    }
}
