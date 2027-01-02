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

using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using AppleCat.Core;

namespace AppleCat;

/// <summary>What the buttons on the message under the mouse do.</summary>
internal sealed partial class ChatWindow
{
    /// <summary>Puts the buttons over the messages.</summary>
    private void AddMessageButtons(Panel around)
    {
        var pane = _pane;
        pane.OnMessage = new MessageButtonBar(pane.Messages);
        pane.OnMessage.Follow(around, line => pane.Shown is { } shown ? MessageButtons.For(shown, line) : []);
        pane.OnMessage.Pressed += (button, line) => In(pane, () => OnMessageButton(button, line));
    }

    private void OnMessageButton(MessageButton button, ChatLine line)
    {
        if (_shown is not { } shown)
        {
            return;
        }

        switch (button)
        {
            case MessageButton.Reply:
                Reply(shown, line);
                break;
            case MessageButton.React:
                var reactions = new ContextMenu();
                AddReactions(reactions.Items, shown, line);
                OpenAtMouse(reactions);
                break;
            case MessageButton.Copy:
                Copy(line);
                break;
            default:
                // As with the right mouse button, the menu is about the message that has focus.
                _messages.FocusRow(line);
                if (_messages.ContextMenu is { } menu)
                {
                    menu.Items.Clear();
                    FillMessageMenu(menu.Items, line);
                    OpenAtMouse(menu);
                }

                break;
        }
    }

    private void OpenAtMouse(ContextMenu menu)
    {
        if (menu.Items.Count > 0)
        {
            Theme.Size(menu);
            menu.PlacementTarget = _messages;
            menu.Placement = PlacementMode.MousePoint;
            Dispatcher.BeginInvoke(DispatcherPriority.Input, () => menu.IsOpen = true);
        }
    }

    /// <summary>The usual reactions, and a way to all others.</summary>
    private void AddReactions(ItemCollection items, Conversation shown, ChatLine line)
    {
        foreach (var reaction in UsualReactions)
        {
            var toned = SkinTones.Apply(reaction, _app.Preferences.SkinTone);
            items.Add(Item(toned, () => _ = shown.Network.ReactAsync(shown, line, toned)));
        }

        items.Add(Item("_Other…", () => AskReaction(line)));
    }
}
