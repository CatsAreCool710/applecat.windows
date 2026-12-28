// AppleCat, an accessible IRC client for Windows
// Copyright (C) 2026 Jeremiah Ticket
//
// This program is free software: you can redistribute it and/or modify it under
// the terms of the GNU General Public License as published by the Free Software
// Foundation, either version 3 of the License, or (at your option) any later
// version.
//
// This program is distributed in the hope that it will be useful, but WITHOUT ANY
// WARRANTY; without even the implied warranty of MERCHANTABILITY or FITNESS FOR A
// PARTICULAR PURPOSE. See the GNU General Public License for more details.
//
// You should have received a copy of the GNU General Public License along with
// this program. If not, see <https://www.gnu.org/licenses/>.
//
// SPDX-License-Identifier: GPL-3.0-or-later

using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Globalization;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using AppleCat.Core;
using FormattedText = System.Windows.Media.FormattedText;

namespace AppleCat;

/// <summary>
/// Emoji in color, which WPF doesn't draw by itself. Windows' own font has each of them in layers,
/// one color each. WPF finds the letter of the font for an emoji with all that is joined to it, and
/// its layers are drawn as shapes, so they are sharp at any size.
/// </summary>
internal static class ColorEmoji
{
    /// <summary>One emoji for text of a size of 1: what to draw, how much room it takes, and where the line under the letters is.</summary>
    internal sealed record Picture(Drawing Drawing, Size Size, double Baseline, Color Lightest, Color Darkest);

    /// <summary>The size that the shapes are taken at, which is as fine as they get.</summary>
    private const double Drawn = 100;

    /// <summary>The contrast that some part of a picture has at least. Its shape does the rest.</summary>
    private const double Seen = 1.3;

    /// <summary>Far more than there are. Anyone can join emoji to new ones.</summary>
    private const int MostKept = 6000;

    private static readonly Typeface Face = new("Segoe UI Emoji");
    private static readonly Lazy<Layers?> Font = new(Layers.Read);
    private static readonly ConcurrentDictionary<string, Picture?> Known = new();

    /// <summary>Whether emoji have their colors. A contrast theme has its own for everything.</summary>
    public static bool IsOn(Preferences preferences) => preferences.ColorsEmoji && !Theme.IsContrast;

    /// <summary>
    /// The picture of an emoji, or null when the font has none in color, as for the flags of
    /// countries, or when nobody could see it on the background. Then it is shown as text.
    /// </summary>
    public static Picture? Of(string emoji, Color background)
    {
        if (!Known.TryGetValue(emoji, out var picture))
        {
            if (Known.Count >= MostKept)
            {
                Known.Clear();
            }

            Known[emoji] = picture = Draw(emoji);
        }

        return picture is not null && (Readable.Contrast(picture.Lightest, background) >= Seen || Readable.Contrast(picture.Darkest, background) >= Seen) ? picture : null;
    }

    /// <summary>Adds a text, with its emoji in color when they are wanted.</summary>
    /// <param name="to">Where to.</param>
    /// <param name="text">The text.</param>
    /// <param name="preferences">Whether they are wanted.</param>
    /// <param name="make">Makes the text of a piece, as it is to look.</param>
    /// <param name="background">The name of the color behind all of it, or null for none.</param>
    public static void Add(InlineCollection to, string text, Preferences preferences, Func<string, Run> make, string? background = null)
    {
        var at = 0;
        foreach (var part in IsOn(preferences) ? EmojiText.Find(text) : [])
        {
            if (Of(text.Substring(part.Start, part.Length), Theme.Background) is not { } picture)
            {
                continue;
            }

            if (part.Start > at)
            {
                to.Add(make(text[at..part.Start]));
            }

            var shown = new EmojiPicture(picture);
            if (background is not null)
            {
                shown.SetResourceReference(EmojiPicture.BackgroundProperty, background);
            }

            to.Add(new InlineUIContainer(shown) { BaselineAlignment = BaselineAlignment.Baseline });
            at = part.End;
        }

        if (at < text.Length)
        {
            to.Add(make(text[at..]));
        }
    }

