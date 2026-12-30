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

using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AppleCat.Core;

namespace AppleCat;

/// <summary>Reads the pictures of links, small, since they come from anywhere.</summary>
internal static class Pictures
{
    /// <summary>What a harmless file could otherwise unfold to.</summary>
    private const long MostPixels = 40_000_000;

    private static readonly ConditionalWeakTable<LinkPreview, StrongBox<(int Width, ImageSource? Picture)>> Known = [];

    /// <summary>The picture, or null when there is none or Windows can't read it.</summary>
    public static ImageSource? Read(LinkPreview preview, int width)
    {
        if (preview.Image.IsEmpty)
        {
            return null;
        }

        var known = Known.GetValue(preview, p => new((width, Decode(p.Image, width))));
        if (known.Value.Width != width)
        {
            known.Value = (width, Decode(preview.Image, width));
        }

        return known.Value.Picture;
    }

    /// <summary>What the name of a file with this picture ends in.</summary>
    internal static string EndingOf(ReadOnlyMemory<byte> file)
    {
        if (!LinkPreviews.IsUsualPicture(file.Span))
        {
            return ".png";
        }

        using var stream = new MemoryStream(file.ToArray());
        return BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).CodecInfo?.FileExtensions.Split(',')[0].ToLowerInvariant() ?? ".png";
    }

    /// <summary>A picture from someone else: null unless it is one of the usual kinds, whatever else Windows can read.</summary>
    internal static ImageSource? Decode(ReadOnlyMemory<byte> file, int width) =>
        LinkPreviews.IsUsualPicture(file.Span) ? DecodeOwn(file, width, MostPixels) : null;

    /// <summary>A picture that the user chose, of any kind that Windows can read.</summary>
    internal static ImageSource? DecodeOwn(ReadOnlyMemory<byte> file, int width, long mostPixels)
    {
        try
        {
            using var stream = new MemoryStream(MovingPicture.FirstOnly(file).ToArray());
            var first = BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None).Frames[0];
            if ((long)first.PixelWidth * first.PixelHeight is var all && (all == 0 || all > mostPixels))
            {
                return null;
            }

            // Twice as many as are shown, for screens with a high resolution.
            var pixels = Math.Min(first.PixelWidth, width * 2);
            stream.Position = 0;
            var picture = new BitmapImage();
            picture.BeginInit();
            picture.CacheOption = BitmapCacheOption.OnLoad;
            picture.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            picture.DecodePixelWidth = pixels;
            picture.StreamSource = stream;
            picture.EndInit();
            picture.Freeze();
            return picture;
        }
        catch (Exception e) when (IsUnreadable(e))
        {
            return null;
        }
    }

    /// <summary>What Windows throws at files that aren't what they say.</summary>
    internal static bool IsUnreadable(Exception e) =>
        e is NotSupportedException or FileFormatException or IOException or ArgumentException or InvalidOperationException or OverflowException or COMException;
}
