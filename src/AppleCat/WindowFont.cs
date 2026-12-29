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

using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using AppleCat.Core;

namespace AppleCat;

/// <summary>The font of everything but the messages.</summary>
internal static partial class WindowFont
{
    private static readonly object[] _names = [SystemFonts.MessageFontFamilyKey, SystemFonts.MenuFontFamilyKey, SystemFonts.StatusFontFamilyKey];
    private static readonly HashSet<string> _known = [];
    private static FontFamily? _font;

    /// <summary>How much wider than the usual font it is, for windows that have a size of their own. Never less than 1.</summary>
    public static double Wider { get; private set; } = 1;

    /// <summary>Its name for a page of the web, with the comma that goes after it, or nothing for the usual.</summary>
    public static string ForPages => Theme.Preferences.WindowFont is { Length: > 0 } name ? $"'{string.Concat(name.Where(c => char.IsLetterOrDigit(c) || c is ' ' or '-'))}'," : "";

    /// <summary>Takes the font of the settings for what is made or drawn from now on.</summary>
    public static void Use(ResourceDictionary resources, Preferences preferences)
    {
        _font = preferences.WindowFont.Length > 0 ? Theme.Family(preferences.WindowFont) : null;
        LoadForPages(preferences.WindowFont);
        Wider = _font is null ? 1 : Math.Clamp(WidthOf(_font) / WidthOf(SystemFonts.MessageFontFamily), 1, 1.6);

        // The status bar and tooltips don't take the font of what they are in.
        foreach (var name in _names)
        {
            if (_font is null)
            {
                resources.Remove(name);
            }
            else
            {
                resources[name] = _font;
            }
        }
    }

    /// <summary>
    /// Pages of the web only see what Windows knows. A font that comes with AppleCat is made known to
    /// this program alone, and is gone again when it ends.
    /// </summary>
    private static void LoadForPages(string name)
    {
        const uint OnlyHere = 0x10;
        if (OwnFonts.FilesOf(name) is { } files && _known.Add(files.Folder))
        {
            foreach (var file in files.All)
            {
                _ = AddFontResource(Path.Combine(AppContext.BaseDirectory, "Fonts", files.Folder, file), OnlyHere, 0);
            }
        }
    }

    [LibraryImport("gdi32.dll", EntryPoint = "AddFontResourceExW", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int AddFontResource(string file, uint flags, nint reserved);

    /// <summary>Gives the font to the content of a window or a menu, and with that to everything in it.</summary>
    public static void Dress(FrameworkElement content)
    {
        if (_font is null)
        {
            content.ClearValue(TextElement.FontFamilyProperty);
        }
        else
        {
            TextElement.SetFontFamily(content, _font);
        }
    }

    private static double WidthOf(FontFamily font) => new System.Windows.Media.FormattedText(
        "The quick brown fox jumps over the lazy dog, 0123456789", CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
        new Typeface(font, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), 14, Brushes.Black, 1).Width;
}
