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
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Shapes;

namespace AppleCat;

/// <summary>Round pictures of people and networks. Screen readers don't come across them, as the names beside them say who it is.</summary>
internal static class Avatar
{
    /// <summary>How wide they are read. Enough for the largest zoom.</summary>
    private const int Width = 64;

    private static readonly ConditionalWeakTable<byte[], StrongBox<ImageSource?>> Known = [];

    /// <summary>The picture, or null when there is none or it can't be read.</summary>
    public static Ellipse? Of(ReadOnlyMemory<byte> picture, double size)
    {
        if (Read(picture) is not { } source)
        {
            return null;
        }

        var brush = new ImageBrush(source) { Stretch = Stretch.UniformToFill };
        var round = new Ellipse { Width = size, Height = size, Fill = brush, VerticalAlignment = VerticalAlignment.Center };
        if (MovingPictures.Let(round, picture, source, s => brush.ImageSource = s) is null)
        {
            brush.Freeze();
        }

        return round;
    }

    /// <summary>The same, for between words.</summary>
    public static InlineUIContainer? Inline(ReadOnlyMemory<byte> picture, double size)
    {
        if (Of(picture, size) is not { } round)
        {
            return null;
        }

        round.Margin = new Thickness(0, 0, size / 4, 0);
        return new InlineUIContainer(round) { BaselineAlignment = BaselineAlignment.Center };
    }

    private static ImageSource? Read(ReadOnlyMemory<byte> picture) =>
        picture.IsEmpty ? null
        : MemoryMarshal.TryGetArray(picture, out var held) && held.Array is { } array ? Known.GetValue(array, _ => new(Pictures.Decode(picture, Width))).Value
        : Pictures.Decode(picture, Width);
}
