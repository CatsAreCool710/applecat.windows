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

using System.Windows.Media;
using AppleCat.Core;

namespace AppleCat;

/// <summary>The colours that the shared code works out, as WPF has them.</summary>
internal static class Readable
{
    public const double Enough = ReadableColors.Enough;

    public static Color From(Irc.Text.TextColor color) => Of(ReadableColors.From(color));

    public static Color From(Rgb color) => Of(color);

    public static Color Rgb(int rgb) => Of(Core.Rgb.From(rgb));

    public static double Contrast(Color a, Color b) => ReadableColors.Contrast(Of(a), Of(b));

    public static Color On(Color background, Color color, double? contrast = null) => Of(ReadableColors.On(Of(background), Of(color), contrast ?? Theme.Contrast));

    public static Color ForNick(string nick, Color background, double? contrast = null) => Of(ReadableColors.ForNick(nick, Of(background), contrast ?? Theme.Contrast));

    private static Rgb Of(Color color) => new(color.R, color.G, color.B);

    private static Color Of(Rgb color) => Color.FromRgb(color.R, color.G, color.B);
}
