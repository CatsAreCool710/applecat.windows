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

    [Fact]
    public Task A_long_text_that_cannot_be_kept_needs_an_answer_before_exit() => windows.Run(async () =>
    {
        using var site = new UploadSite();
        await using var t = new TestApp(web: site);
        t.App.Preferences.PasteSite = "paste.rs";
        var ann = t.Network.OpenChat("ann");
        t.App.Current = ann;
        var box = WindowOf(t.App).Split.Active.Box;
        box.Text = "first";
        var pending = box.UploadAsync(ann, box.Text, PasteChoice.Site);
        try
        {
            Assert.Empty(box.Text);
            Assert.Same(ann, Assert.Single(t.App.Uploads.UnsavedTexts).Where);
            string? question = null;
            Assert.False(ChatWindow.MayLeave(t.App, text =>
            {
                question = text;
                return false;
            }));
            Assert.Contains("ann", question, StringComparison.Ordinal);
            Assert.Contains("cut off", question, StringComparison.Ordinal);
            Assert.True(ChatWindow.MayLeave(t.App, _ => true));
        }
        finally
        {
            site.Ready.SetResult();
            await pending;
        }

        Assert.True(ChatWindow.MayLeave(t.App, _ => throw new InvalidOperationException("The upload finished")));
    });

    [Fact]
    public Task A_text_sent_as_a_file_before_closing_is_in_the_box_at_the_next_start() => windows.Run(async () =>
    {
        var t = WindowThread.Make();
        using var server = new ScriptedServer();
        using var site = new UploadSite();
        var config = server.Config();
        config.ConnectAtStart = false;
        var store = new SettingsStore(t.App.DataFolder);
        ChatApp Open(Settings settings) => new(settings, store, t.Secrets, new Irc.Net.MemorySecurePromiseStore(), new HistoryStore(null), t.Listener)
        {
            DataFolder = t.App.DataFolder,
            UsualLogFolder = t.App.DataFolder,
            MayCheckForUpdates = false,
            IsActive = true,
            WebHandler = site,
            Pace = Irc.Net.SendPace.None,
        };

        Task? pending = null;
        try
        {
            await using var app = Open(new Settings { Networks = [config] });
            app.Preferences.UserModes = "+i";
            app.Preferences.UploadSite = "https://files.example/upload";
            var network = app.Networks[0];
            try
            {
                await network.ConnectAsync();
                await server.Accept();
                await server.Expect("MODE me +i");
                var ann = network.OpenChat("ann");
                app.Current = ann;
                var window = WindowOf(app);
                var box = window.Split.Active.Box;
                box.Text = "one\ntwo";
                pending = box.UploadAsync(ann, box.Text, PasteChoice.Upload);
                Assert.Empty(box.Text);
                Assert.Single(app.Uploads.Running);
                Assert.True(ChatWindow.MayLeave(app, _ => throw new InvalidOperationException("The draft can be kept")));
                box.Text = "next";
                window.KeepPlaces();
            }
            finally
            {
                server.Hang();
            }
        }
        finally
        {
            site.Ready.SetResult();
            if (pending is not null)
            {
                await pending;
            }
        }

        await using var again = Open(store.Load());
        again.Current = again.Networks[0].OpenChat("ann");
        Assert.Equal("one\ntwo\nnext", WindowOf(again).Split.Active.Box.Text.ReplaceLineEndings("\n"));
    });

    [Fact]
    public Task An_unexpected_failure_puts_the_text_back() => windows.Run(async () =>
    {
        var t = WindowThread.Make();
        var ann = t.Network.OpenChat("ann");
        t.App.Current = ann;
        var box = WindowOf(t.App).Split.Active.Box;
        box.Text = "one\ntwo";
        await Assert.ThrowsAsync<InvalidOperationException>(() => box.UploadAsync(ann, box.Text, () => throw new InvalidOperationException("not sent")));
        Assert.Equal("one\ntwo", box.Text.ReplaceLineEndings("\n"));
    });

    [Fact]
    public Task After_the_chat_was_closed_the_link_is_told_instead_of_the_box() => windows.Run(async () =>
    {
        using var site = new UploadSite();
        await using var t = new TestApp(web: site);
        t.App.Preferences.PasteSite = "paste.rs";
        var ann = t.Network.OpenChat("ann");
        t.App.Current = ann;
        var box = WindowOf(t.App).Split.Active.Box;
        box.Text = "one\ntwo";
        var pending = box.UploadAsync(ann, box.Text, PasteChoice.Site);
        try
        {
            Assert.Single(t.App.Uploads.Running);
            await t.Network.CloseAsync(ann);
        }
        finally
        {
            site.Ready.SetResult();
            await pending;
        }

        Assert.Contains("https://files.example/here", t.App.Announcer.Last, StringComparison.Ordinal);
        Assert.DoesNotContain("message box", t.App.Announcer.Last, StringComparison.Ordinal);
        Assert.Empty(ann.Waiting);
    });

    [Theory]
    [InlineData("paste", "A black cat")]
    [InlineData("closed", "A black cat")]
    [InlineData("paste", "")]
    [InlineData("paste", null)]
    [InlineData("drop", "A black cat")]
    [InlineData("choose", "A black cat")]
    public Task A_picture_description_goes_before_its_link_in_the_first_chat(string how, string? description) => windows.Run(async () =>
    {
        using var site = new UploadSite();
        using var server = new ScriptedServer();
        await using var t = new TestApp(server.Config(), web: site) { Server = server };
        t.App.Preferences.UserModes = "+i";
        t.App.Preferences.UploadSite = "https://files.example/upload";
        t.App.Preferences.CleansPictures = false;
        var connecting = t.Network.ConnectAsync();
        await server.Accept();
        await server.Expect("MODE me +i");
        await connecting;
        var ann = t.Network.OpenChat("ann");
        var bea = t.Network.OpenChat("bea");
        t.App.Current = ann;
        var box = WindowOf(t.App).Split.Active.Box;
        var asked = 0;
        string? Ask(string question, string? label)
        {
            asked++;
            Assert.Contains("Anyone who has the link", question, StringComparison.Ordinal);
            Assert.Equal("_Description, for people who can't see it (optional)", label);
            t.App.Current = bea;
            if (how == "closed")
            {
                t.Network.Conversations.Remove(ann);
            }

            box.Text = "other";
            return description;
        }

        site.Ready.SetResult();
        if (how is "paste" or "closed")
        {
            await box.OfferPictureAsync(ann, new System.IO.MemoryStream([1]), Ask);
        }
        else
        {
            var folder = System.IO.Directory.CreateDirectory(t.App.DataFolder);
            var path = System.IO.Path.Combine(folder.FullName, "cat.PNG");
            await System.IO.File.WriteAllTextAsync(path, "cat", TestContext.Current.CancellationToken);
            await box.OfferAsync(ann, [path], how == "drop", Ask);
        }

        Assert.Equal(1, asked);
        Assert.Equal("other", box.Text);
        if (how == "closed")
        {
            Assert.Contains("closed", t.App.Announcer.Last, StringComparison.Ordinal);
            Assert.DoesNotContain(t.Network.Server.Lines, line => line.Text.Contains("files.example/here", StringComparison.Ordinal));
            return;
        }

        t.App.Current = ann;
        var expected = description is null ? "" : (description.Length == 0 ? "" : description + " ") + "https://files.example/here";
        Assert.Equal(expected, box.Text.TrimEnd());
    });

    [Theory]
    [InlineData("Send the picture?", "Send")]
    [InlineData("Send the picture? " + Uploads.NotEncrypted + ".", "Cancel")]
    public Task The_question_about_a_picture_begins_on_the_button_for_Enter(string text, string expected) => windows.Run(() =>
    {
        var question = WriteBox.PictureQuestion(WindowOf(WindowThread.Make().App), text, "_Description");
        var button = Assert.IsAssignableFrom<Button>(System.Windows.Input.FocusManager.GetFocusedElement(question));
        Assert.True(button.IsDefault);
        Assert.Equal(expected, button.Content.ToString()!.Replace("_", "", StringComparison.Ordinal));
    });
}