    private static Picture? Draw(string emoji)
    {
        if (Font.Value is not { } font)
        {
            return null;
        }

        var text = new FormattedText(emoji, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Face, Drawn, Brushes.Black, 1);
        var letters = new DrawingGroup();
        using (var draw = letters.Open())
        {
            draw.DrawText(text, default);
        }

        var (picture, lightest, darkest) = (new DrawingGroup(), Colors.Black, Colors.White);
        foreach (var run in RunsIn(letters))
        {
            var x = run.BaselineOrigin.X;
            for (var i = 0; i < run.GlyphIndices.Count; i++)
            {
                var (letter, offset) = (run.GlyphIndices[i], run.GlyphOffsets is { Count: > 0 } offsets ? offsets[i] : default);
                var place = new TranslateTransform(x + offset.X, run.BaselineOrigin.Y - offset.Y);
                x += run.AdvanceWidths[i];
                var layers = run.GlyphTypeface.FontUri == font.File ? font.Of(letter) : [];
                if (layers.IsEmpty && !run.GlyphTypeface.GetGlyphOutline(letter, Drawn, Drawn).IsEmpty())
                {
                    // Something in it has no colors.
                    return null;
                }

                foreach (var (shape, color) in layers)
                {
                    var outline = run.GlyphTypeface.GetGlyphOutline(shape, Drawn, Drawn).CloneCurrentValue();
                    outline.Transform = place;
                    picture.Children.Add(new GeometryDrawing(new SolidColorBrush(color), null, outline));
                    lightest = Readable.Contrast(color, Colors.Black) > Readable.Contrast(lightest, Colors.Black) ? color : lightest;
                    darkest = Readable.Contrast(color, Colors.White) > Readable.Contrast(darkest, Colors.White) ? color : darkest;
                }
            }
        }

        if (picture.Children.Count == 0)
        {
            return null;
        }

        picture.Transform = new ScaleTransform(1 / Drawn, 1 / Drawn);
        picture.Freeze();
        return new(picture, new(text.WidthIncludingTrailingWhitespace / Drawn, text.Height / Drawn), text.Baseline / Drawn, lightest, darkest);
    }

    private static IEnumerable<GlyphRun> RunsIn(DrawingGroup group) => group.Children.SelectMany(d => d switch
    {
        DrawingGroup inner => RunsIn(inner),
        GlyphRunDrawing run => [run.GlyphRun],
        _ => [],
    });

    /// <summary>The tables of the font that say which shapes an emoji is made of (COLR), and their colors (CPAL).</summary>
    private sealed class Layers
    {
        private readonly Dictionary<ushort, (int First, int Count)> _letters = [];
        private byte[] _layers = [];
        private Color[] _colors = [];

        public required Uri File { get; init; }

        public ImmutableArray<(ushort Shape, Color Color)> Of(ushort letter)
        {
            if (!_letters.TryGetValue(letter, out var its))
            {
                return [];
            }

            var all = ImmutableArray.CreateBuilder<(ushort, Color)>(its.Count);
            for (var i = its.First; i < its.First + its.Count; i++)
            {
                // A number past the end stands for the color of the text.
                var color = Number(_layers, (i * 4) + 2);
                all.Add(((ushort)Number(_layers, i * 4), color < _colors.Length ? _colors[color] : Colors.Black));
            }

            return all.ToImmutable();
        }

        /// <summary>Null when Windows has no such font, or one without colors.</summary>
        public static Layers? Read()
        {
            try
            {
                if (!Face.TryGetGlyphTypeface(out var font))
                {
                    return null;
                }

                using var file = font.GetFontStream();
                var colr = Table(file, "COLR"u8);
                var cpal = Table(file, "CPAL"u8);
                if (colr.Length < 14 || cpal.Length < 14)
                {
                    return null;
                }

                var made = new Layers { File = font.FontUri };
                var (letters, first) = (Number(colr, 2), Long(colr, 4));
                for (var i = 0; i < letters; i++)
                {
                    var at = first + (i * 6);
                    made._letters[(ushort)Number(colr, at)] = (Number(colr, at + 2), Number(colr, at + 4));
                }

                made._layers = colr.AsSpan(Long(colr, 8), Number(colr, 12) * 4).ToArray();
                var start = Long(cpal, 8) + (Number(cpal, 12) * 4);
                made._colors = [.. Enumerable.Range(0, Number(cpal, 2)).Select(i => start + (i * 4)).Select(o => Color.FromArgb(cpal[o + 3], cpal[o + 2], cpal[o + 1], cpal[o]))];
                return made;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or IndexOutOfRangeException or NotSupportedException)
            {
                // Emoji without colors are better than no messages.
                return null;
            }
        }

