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
using System.ComponentModel;
using System.Windows.Controls;
using AppleCat.Core;

namespace AppleCat;

/// <summary>The part that marks what is searched for.</summary>
internal sealed partial class MessageList
{
    /// <summary>What scrolls the messages, once the list is laid out.</summary>
    internal ScrollViewer? Scroller => _scroller;

    /// <summary>Where the words that were found are in what is shown of a message, without its formatting.</summary>
    internal ImmutableArray<TextPart> FoundIn(ChatLine line, string shown) =>
        Preferences.MarksFound && _conversation?.Found is { } found ? found.In(line, shown) : [];

    /// <summary>The marks come and go with the search of the conversation that is about to be shown.</summary>
    private void WatchFound(Conversation? next)
    {
        if (_conversation is { } old)
        {
            old.PropertyChanged -= OnFoundChanged;
        }

        if (next is not null)
        {
            next.PropertyChanged += OnFoundChanged;
        }
    }

    private void OnFoundChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(Conversation.Found) && Preferences.MarksFound)
        {
            Redraw();
        }
    }
}
