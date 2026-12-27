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
using AppleCat.Core;

namespace AppleCat;

/// <summary>Asks how to send a text of many lines, such as one that was pasted.</summary>
internal static class LongMessage
{
    internal enum Way
    {
        AsFile,
        InOneLine,
        AsItIs,
    }

    /// <summary>What can be done with it. The first is what fills a channel the least, for whoever presses Enter once too often.</summary>
    internal static IReadOnlyList<(Way Way, string Text)> Ways(ChatNetwork network, int lines)
    {
        List<(Way, string)> ways = [];
        if (network.CanUpload)
        {
            ways.Add((Way.AsFile, "Upload it as a text file, and send the link"));
        }

        ways.Add((Way.InOneLine, "Join it into one line"));
        ways.Add((Way.AsItIs, network.Can("draft/multiline") ? $"Send it as one message with {lines} lines" : $"Send it as {lines} messages"));
        return ways;
    }

    /// <summary>What the user chose, or null to go back to the text.</summary>
    internal static Way? For(Window owner, Conversation where, int lines)
    {
        var ways = Ways(where.Network, lines);
        return PickWindow.For(owner, $"Send {lines} lines to {where.Title}", "_How", [.. ways.Select(w => w.Text)]) is { } picked ? ways[picked].Way : null;
    }
}