        private static int Number(byte[] data, int at) => BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(at));

        private static int Long(byte[] data, int at) => BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(at));

        private static byte[] Table(Stream file, ReadOnlySpan<byte> name)
        {
            var head = new byte[12];
            file.Position = 0;
            file.ReadExactly(head);
            var list = new byte[Number(head, 4) * 16];
            file.ReadExactly(list);
            for (var at = 0; at < list.Length; at += 16)
            {
                if (list.AsSpan(at, 4).SequenceEqual(name))
                {
                    var table = new byte[Long(list, at + 12)];
                    file.Position = Long(list, at + 8);
                    file.ReadExactly(table);
                    return table;
                }
            }

            return [];
        }
    }
}

/// <summary>An emoji in color between words, as large as the text around it.</summary>
internal sealed class EmojiPicture : FrameworkElement
{
    public static readonly DependencyProperty FontSizeProperty = TextElement.FontSizeProperty.AddOwner(
        typeof(EmojiPicture),
        new FrameworkPropertyMetadata(SystemFonts.MessageFontSize, FrameworkPropertyMetadataOptions.Inherits | FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty BackgroundProperty = Panel.BackgroundProperty.AddOwner(
        typeof(EmojiPicture), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    private readonly ColorEmoji.Picture _picture;

    public EmojiPicture(ColorEmoji.Picture picture)
    {
        _picture = picture;

        // It isn't turned around in text that goes from right to left.
        FlowDirection = FlowDirection.LeftToRight;
    }

    private double Size => (double)GetValue(FontSizeProperty);

    protected override Size MeasureOverride(Size availableSize)
    {
        TextBlock.SetBaselineOffset(this, _picture.Baseline * Size);
        return new(_picture.Size.Width * Size, _picture.Size.Height * Size);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        // What is behind it can be clicked too.
        drawingContext.DrawRectangle(GetValue(BackgroundProperty) as Brush ?? Brushes.Transparent, null, new Rect(RenderSize));
        drawingContext.PushTransform(new ScaleTransform(Size, Size));
        drawingContext.DrawDrawing(_picture.Drawing);
        drawingContext.Pop();
    }
}

/// <summary>A text with its emoji in color. Screen readers get the text itself.</summary>
internal sealed class EmojiBlock : TextBlock
{
    public static readonly DependencyProperty ShownProperty = DependencyProperty.Register(
        nameof(Shown), typeof(string), typeof(EmojiBlock), new FrameworkPropertyMetadata("", (d, _) => ((EmojiBlock)d).Fill()));

    public string Shown
    {
        get => (string)GetValue(ShownProperty);
        set
        {
            SetValue(ShownProperty, value);
            if (_look != Look)
            {
                Fill();
            }
        }
    }

    /// <summary>What the emoji were drawn for. The same text looks different after that changed.</summary>
    private (bool, Color)? _look;

    private static (bool, Color) Look => (ColorEmoji.IsOn(Theme.Preferences), Theme.Background);

    /// <summary>A template that shows each item of a list as such a text.</summary>
    public static DataTemplate Template()
    {
        var block = new FrameworkElementFactory(typeof(EmojiBlock));
        block.SetBinding(ShownProperty, new System.Windows.Data.Binding());
        var template = new DataTemplate { VisualTree = block };
        template.Seal();
        return template;
    }

    private void Fill()
    {
        _look = Look;
        Inlines.Clear();
        ColorEmoji.Add(Inlines, Shown ?? "", Theme.Preferences, t => new Run(t));
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    private sealed class Peer(EmojiBlock owner) : TextBlockAutomationPeer(owner)
    {
        protected override string GetNameCore() => owner.Shown;
    }
}
