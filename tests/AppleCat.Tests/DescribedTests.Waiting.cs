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
using AppleCat.Core;
using AppleCat.Core.Tests;

namespace AppleCat.Tests;

public partial class DescribedTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task A_reply_that_could_not_be_sent_waits_in_the_right_box(bool isOpen) => windows.Run(async () =>
    {
        var t = WindowThread.Make();
        var ann = t.Network.OpenChat("ann");
        var bea = t.Network.OpenChat("bea");
        ann.Draft = "one";
        bea.Draft = "two";
        t.App.Current = isOpen ? ann : bea;
        var pane = WindowOf(t.App).Split.Active;
        var line = new ChatLine(t.App.Wording) { Kind = LineKind.Message, Text = "there?", Sender = "ann", Time = t.App.Clock.GetUtcNow() };
        Assert.False(await new Alert(AlertKind.PrivateMessage, ann, line, false).ReplyAsync("three"));
        Assert.Equal(isOpen ? "one three" : "two", pane.Box.Text);
        t.App.Current = bea;
        Assert.Equal("two", pane.Box.Text);
        t.App.Current = ann;
        Assert.Equal("one three", pane.Box.Text);
        Assert.Empty(ann.Waiting);
        t.App.Current = bea;
        t.App.Current = ann;
        Assert.Equal("one three", pane.Box.Text);
    });

    [Fact]
    public Task A_link_for_the_other_channel_of_the_buffer_waits_for_it() => windows.Run(async () =>
    {
        using var server = new ScriptedServer();
        using var site = new UploadSite();
        await using var t = new TestApp(server.Config("#ants", "#bees"), web: site) { Server = server };
        await t.Network.ConnectAsync();
        await server.Accept();
        await server.Expect("JOIN");
        await server.Send(":me!u@h JOIN #ants", ":me!u@h JOIN #bees");
        await t.Until(() => t.Network.Find("#ants")?.IsIn == true && t.Network.Find("#bees")?.IsIn == true, "joined both channels");
        var ants = t.Conversation("#ants");
        var bees = t.Conversation("#bees");
        var made = t.App.AddWindow("insects", Levels.None)!;
        t.App.Hold(made, ants);
        t.App.Hold(made, bees);
        t.App.Current = made;
        var pane = WindowOf(t.App).Split.Active;
        Assert.Same(ants, pane.Shown);
        t.App.Preferences.UploadSite = "https://files.example/upload";
        var upload = t.App.Uploads.SendTextAsync(ants, "a long text");
        try
        {
            Assert.Same(ants, Assert.Single(t.App.Uploads.Running).Where);
            t.App.Current = bees;
            pane.Box.Text = "buzz";
        }
        finally
        {
            site.Ready.SetResult();
        }

        Assert.True(await upload);
        Assert.Equal("buzz", pane.Box.Text);
        t.App.Current = ants;
        Assert.Equal("buzz https://files.example/here", pane.Box.Text.TrimEnd());
        Assert.Empty(ants.Draft);
        t.App.Current = bees;
        t.App.Current = ants;
        Assert.Equal("buzz https://files.example/here", pane.Box.Text.TrimEnd());
    });

    [Fact]
    public Task Choosing_another_channel_takes_its_draft_just_once() => windows.Run(() =>
    {
        var t = WindowThread.Make();
        var made = t.App.AddWindow("insects", Levels.None)!;
        var ants = t.Network.Open("#ants", ConversationKind.Channel);
        var bees = t.Network.Open("#bees", ConversationKind.Channel);
        t.App.Hold(made, ants);
        t.App.Hold(made, bees);
        t.App.Current = made;
        var pane = WindowOf(t.App).Split.Active;
        pane.Box.Text = "one";
        bees.Draft = "two";
        t.App.Current = bees;
        Assert.Equal("one two", pane.Box.Text);
        Assert.Empty(bees.Draft);
        t.App.Current = ants;
        t.App.Current = bees;
        Assert.Equal("one two", pane.Box.Text);
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task Text_arriving_while_sending_later_stays_in_the_box(bool accepted) => windows.Run(() =>
    {
        var t = WindowThread.Make();
        var ann = t.Network.OpenChat("ann");
        t.App.Current = ann;
        var window = WindowOf(t.App);
        var box = window.Split.Active.Box;
        box.Text = "send this";
        window.SendLater((where, text) =>
        {
            Assert.Same(ann, where);
            Assert.Equal("send this", text);
            where.Give("https://files.example/here");
            return accepted;
        });
        var expected = (accepted ? "" : "send this ") + "https://files.example/here";
        Assert.Equal(expected, box.Text);
        t.App.Current = t.Network.Server;
        t.App.Current = ann;
        Assert.Equal(expected, box.Text);
    });

    [Fact]
    public Task Sending_later_leaves_another_chat_alone() => windows.Run(() =>
    {
        var t = WindowThread.Make();
        var ann = t.Network.OpenChat("ann");
        var bea = t.Network.OpenChat("bea");
        t.App.Current = ann;
        var window = WindowOf(t.App);
        var box = window.Split.Active.Box;
        box.Text = "send this";
        window.SendLater((where, text) =>
        {
            t.App.Current = bea;
            box.Text = "leave this";
            return true;
        });
        Assert.Equal("leave this", box.Text);
        t.App.Current = ann;
        Assert.Empty(box.Text);
    });

    [Theory]
    [InlineData("send this", false)]
    [InlineData("send this ", true)]
    public Task Sending_later_keeps_the_spaces_of_the_next_text(string original, bool moves) => windows.Run(() =>
    {
        var t = WindowThread.Make();
        var ann = t.Network.OpenChat("ann");
        t.App.Current = ann;
        var window = WindowOf(t.App);
        var box = window.Split.Active.Box;
        box.Text = original;
        window.SendLater((where, text) =>
        {
            where.Give("  next");
            if (moves)
            {
                t.App.Current = t.Network.Server;
            }

            return true;
        });
        t.App.Current = ann;
        Assert.Equal("  next", box.Text);
    });

    [Fact]
    public Task Two_channels_of_the_same_name_say_their_networks_when_typing_to_them() => windows.Run(async () =>
    {
        var first = new NetworkConfig { Name = "First", ConnectAtStart = false };
        var second = new NetworkConfig { Name = "Second", ConnectAtStart = false };
        await using var t = new TestApp(settings: new Settings { Networks = [first, second] });
        var cats = t.App.Networks[0].Open("#cats", ConversationKind.Channel);
        var other = t.App.Networks[1].Open("#cats", ConversationKind.Channel);
        t.App.Current = t.App.Networks[1].Server;
        t.App.Current = t.Network.Server;
        var window = WindowOf(t.App);
        var made = t.App.AddWindow("pets", Levels.None)!;
        Assert.True(t.App.Hold(made, cats));
        t.App.Current = made;
        Assert.Same(cats, window.Split.Active.Shown);
        var box = window.Split.Active.Box;
        string[] Items() => [.. window.TypeToItems(made).Items.Cast<MenuItem>().Select(i => (string)i.Header)];
        Assert.Equal("Message to #cats", NameOf(box));
        Assert.Equal(["#cats"], Items());
        Assert.EndsWith("To #cats", ChatWindow.SpokenOf(cats), StringComparison.Ordinal);
        Assert.True(t.App.Hold(made, other));
        Assert.Equal("#cats on First", cats.TalkName);
        Assert.Equal("Message to #cats on First", NameOf(box));
        Assert.EndsWith("To #cats on First", ChatWindow.SpokenOf(cats), StringComparison.Ordinal);
        Assert.Equal(["#cats on First", "#cats on Second"], Items());
        t.App.Current = other;
        Assert.Equal("Message to #cats on Second", NameOf(box));
        Assert.EndsWith("To #cats on Second", ChatWindow.SpokenOf(other), StringComparison.Ordinal);
    });
}
