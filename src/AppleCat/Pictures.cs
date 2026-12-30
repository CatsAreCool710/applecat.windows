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
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AppleCat.Core;

namespace AppleCat;

/// <summary>Reads the pictures of links, small, since they come from anywhere.</summary>
internal static class Pictures
{
    /// <summary>What a harmless file could otherwise unfold to.</summary>
    private const long MostPixels = 40_000_000;

    private sealed record Reading(int Width, Size Size, Task<ImageSource?> Picture);

    private static readonly ConditionalWeakTable<LinkPreview, Reading> Known = [];

    /// <summary>The first link can have no picture while those after it do.</summary>
    public static IEnumerable<LinkPreview> Below(ChatLine line) =>
        line.IsDeleted ? [] : (line.Preview is { } first ? line.MorePictures.Insert(0, first) : line.MorePictures).Where(p => !p.Image.IsEmpty);

    /// <summary>Keep the picture's place while its pixels are being read off the window thread.</summary>
    public static Image? Read(LinkPreview preview, int width, bool moves = false)
    {
        // Windows sees nothing of any other kind, not even to ask for its size.
        if (preview.Image.IsEmpty || !LinkPreviews.IsUsualPicture(preview.Image.Span))
        {
            return null;
        }

        if (!Known.TryGetValue(preview, out var reading) || reading.Width != width)
        {
            var size = SizeOf(preview.Image, width);
            if (size.IsEmpty)
            {
                return null;
            }

            reading = new(width, size, DecodeAsync(preview.Image, width));
            Known.AddOrUpdate(preview, reading);
        }

        var image = new Image
        {
            Width = reading.Size.Width,
            Height = reading.Size.Height,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        _ = FillAsync(image, preview, reading.Picture, moves);
        return image;
    }

    private static async Task FillAsync(Image image, LinkPreview preview, Task<ImageSource?> reading, bool moves)
    {
        if (await reading is { } picture)
        {
            image.Source = picture;
            if (moves)
            {
                MovingPictures.Let(image, preview.Image, picture, s => image.Source = s);
            }
        }
        else
        {
            image.Visibility = Visibility.Collapsed;
        }
    }

    /// <summary>Only the header of the first picture, without asking Windows for all its frames.</summary>
    private static Size SizeOf(ReadOnlyMemory<byte> file, int width)
    {
        try
        {
            var first = MovingPicture.FirstOnly(file);
            if (first.IsEmpty)
            {
                return Size.Empty;
            }

            if (!MemoryMarshal.TryGetArray(first, out var bytes) || bytes.Array is null)
            {
                return new(width, width * 9 / 16d);
            }

            using var stream = new MemoryStream(bytes.Array, bytes.Offset, bytes.Count, writable: false);
            var header = BitmapFrame.Create(stream, BitmapCreateOptions.DelayCreation | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None);
            var (w, h) = (header.PixelWidth, header.PixelHeight);
            if ((long)w * h is <= 0 or > MostPixels)
            {
                return Size.Empty;
            }

            var by = Math.Min(1, Math.Min((double)width / w, width * 9 / (16d * h)));
            return new(w * by, h * by);
        }
        catch (Exception e) when (IsUnreadable(e))
        {
            return Size.Empty;
        }
    }

    // A long list shouldn't try to open all its pictures in memory at once.
    private static readonly SemaphoreSlim _room = new(2);

    public static async Task<ImageSource?> DecodeAsync(ReadOnlyMemory<byte> file, int width)
    {
        var reading = Task.Run(async () =>
        {
            await _room.WaitAsync().ConfigureAwait(false);
            try
            {
                return Decode(file, width);
            }
            finally
            {
                _room.Release();
            }
        });

        // Let layout finish even when a small picture is already there.
        await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
        return await reading;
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
