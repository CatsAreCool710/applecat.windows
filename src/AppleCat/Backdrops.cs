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

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AppleCat.Core;

namespace AppleCat;

/// <summary>
/// The picture behind the messages. It is read and mixed with the background once, away from the
/// thread of the windows, and then it is an ordinary background of the list.
/// </summary>
internal static class Backdrops
{
    /// <summary>A photo from a camera. It is made small while it is read.</summary>
    private const long MostPixels = 120_000_000;
    private const long MostBytes = 60_000_000;

    /// <summary>What is kept of a picture to mix it again.</summary>
    internal sealed record Source(byte[] Pixels, int Width, int Height, Rgb Darkest, Rgb Lightest);

    private sealed record Look(string Path, DateTime Written, WindowColors Colors, double Enough, int Percent);

    private sealed class Wanted
    {
        public Look? Pending { get; set; }
        public Look? Shown { get; set; }
    }

    private static readonly ConditionalWeakTable<MessageList, Wanted> _wanted = [];
    private static readonly Dictionary<(string Path, DateTime Written), Task<Source?>> _sources = [];
    private static readonly List<(Look Look, ImageBrush? Brush)> _made = [];

    /// <summary>Gives a list the background that it should have now.</summary>
    public static void Show(MessageList list)
    {
        var preferences = list.Preferences;
        var path = Theme.IsContrast ? "" : list.Conversation?.BackgroundPicture ?? preferences.BackgroundPicture;
        var wanted = _wanted.GetValue(list, _ => new());
        if (path.Length == 0)
        {
            if (wanted.Shown is not null || wanted.Pending is not null)
            {
                wanted.Shown = wanted.Pending = null;
                Put(list, null);
            }

            return;
        }

        var look = new Look(path, default, Theme.ColorsOf(preferences), Theme.FitOf(preferences).Contrast, preferences.BackgroundStrength);
        if (wanted.Pending == look)
        {
            return;
        }

        if (wanted.Shown is { } shown && shown.Path != path)
        {
            wanted.Shown = null;
            Put(list, null);
        }

        wanted.Pending = look;
        _ = MakeAsync(list, look, wanted);
    }

    /// <summary>Settings can wait for the same picture as its preview.</summary>
    private static Task<Source?> ReadAsync(string path, DateTime written)
    {
        if (!_sources.TryGetValue((path, written), out var reading))
        {
            // Those of a few conversations. They are large.
            if (_sources.Count >= 4)
            {
                _sources.Clear();
            }

            _sources[(path, written)] = reading = Task.Run(() => Reader(path));
        }

        return reading;
    }

    internal static async Task<string?> WhyNotAsync(string typed)
    {
        var path = Backdrop.PathOf(typed);
        var (problem, written) = await Task.Run(() => (Backdrop.WhyNot(typed), WrittenAt(path)));
        return problem ?? (await ReadAsync(path, written) is null ? "Windows can't read that file as a picture" : null);
    }

    private static async Task MakeAsync(MessageList list, Look request, Wanted wanted)
    {
        // Even asking when a file changed can take time on a network drive.
        var look = request with { Written = await Task.Run(() => WrittenAt(request.Path)) };
        if (!ReferenceEquals(wanted.Pending, request))
        {
            return;
        }

        if (wanted.Shown == look)
        {
            wanted.Pending = null;
            return;
        }

        var (known, brush) = _made.Find(m => m.Look == look);
        if (known is null)
        {
            var source = await ReadAsync(look.Path, look.Written);
            var picture = source is null ? null : await Task.Run(() => Mix(source, look.Colors, look.Enough, look.Percent));
            if (!ReferenceEquals(wanted.Pending, request))
            {
                return;
            }

            brush = picture is null ? null : new ImageBrush(picture) { Stretch = Stretch.UniformToFill };
            brush?.Freeze();
            if (_made.TrueForAll(m => m.Look != look))
            {
                if (_made.Count >= 4)
                {
                    _made.RemoveAt(0);
                }

                _made.Add((look, brush));
                if (source is null)
                {
                    list.Conversation?.Network.App.Announcer.Answer($"The background picture can't be shown: {Path.GetFileName(look.Path)}");
                }
            }
        }

        if (ReferenceEquals(wanted.Pending, request))
        {
            wanted.Pending = null;
            wanted.Shown = look;
            Put(list, brush);
        }
    }

    private static void Put(MessageList list, ImageBrush? brush)
    {
        if (brush is null)
        {
            list.SetResourceReference(Control.BackgroundProperty, Theme.Back);
        }
        else
        {
            list.Background = brush;
        }
    }

    /// <summary>The same file can have another picture later.</summary>
    private static DateTime WrittenAt(string path)
    {
        try
        {
            return LastWrite(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return default;
        }
    }

    internal static Func<string, DateTime> LastWrite { get; set; } = File.GetLastWriteTimeUtc;
    internal static Func<string, Source?> Reader { get; set; } = Read;

    /// <summary>The picture, small enough for a screen, or null when there is none.</summary>
    private static Source? Read(string path)
    {
        try
        {
            if (new FileInfo(path) is not { Exists: true, Length: > 0 and <= MostBytes } || Pictures.DecodeOwn(File.ReadAllBytes(path), 960, MostPixels) is not BitmapSource picture
                || (long)picture.PixelWidth * picture.PixelHeight > 16_000_000)
            {
                return null;
            }

            var plain = new FormatConvertedBitmap(picture, PixelFormats.Bgra32, null, 0);
            var pixels = new byte[plain.PixelWidth * plain.PixelHeight * 4];
            plain.CopyPixels(pixels, plain.PixelWidth * 4, 0);
            var (darkest, lightest) = Backdrop.RangeOf(pixels);
            return new(pixels, plain.PixelWidth, plain.PixelHeight, darkest, lightest);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or OutOfMemoryException or COMException)
        {
            return null;
        }
    }

    /// <summary>The picture as strong as wanted, or as text allows. Null when nothing of it may be seen.</summary>
    internal static BitmapSource? Mix(Source source, WindowColors colors, double enough, int wanted)
    {
        var percent = Backdrop.PercentOf(wanted, colors, enough, source.Darkest, source.Lightest);
        if (percent == 0)
        {
            return null;
        }

        var pixels = (byte[])source.Pixels.Clone();
        Backdrop.Mix(pixels, colors.Back, percent);
        var picture = BitmapSource.Create(source.Width, source.Height, 96, 96, PixelFormats.Bgr32, null, pixels, source.Width * 4);
        picture.Freeze();
        return picture;
    }
}
