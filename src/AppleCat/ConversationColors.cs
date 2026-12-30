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
using System.Windows.Media;
using AppleCat.Core;

namespace AppleCat;

/// <summary>
/// The colors of conversations in their list and the tabs, and those that the user gave to nicks. They only
/// repeat what is told in words, and a contrast theme has none of them.
/// </summary>
internal static class ConversationColors
{
    /// <summary>A bar at the side of a conversation, in the color of its network. Screen readers get nothing of it.</summary>
    public static Border MakeMark() => new() { Width = 5, Margin = new Thickness(0, 0, 5, 0), CornerRadius = new CornerRadius(2), Visibility = Visibility.Collapsed };

    public static void ShowMark(Border mark, Conversation conversation)
    {
        var color = Theme.IsContrast || conversation.Kind == ConversationKind.Window ? null : conversation.Network.MarkOn(Theme.Colors);
        mark.Background = color is { } its ? Brush(its) : null;
        mark.Visibility = color is null ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>Gives a text the color of what is new in the conversation. False when nothing is, or when that has no color.</summary>
    public static bool Tint(TextBlock text, Conversation conversation) => Tint(text, conversation, conversation.Activity);

    /// <summary>The same for something else that is new, such as in all buffers of a network.</summary>
    public static bool Tint(TextBlock text, Conversation conversation, ActivityKind activity)
    {
        if (Theme.IsContrast || activity == ActivityKind.None || !conversation.Network.App.Preferences.ColorsActivity)
        {
            return false;
        }

        text.SetResourceReference(TextBlock.ForegroundProperty, Theme.Activity(activity));
        return true;
    }

    /// <summary>The color for a nick in messages, or null for that of all nicks.</summary>
    public static Brush? OfNick(ChatNetwork? network, string nick, bool isOwn, Preferences preferences)
    {
        if (Theme.IsContrast)
        {
            return null;
        }

        var (back, contrast) = Theme.FitOf(preferences);
        return NickColors.Of(network, nick, isOwn, preferences, new Rgb(back.R, back.G, back.B), contrast) is { } its ? Brush(Theme.ForText(preferences, its)) : null;
    }

    /// <summary>Gives a nick the color that the user chose for it, where nicks have no color otherwise. False without one.</summary>
    public static bool TintOwn(DependencyObject text, ChatNetwork? network, string nick, Preferences preferences)
    {
        if (network?.ColorOf(nick) is null || OfNick(network, nick, isOwn: false, preferences) is not { } brush)
        {
            return false;
        }

        text.SetValue(TextElement.ForegroundProperty, brush);
        return true;
    }

    public static SolidColorBrush Brush(Rgb color)
    {
        var brush = new SolidColorBrush(Readable.From(color));
        brush.Freeze();
        return brush;
    }
}
