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

using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Input;
using AppleCat.Core;
using AppleCat.Core.Tests;
using AppleCat.Irc.Text;
using Xunit;

namespace AppleCat.Tests;

public partial class DescribedTests
{
    private static string LabelOf(MenuItem item) => (item.Header as string ?? "").Replace("_", "", StringComparison.Ordinal);

    private static MenuItem EntryOf(ItemCollection menu, string name) => Assert.Single(menu.OfType<MenuItem>(), item => LabelOf(item) == name);

    [Theory]
    [InlineData(JoinedClosing.Ask, "Close")]
    [InlineData(JoinedClosing.KeepOpen, "Close")]
    [InlineData(JoinedClosing.Leave, "Leave and close")]
    public Task Closing_in_both_menus_says_what_it_does_and_you_can_reopen(JoinedClosing choice, string close) => windows.Run(async () =>
    {
        var t = WindowThread.Make();
        var room = t.App.Current = t.Network.Open("#cats", ConversationKind.Channel);
        room.IsIn = true;
        await t.Network.CloseAsync(t.Network.Open("bea", ConversationKind.Chat));
        t.App.Preferences.JoinedClosing = choice;
        var window = WindowOf(t.App);
        var onTop = window.BufferMenuFor(room);
        var byName = window.MenusFor(room, new ChatLine(t.App.Wording) { Kind = LineKind.Message, Text = "one", Time = t.App.Clock.GetUtcNow() }, "ann").Single(m => m.Name == "Buffer list").Items;
        Assert.True(EntryOf(onTop, close).IsEnabled);
        Assert.True(EntryOf(byName, close).IsEnabled);
        Assert.Empty(Doubled("Buffer", onTop));
        var reopen = EntryOf(onTop, "Reopen closed buffer");
        Assert.True(reopen.IsEnabled);
        reopen.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        await t.Until(() => t.Network.Find("bea") is not null, "chat reopened");
    });

    [Fact]
    public Task Closing_from_the_buffer_list_can_keep_the_channel_open() => windows.Run(async () =>
    {
        using var server = new ScriptedServer();
        await using var t = new TestApp(server.Config("#cats")) { Server = server };
        await t.Network.ConnectAsync();
        await server.Accept();
        await server.Expect("JOIN");
        await server.Send(":me!u@h JOIN #cats");
        await t.Until(() => t.Network.Find("#cats")?.IsIn == true, "joined");
        var cats = t.App.Current = t.Conversation("#cats");
        t.App.Preferences.JoinedClosing = JoinedClosing.KeepOpen;
        var line = new ChatLine(t.App.Wording) { Kind = LineKind.Message, Text = "one", Time = t.App.Clock.GetUtcNow() };
        var menu = WindowOf(t.App).MenusFor(cats, line, "ann").Single(m => m.Name == "Buffer list").Items;
        var close = Assert.Single(menu.OfType<MenuItem>(), i => LabelOf(i).EndsWith("close", StringComparison.OrdinalIgnoreCase));
        close.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        await server.Expect("PART #cats");
        await server.Send(":me!u@h PART #cats");
        await t.Until(() => !cats.IsIn || cats.IsClosed, "left");
        Assert.Same(cats, t.Network.Find("#cats"));
    });
}
