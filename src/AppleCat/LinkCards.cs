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

using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using AppleCat.Core;

namespace AppleCat;

/// <summary>
/// Where a link goes, while the mouse points at it, and what is there when the user wants that looked
/// up. For the keyboard, the menu of a message looks up its link.
/// </summary>
internal static class LinkCards
{
    private const int Width = 320;

    public static void AddTo(Hyperlink link, string target, ChatLine line, Func<Conversation?> where, Preferences preferences)
    {
        // Where it really goes, whatever the text says.
        link.ToolTip = target;
        if (!preferences.ShowsLinkCards)
        {
            return;
        }

        var card = new ToolTip { Content = target };
        card.SetResourceReference(Control.BackgroundProperty, Theme.Back);
        card.SetResourceReference(Control.ForegroundProperty, Theme.Text);
        card.SetResourceReference(Control.BorderBrushProperty, Theme.Line);
        link.ToolTip = card;
        var isAsked = false;
        card.Opened += async (_, _) =>
        {
            if (isAsked || where() is not { } here)
            {
                return;
            }

            isAsked = true;
            await FillAsync(card, target, () => here.Network.App.LinkPreviews.CardAsync(ChatApp.HomeOf(here, line), line, target));
        };
    }

    /// <summary>Puts what is at the address into the card. Whatever goes wrong with that, the card keeps the address.</summary>
    internal static async Task FillAsync(ToolTip card, string target, Func<Task<LinkPreview?>> look)
    {
        try
        {
            if (await look() is { } found)
            {
                card.Content = Draw(found, target);
            }
        }
        catch (Exception e)
        {
            // It was only pointed at, so nobody waits for an answer.
            ErrorLog.Write(e);
        }
    }

    internal static StackPanel Draw(LinkPreview found, string target)
    {
        var all = new StackPanel { Margin = new Thickness(4), MaxWidth = Width };
        if (Pictures.Read(found, Width) is { } picture)
        {
            all.Children.Add(new Image { Source = picture, MaxWidth = Width, MaxHeight = Width * 9 / 16d, StretchDirection = StretchDirection.DownOnly, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 6) });
        }

        void Add(string text, bool isTitle)
        {
            if (text.Length > 0)
            {
                all.Children.Add(new EmojiBlock { Shown = text, TextWrapping = TextWrapping.Wrap, FontWeight = isTitle ? FontWeights.Bold : FontWeights.Normal, Margin = new Thickness(0, 0, 0, 2) });
            }
        }

        Add(found.Title, isTitle: true);
        Add(found.Site, isTitle: false);
        Add(target, isTitle: false);
        return all;
    }
}
