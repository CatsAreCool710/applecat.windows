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
using AppleCat.Irc.Session;

namespace AppleCat.Tests;

public partial class DescribedTests
{
    [Theory]
    [InlineData(true, "Correction", "sent or removed meanwhile")]
    [InlineData(false, "/part", "Only messages")]
    [InlineData(false, "Correction", "Type a time")]
    public Task A_scheduled_message_comes_back_with_the_changes_when_it_cannot_be_saved(bool gone, string change, string reason) => windows.Run(() =>
    {
        var t = WindowThread.Make(new NetworkConfig { Name = "Net", ConnectAtStart = false });
        var app = t.App;
        var cats = t.Network.Open("#cats", ConversationKind.Channel);
        Assert.Null(app.Later.Add(cats, "First text", app.Clock.GetUtcNow().AddDays(1)));
        var message = Assert.Single(app.Later.All);
        var window = new LaterWindow(null, app);
        try
        {
            List<string> problems = [];
            var when = reason == "Type a time" ? "a while ago" : "45m";
            var asked = 0;
            window.Edit(fields =>
            {
                if (++asked == 1)
                {
                    if (gone)
                    {
                        Assert.True(app.Later.Remove(message));
                    }

                    return [change, when];
                }

                Assert.Equal(change, fields[0].Value);
                Assert.Equal(when, fields[1].Value);
                return null;
            }, problems.Add);
            Assert.Contains(reason, Assert.Single(problems), StringComparison.Ordinal);
            Assert.Equal(2, asked);
            Assert.Equal("First text", message.Text);
        }
        finally
        {
            window.Close();
        }
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task People_blocked_in_all_programs_have_a_list_only_where_the_bouncer_can(bool canBlock) => windows.Run(async () =>
    {
        using var server = new ScriptedServer();
        var config = server.Config();
        (config.Bouncer, config.BouncerUser, config.BouncerNetwork) = (BouncerKind.Soju, "me", "libera");
        await using var t = new TestApp(config) { Server = server };
        t.App.Secrets.Keep(Secrets.Bouncer(config.Id), "pa55");
        var connecting = t.Network.ConnectAsync();
        await server.Accept("sasl message-tags batch draft/metadata-2", "BOUNCER_NETID=1 ");
        await connecting;
        await t.Until(() => t.Network.IsConnected, "connected");
        t.Network.Blocks.Handle(new MetadataEvent("bob", "soju.im/blocked", "1"));
        t.Network.Blocks.Handle(new MetadataFollowedEvent(["soju.im/muted", .. canBlock ? ["soju.im/blocked"] : Array.Empty<string>()]));
        var window = new IgnoredWindow(null!, t.Network);
        try
        {
            var which = LogicalTree(window).OfType<ComboBox>().Single();
            var at = which.Items.Cast<object>().Select(i => i.ToString()).ToList().IndexOf("Blocked in all your programs");
            Assert.Equal(canBlock ? 1 : -1, at);
            if (canBlock)
            {
                which.SelectedIndex = at;
                Assert.Single(LogicalTree(window).OfType<ListBox>().Single().Items);
            }
        }
        finally
        {
            window.Close();
        }
    });

    [Fact]
    public Task The_upload_page_keeps_a_key_for_its_own_site() => windows.Run(() =>
    {
        var t = WindowThread.Make(new NetworkConfig { Name = "Net", ConnectAtStart = false });
        var p = t.App.Preferences;
        (p.UploadSite, p.UploadHeaders) = ("https://up.example/in", "X-Key: {key}");
        t.App.Secrets.Keep(Secrets.UploadKey, "https://up.example k1");
        var window = new SettingsWindow(null!, p, [], (_, _, _) => { }, app: t.App);
        try
        {
            var site = Setting<ComboBox>(window, "Upload site");
            var key = Setting<PasswordBox>(window, "Your key for the site");
            Assert.Equal(("Another", "k1"), (site.SelectedItem, key.Password));
            site.SelectedItem = "imgbb.com, only pictures, needs a key";
            Assert.Equal("", key.Password);
            site.SelectedItem = "Another";
            Assert.Equal("k1", key.Password);
        }
        finally
        {
            window.Close();
        }
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task Only_the_same_list_can_ask_again_after_a_change(bool added) => windows.Run(async () =>
    {
        using var server = new ScriptedServer();
        await using var t = new TestApp(server.Config()) { Server = server };
        var connecting = t.Network.ConnectAsync();
        await server.Accept(tokens: "SILENCE=3 ");
        await connecting;
        await t.Until(() => t.Network.Lists.Has(ServerListKind.Silence), "SILENCE is supported");
        var window = new IgnoredWindow(null!, t.Network);
        try
        {
            var which = LogicalTree(window).OfType<ComboBox>().Single();
            which.SelectedIndex = 5;
            await server.Expect("SILENCE");
            await server.Send(":s 272 me :End of Silence List");
            await t.Until(() => t.App.Announcer.Last.Contains("0 entries", StringComparison.Ordinal), "answer came", 4);
            var pending = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            List<ServerListKind> asked = [];
            window.AskList = kind =>
            {
                asked.Add(kind);
                return Task.FromResult<IReadOnlyList<string>?>(["other"]);
            };
            var saving = window.ChangeServerAsync("ann", added, (_, _, _) => pending.Task);
            which.SelectedIndex = 1;
            t.Listener.Take();
            pending.SetResult(true);
            await saving;
            Assert.Empty(asked);
            Assert.Empty(t.Listener.Take());
        }
        finally
        {
            window.Close();
        }
    });

    [Theory]
    [InlineData("Read failed")]
    [InlineData("Read failed.")]
    public void A_sound_import_problem_ends_in_one_period(string reason)
    {
        Assert.Equal("Read failed.", SoundPicker.Reason(reason));
    }
}
