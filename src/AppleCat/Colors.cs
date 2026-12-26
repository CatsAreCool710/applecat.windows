using System.Windows.Media;

namespace AppleCat;

/// <summary>Works out colours that can be read on the background they are on.</summary>
internal static class Readable
{
    /// <summary>What WCAG asks of ordinary text.</summary>
    public const double Enough = 4.5;

    // The numbered colours, from 0 to 98.
    private static readonly int[] Numbered =
    [
        0xFFFFFF, 0x000000, 0x00007F, 0x009300, 0xFF0000, 0x7F0000, 0x9C009C, 0xFC7F00,
        0xFFFF00, 0x00FC00, 0x009393, 0x00FFFF, 0x0000FC, 0xFF00FF, 0x7F7F7F, 0xD2D2D2,
        0x470000, 0x472100, 0x474700, 0x324700, 0x004700, 0x00472C, 0x004747, 0x002747, 0x000047, 0x2E0047, 0x470047, 0x47002A,
        0x740000, 0x743A00, 0x747400, 0x517400, 0x007400, 0x007449, 0x007474, 0x004074, 0x000074, 0x4B0074, 0x740074, 0x740045,
        0xB50000, 0xB56300, 0xB5B500, 0x7DB500, 0x00B500, 0x00B571, 0x00B5B5, 0x0063B5, 0x0000B5, 0x7500B5, 0xB500B5, 0xB5006B,
        0xFF0000, 0xFF8C00, 0xFFFF00, 0xB2FF00, 0x00FF00, 0x00FFA0, 0x00FFFF, 0x008CFF, 0x0000FF, 0xA500FF, 0xFF00FF, 0xFF0098,
        0xFF5959, 0xFFB459, 0xFFFF71, 0xCFFF60, 0x6FFF6F, 0x65FFC9, 0x6DFFFF, 0x59B4FF, 0x5959FF, 0xC459FF, 0xFF66FF, 0xFF59BC,
        0xFF9C9C, 0xFFD39C, 0xFFFF9C, 0xE2FF9C, 0x9CFF9C, 0x9CFFDB, 0x9CFFFF, 0x9CD3FF, 0x9C9CFF, 0xDC9CFF, 0xFF9CFF, 0xFF94D3,
        0x000000, 0x131313, 0x282828, 0x363636, 0x4D4D4D, 0x656565, 0x818181, 0x9F9F9F, 0xBCBCBC, 0xE2E2E2, 0xFFFFFF,
    ];

    public static Color From(Irc.Text.TextColor color) =>
        Rgb(color.IsExact ? color.Value : Numbered[Math.Clamp(color.Value, 0, Numbered.Length - 1)]);

    public static Color Rgb(int rgb) => Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);

    public static double Contrast(Color a, Color b)
    {
        var (light, dark) = (Luminance(a), Luminance(b));
        return (Math.Max(light, dark) + 0.05) / (Math.Min(light, dark) + 0.05);
    }

    /// <summary>The same colour, made darker or lighter until it can be read.</summary>
    public static Color On(Color background, Color color)
    {
        var towards = Luminance(background) > 0.18 ? System.Windows.Media.Colors.Black : System.Windows.Media.Colors.White;
        for (var part = 0.0; part < 1; part += 0.05)
        {
            var mixed = Mix(color, towards, part);
            if (Contrast(mixed, background) >= Enough)
            {
                return mixed;
            }
        }

        return towards;
    }

    /// <summary>A colour for a nick, always the same one.</summary>
    public static Color ForNick(string nick, Color background)
    {
        // Not string.GetHashCode, which differs each time the program runs.
        var hash = 2166136261u;
        foreach (var c in nick.ToUpperInvariant())
        {
            hash = (hash ^ c) * 16777619;
        }

        return On(background, FromHue(hash % 24 * 15));
    }

    private static Color FromHue(double hue)
    {
        byte Part(double n)
        {
            var k = (n + (hue / 30)) % 12;
            return (byte)Math.Round(255 * (0.5 - (0.375 * Math.Max(-1, Math.Min(Math.Min(k - 3, 9 - k), 1)))));
        }

        return Color.FromRgb(Part(0), Part(8), Part(4));
    }

    private static Color Mix(Color from, Color to, double part)
    {
        byte Part(byte a, byte b) => (byte)Math.Round(a + ((b - a) * part));
        return Color.FromRgb(Part(from.R, to.R), Part(from.G, to.G), Part(from.B, to.B));
    }

    private static double Luminance(Color color)
    {
        static double Part(byte value)
        {
            var part = value / 255.0;
            return part <= 0.04045 ? part / 12.92 : Math.Pow((part + 0.055) / 1.055, 2.4);
        }

        return (0.2126 * Part(color.R)) + (0.7152 * Part(color.G)) + (0.0722 * Part(color.B));
    }
}
