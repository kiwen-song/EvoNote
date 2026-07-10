using EvoNote.Core;
using System.Windows.Media;
using MediaColor = System.Windows.Media.Color;

namespace EvoNote.App;

public sealed record ToolPresetOption(string Name, InkTool Tool, InkColor Color, double Width, double Opacity)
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
