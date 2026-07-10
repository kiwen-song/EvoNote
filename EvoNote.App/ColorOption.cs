using EvoNote.Core;
using System.Windows.Media;
using MediaColor = System.Windows.Media.Color;

namespace EvoNote.App;

public sealed record ColorOption(string Name, InkColor Color)
{
    public Brush Brush
    {
        get
        {
            var brush = new SolidColorBrush(MediaColor.FromArgb(Color.A, Color.R, Color.G, Color.B));
            brush.Freeze();
            return brush;
        }
    }
}
