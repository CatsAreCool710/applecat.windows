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

using System.Net;
using System.Windows;
using System.Windows.Controls;
using AppleCat.Core;
using AppleCat.Core.Extensions;

namespace AppleCat;

/// <summary>What changed in a script or plugin: before an update what it brings, and otherwise all of it.</summary>
internal sealed class NewsWindow : Dialog
{
    /// <param name="about">Which version is here, and which can be had.</param>
    /// <param name="canUpdate">Offers the update. The dialog's result is true when the user wants it.</param>
    /// <param name="openLink">Opens a link in it.</param>
    public NewsWindow(Window? owner, string name, string about, IReadOnlyList<ExtensionChange> changes, bool canUpdate, Action<string> openLink)
        : base(owner, $"What's new in {name}", canResize: true)
    {
        Size(720, 520);
        List<Button> buttons = [MakeButton("Close", Close, isCancel: true)];
        if (canUpdate)
        {
            buttons.Insert(0, MakeButton("_Update", () => DialogResult = true, isDefault: true));
        }

        var body = $"<p>{WebUtility.HtmlEncode(about)}</p>\n" + (changes.Count > 0 ? ExtensionChange.PageOf([(name, changes)]) : "<p>Its author hasn't written what is new.</p>");
        Fill(PageView.For(this, Title, body, openLink, [.. buttons]), [.. buttons]);
    }
}
