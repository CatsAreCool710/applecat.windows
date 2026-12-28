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

using System.Collections.Immutable;
using System.Windows;
using System.Windows.Documents;
using AppleCat.Core;

namespace AppleCat;

/// <summary>The text of a message in the list: emoji in color, and the words that were found on a background of their own.</summary>
internal static class MessageText
{
    /// <summary>How much larger emoji are in a message that has nothing else.</summary>
    private const double Large = 2;

    /// <summary>Adds a piece that looks the same all through, but for what is marked in it.</summary>
    /// <param name="to">Where to.</param>
    /// <param name="text">The piece.</param>
    /// <param name="start">Where it starts in the whole text, which is what <paramref name="found"/> counts from.</param>
    /// <param name="found">What to mark, in order.</param>
    /// <param name="preferences">How the user wants it.</param>
    /// <param name="make">Makes a part of the piece as it is to look otherwise.</param>
    public static void Add(InlineCollection to, string text, int start, ImmutableArray<TextPart> found, Preferences preferences, Func<string, Run> make)
    {
        var at = 0;
        foreach (var part in found)
        {
            var (from, end) = (Math.Clamp(part.Start - start, at, text.Length), Math.Clamp(part.End - start, at, text.Length));
            if (end > from)
            {
                ColorEmoji.Add(to, text[at..from], preferences, make);
                ColorEmoji.Add(to, text[from..end], preferences, t => Mark(make(t)), Theme.Found);
                at = end;
            }
        }

        ColorEmoji.Add(to, text[at..], preferences, make);
    }

    /// <summary>Where to add the text of a message to: the same place, or one with larger letters for a few emoji alone.</summary>
    public static InlineCollection PlaceOf(InlineCollection to, ChatLine line, Preferences preferences, double size)
    {
        if (!preferences.EnlargesEmoji || !line.HasOnlyEmoji)
        {
            return to;
        }

        var larger = new Span { FontSize = size * Large };
        to.Add(larger);
        return larger.Inlines;
    }

    /// <summary>Underlined as well: the background of a selected line can be close to that of what was found.</summary>
    private static Run Mark(Run run)
    {
        run.SetResourceReference(TextElement.BackgroundProperty, Theme.Found);
        run.SetResourceReference(TextElement.ForegroundProperty, Theme.FoundText);
        run.TextDecorations = TextDecorations.Underline;
        return run;
    }
}
