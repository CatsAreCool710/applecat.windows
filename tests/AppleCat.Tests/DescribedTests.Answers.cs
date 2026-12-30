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

using AppleCat.Core;
using AppleCat.Core.Tests;

namespace AppleCat.Tests;

public partial class DescribedTests
{
    [Theory]
    [InlineData(false, "abc!")]
    [InlineData(true, "a\u000304bc\u0003")]
    public Task Picking_while_another_chat_opens_writes_in_the_first_box(bool color, string expected) => windows.Run(() =>
    {
        var t = WindowThread.Make();
        var ann = t.Network.OpenChat("ann");
        var bea = t.Network.OpenChat("bea");
        t.App.Current = ann;
        var window = WindowOf(t.App);
        var box = window.Split.Active.Box;
        box.Text = "abc";
        box.Select(color ? 1 : 3, color ? 2 : 0);
        void Switch()
        {
            t.App.Current = bea;
            box.Text = "leave this";
        }

        if (color)
        {
            window.PickColor(() =>
            {
                Switch();
                return ('\u0003', "Red", "04");
            });
        }
        else
        {
            window.PickEmoji(() =>
            {
                Switch();
                return "!";
            });
        }

        Assert.Equal("leave this", box.Text);
        t.App.Current = ann;
        Assert.Equal(expected, box.Text);
    });

    [Theory]
    [InlineData("invite", "/knock #cats hello")]
    [InlineData("whois", "/whois ann")]
    [InlineData("whowas", "/whowas ann")]
    public Task The_command_after_a_question_goes_to_its_first_network(string what, string wanted) => windows.Run(() =>
    {
        var t = WindowThread.Make();
        var first = t.Network.Server;
        var second = t.App.AddNetwork(new NetworkConfig { Name = "Other", ConnectAtStart = false }).Server;
        t.App.Current = first;
        var window = WindowOf(t.App);
        Conversation? target = null;
        string? command = null;
        string[] Answer()
        {
            t.App.Current = second;
            return what == "invite" ? ["#cats", "hello"] : ["ann", what == "whois" ? "0" : "1"];
        }

        void Send(Conversation to, string text) => (target, command) = (to, text);
        if (what == "invite")
        {
            window.AskForInvite(Answer, Send);
        }
        else
        {
            window.LookUp(Answer, Send);
        }

        Assert.Same(first, target);
        Assert.Equal(wanted, command);
        Assert.Same(second, t.App.Current);
    });

    [Fact]
    public Task A_channel_in_a_message_belongs_to_the_network_it_came_from() => windows.Run(() =>
    {
        var t = WindowThread.Make();
        var ann = t.Network.OpenChat("ann");
        var second = t.App.AddNetwork(new NetworkConfig { Name = "Other", ConnectAtStart = false }).Server;
        t.App.Current = ann;
        var window = WindowOf(t.App);
        var line = new ChatLine(t.App.Wording) { Kind = LineKind.Message, Text = "join #cats", Sender = "ann", Time = t.App.Clock.GetUtcNow() };
        ChatNetwork? picked = null;
        var choose = window.LinksInMessage(line, (network, target) =>
        {
            Assert.Equal("#cats", target);
            picked = network;
        });
        Assert.NotNull(choose);
        t.App.Current = second;
        choose();
        Assert.Same(t.Network, picked);
    });

    [Theory]
    [InlineData("topic", "one", true, false, false)]
    [InlineData("topic", "three", false, true, false)]
    [InlineData("topic", "three", true, true, true)]
    [InlineData("nick", "one", true, false, false)]
    [InlineData("nick", "three", false, true, false)]
    [InlineData("nick", "three", true, true, true)]
    public Task An_unchanged_nick_or_topic_never_puts_the_old_one_back(string what, string text, bool yes, bool asks, bool sends) => windows.Run(() =>
    {
        string? question = null;
        var answer = ChatWindow.MayReplace(what, "one", text, () => "two", ask =>
        {
            question = ask;
            return yes;
        });
        Assert.Equal(sends, answer);
        Assert.Equal(asks, question is not null);
        if (asks)
        {
            Assert.Contains(what, question, StringComparison.Ordinal);
            Assert.Contains("two", question, StringComparison.Ordinal);
        }
    });

    [Fact]
    public Task Messages_are_read_only_after_the_dialog_is_gone() => windows.Run(async () =>
    {
        using var server = new ScriptedServer();
        await using var t = new TestApp(server.Config()) { Server = server };
        t.App.Preferences.UserModes = "+i";
        var connecting = t.Network.ConnectAsync();
        await server.Accept();
        await server.Expect("MODE me +i");
        await connecting;
        var ann = t.Network.OpenChat("ann");
        t.App.Current = ann;
        var window = WindowOf(t.App);
        t.App.HasDialog = true;
        Assert.False(t.App.MayOpen());
        await server.Send(":ann!u@h PRIVMSG me :hello");
        await t.Until(() => ann.Unread > 0, "the unread message behind the dialog");
        Assert.Equal("hello", ann.FirstUnread?.Text);
        window.AfterDialog();
        Assert.False(t.App.HasDialog);
        Assert.Equal(0, ann.Unread);
        Assert.Equal("hello", ann.FirstUnread?.Text);
    });
}
