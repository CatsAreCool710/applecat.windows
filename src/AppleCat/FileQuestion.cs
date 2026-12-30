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

/// <summary>What is asked before a file goes to a server or site.</summary>
internal static class FileQuestion
{
    /// <summary>Whether what is said there is encrypted, or was until one of the two ended that.</summary>
    internal static bool IsPrivate(Conversation where) =>
        where.IsEncrypted || (where.Kind == ConversationKind.Chat && where.Network.Otr.StateOf(where.Name) != OtrState.Off);

    internal static string TextFor(Conversation where, string what) =>
        $"Send {what} to {where.Network.App.Uploads.Place(where.Network)}? Anyone who has the link can see it."
        + (IsPrivate(where) ? " The file itself isn't encrypted, and the site can see it." : "");

    /// <summary>Asks. In an encrypted chat, No is what Enter does.</summary>
    public static bool Ask(Window owner, Conversation where, string what) =>
        MessageBox.Show(owner, TextFor(where, what), "AppleCat", MessageBoxButton.YesNo, MessageBoxImage.Question, IsPrivate(where) ? MessageBoxResult.No : MessageBoxResult.Yes) == MessageBoxResult.Yes;

    /// <summary>What to call these files in the question.</summary>
    public static string NameOf(IReadOnlyList<string> files) => files.Count == 1 ? System.IO.Path.GetFileName(files[0]) : $"{files.Count} files";
}
