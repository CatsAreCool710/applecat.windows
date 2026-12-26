using System.Windows.Media;
using AppleCat.Core;

namespace AppleCat;

/// <summary>The colours that the shared code works out, as WPF has them.</summary>
internal static class Readable
{
    public const double Enough = ReadableColors.Enough;

    public static Color From(Irc.Text.TextColor color) => Of(ReadableColors.From(color));

    public static Color Rgb(int rgb) => Of(Model.Rgb.From(rgb));

    public static double Contrast(Color a, Color b) => ReadableColors.Contrast(Of(a), Of(b));

    public static Color On(Color background, Color color) => Of(ReadableColors.On(Of(background), Of(color)));

    public static Color ForNick(string nick, Color background) => Of(ReadableColors.ForNick(nick, Of(background)));

    private static Rgb Of(Color color) => new(color.R, color.G, color.B);

    private static Color Of(Rgb color) => Color.FromRgb(color.R, color.G, color.B);
}
