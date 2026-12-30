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
using AppleCat.Core;
using AppleCat.Core.Tests;
using AppleCat.Irc.Protocol;
using AppleCat.Irc.Session;

namespace AppleCat.Tests;

public partial class DescribedTests
{
    [Theory]
    [InlineData("confirm")]
    [InlineData("nick")]
    [InlineData("same")]
    public Task A_channel_link_still_has_to_match_after_each_question(string when) => windows.Run(() =>
    {
        var t = WindowThread.Make(TwoServers());
        var link = new IrcLink("one.test", 6697, true, "#cats", null);
        var plan = ChatWindow.PlanForLink(t.App, link, (_, _) => throw new InvalidOperationException());
        Assert.Same(t.Network, plan?.Network);
        List<string> asked = [];
        bool Answer(string question)
        {
            asked.Add(question);
            if (when == question)
            {
                var replacement = t.Network.Config.Copy();
                replacement.Host = "changed.test";
                t.App.ChangeNetwork(t.Network, replacement);
            }

            return true;
        }

        var agreed = ChatWindow.ConfirmLink(t.Network, link, () => Answer("confirm"), () => Answer("nick"));
        Assert.Equal(when == "same", agreed);
        Assert.Equal(when == "confirm" ? ["confirm"] : ["confirm", "nick"], asked);
    });

    [Theory]
    [InlineData("first")]
    [InlineData("second")]
    [InlineData("cancel")]
    [InlineData("changed")]
    public Task A_link_asks_which_of_two_matching_networks_to_use(string choice) => windows.Run(() =>
    {
        var t = WindowThread.Make(TwoServers());
        var other = TwoServers();
        other.Name = "Other";
        var second = t.App.AddNetwork(other);
        var link = new IrcLink("one.test", 6697, true, "#cats", null);
        var asked = false;
        var plan = ChatWindow.PlanForLink(t.App, link, (question, names) =>
        {
            asked = true;
            Assert.Contains("#cats", question, StringComparison.Ordinal);
            Assert.Equal(["Net", "Other"], names);
            if (choice == "changed")
            {
                var replacement = other.Copy();
                replacement.Host = "changed.test";
                t.App.ChangeNetwork(second, replacement);
            }

            return choice switch { "cancel" => null, "first" => 0, _ => 1 };
        });
        Assert.True(asked);
        if (choice is "cancel" or "changed")
        {
            Assert.Null(plan);
        }
        else
        {
            Assert.Same(choice == "first" ? t.Network : second, plan?.Network);
        }

        var single = ChatWindow.PlanForLink(t.App, new IrcLink("new.test", 6697, true, null, null),
            (_, _) => throw new InvalidOperationException());
        Assert.NotNull(single?.ToAdd);
    });

    [Theory]
    [InlineData("bouncer", "ZNC *status ListNetworks")]
    [InlineData("admin", "ADMIN")]
    [InlineData("stats", "STATS k")]
    [InlineData("exceptions", "MODE #a +e *!*@host.test")]
    [InlineData("invites", "MODE #a +I *!*@host.test")]
    public Task Buttons_in_network_tools_run_their_own_command(string name, string expected) => windows.Run(async () =>
    {
        using var server = new ScriptedServer();
        await using var t = new TestApp(server.Config("#a")) { Server = server };
        _ = t.Network.ConnectAsync();
        await server.Accept();
        await server.Send(":me!u@h JOIN #a");
        await t.Until(() => t.Network.Find("#a")?.IsIn == true, "in #a");
        var channel = t.Conversation("#a");

        t.App.Settings.Aliases[name] = "/echo typed";
        Assert.True(await Commands.TypedAsync(t.App, channel, "/" + name));
        Assert.Contains(channel.Lines, l => l.Text == "typed");
        t.App.Settings.Aliases[name] = "/echo alias";
        if (name == "bouncer")
        {
            t.Network.Config.Bouncer = BouncerKind.Znc;
        }

        System.Windows.Window window = name switch
        {
            "bouncer" => new BouncerWindow(null!, t.App, t.Network),
            "admin" or "stats" => new OperatorWindow(null!, t.App, channel),
            _ => new ChannelWindow(null!, channel),
        };
        try
        {
            if (window is ChannelWindow tools)
            {
                Assert.True(await tools.AddExceptionAsync(name == "exceptions" ? 'e' : 'I', "*!*@host.test"));
            }
            else
            {
                var pages = LogicalTree(window).OfType<Pages>().Single();
                pages.Select(pages.Count - 1);
                if (name == "stats")
                {
                    NetworkField<System.Windows.Controls.TextBox>(window, "Statistics letter, such as u or k").Text = "k";
                }

                ChooseButton(ButtonOf(window, name switch { "bouncer" => "Show status", "admin" => "Who runs it", _ => "Show statistics" }));
            }

            var sent = await server.Rest(t);
            Assert.DoesNotContain(channel.Lines.Concat(t.Network.Server.Lines), l => l.Text.StartsWith("alias", StringComparison.Ordinal));
            Assert.Single(sent, line => line.Replace(" :", " ", StringComparison.Ordinal) == expected);
        }
        finally
        {
            window.Close();
        }
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task The_result_of_removing_a_network_is_given(bool failed) => windows.Run(async () =>
    {
        var t = WindowThread.Make(TwoServers());
        var app = t.App;
        var other = app.AddNetwork(new NetworkConfig { Name = "Other", Nick = "me", Host = "other.test", ConnectAtStart = false });
        app.Current = t.Network.Server;
        app.History.Add(other.Config.Id, "#cats", new StoredLine(app.Clock.GetUtcNow(), LineKind.Message, "ann", "cats"));
        await app.History.ReadyAsync();
        if (failed)
        {
            await app.History.DisposeAsync();
        }

        await RemoveWindow.RemoveAsync(app, other, true);
        Assert.DoesNotContain(other, app.Networks);
        Assert.Contains("Removed Other", app.Announcer.Last, StringComparison.Ordinal);
        Assert.Equal(failed, app.Announcer.Last.Contains("/deletehistory", StringComparison.Ordinal));
    });

    [Fact]
    public Task A_friend_and_channel_added_while_editing_a_network_stay() => windows.Run(() =>
    {
        var t = WindowThread.Make(TwoServers());
        var before = t.Network.Config.Copy();
        var changed = before.Copy();
        var window = new NetworkEditor(null!, t.App, changed, false);
        try
        {
            t.Network.Config.Friends.Add("ann");
            t.Network.Config.Channels.Add(new ChannelConfig { Name = "#cats" });
            changed.RealName = "First Last";
            window.SaveChanges(t.Network, before);
            Assert.Equal("First Last", t.Network.Config.RealName);
            Assert.Contains("ann", t.Network.Config.Friends);
            Assert.Contains(t.Network.Config.Channels, c => c.Name == "#cats");
        }
        finally
        {
            window.Close();
        }
    });

    [Theory]
    [InlineData("", true, "6697")]
    [InlineData("", false, "6667")]
    [InlineData("7000", false, "7000")]
    public void Editing_a_nick_on_soju_keeps_the_port(string port, bool encrypted, string expected)
    {
        var initial = BouncerWindow.FirstPort(port, encrypted);
        Assert.Equal(expected, initial);
        Assert.Null(BouncerWindow.PortChange(port, encrypted, initial));
        Assert.Equal((ushort)7123, BouncerWindow.PortChange(port, encrypted, "7123"));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public Task Removing_a_network_here_waits_for_the_bouncer(bool removed, bool closed) => windows.Run(async () =>
    {
        var config = TwoServers();
        config.Bouncer = BouncerKind.Soju;
        var t = WindowThread.Make(config);
        var here = t.App.AddNetwork(new NetworkConfig { Name = "Other", Nick = "me", Host = "other.test", ConnectAtStart = false });
        var window = new BouncerWindow(null!, t.App, t.Network);
        try
        {
            var response = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var questions = 0;
            var removing = window.RemoveHereAsync(here, response.Task, () =>
            {
                questions++;
                return Task.FromResult<bool?>(null);
            });
            var alreadyAsked = questions;
            if (closed)
            {
                window.Close();
            }

            response.SetResult(removed);
            await removing;
            Assert.Equal(0, alreadyAsked);
            Assert.Equal(removed && !closed ? 1 : 0, questions);
            Assert.Contains(here, t.App.Networks);
        }
        finally
        {
            if (!closed)
            {
                window.Close();
            }
        }
    });

    [Theory]
    [InlineData("renamed")]
    [InlineData("replaced")]
    [InlineData("other bouncer")]
    public Task A_question_about_removal_only_counts_for_the_same_network(string change) => windows.Run(async () =>
    {
        var config = TwoServers();
        config.Bouncer = BouncerKind.Soju;
        var t = WindowThread.Make(config);
        static BouncerNetwork Entry(string id, string name) => new(id, ImmutableSortedDictionary<string, string>.Empty.Add("name", name));
        var known = t.Network.BouncerNetworks;
        known["7"] = Entry("7", "cats");
        var window = new BouncerWindow(null!, t.App, t.Network);
        try
        {
            var asked = false;
            var sent = false;
            await window.RemoveAfterAnswerAsync(text =>
            {
                Assert.Contains("cats", text, StringComparison.Ordinal);
                asked = true;
                if (change == "other bouncer")
                {
                    t.App.ChangeNetwork(t.Network, config.Copy());
                }
                else
                {
                    known["7"] = Entry("7", "dogs");
                    if (change == "replaced")
                    {
                        known["8"] = Entry("8", "cats");
                    }
                }

                return true;
            }, _ =>
            {
                sent = true;
                return Task.FromResult(false);
            });
            Assert.True(asked);
            Assert.False(sent);
        }
        finally
        {
            window.Close();
        }
    });

    [Fact]
    public Task A_command_on_one_line_is_sent_as_one_line() => windows.Run(async () =>
    {
        using var server = new ScriptedServer();
        var config = server.Config();
        await using var t = new TestApp(config) { Server = server };
        var connecting = t.Network.ConnectAsync();
        await server.Accept("batch labeled-response soju.im/bouncer-networks soju.im/bouncer-networks-notify");
        await connecting;
        await t.Until(() => t.Network.IsConnected, "connected");
        (config.Bouncer, config.BouncerNetwork) = (BouncerKind.Soju, "libera");
        t.Network.Handle(new BouncerNetworkEvent(new BouncerNetwork("7",
            ImmutableSortedDictionary<string, string>.Empty.Add("name", "libera").Add("state", "connected")), IsRemoved: false));
        var window = new BouncerWindow(null!, t.App, t.Network);
        try
        {
            var changing = window.ChangeCommandsAsync("libera", "/msg bot hello; there", _ => true);
            var sent = await server.Expect("PRIVMSG BouncerServ :network update ");
            await server.Expect("PING applecat-networks");
            await server.Send(":s PONG s applecat-networks");
            Assert.True(await changing.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
            Assert.Equal("PRIVMSG BouncerServ :network update \"libera\" -connect-command \"PRIVMSG bot :hello; there\"", sent);
        }
        finally
        {
            window.Close();
        }
    });

    [Fact]
    public Task Clearing_the_commands_of_a_bouncer_asks_first() => windows.Run(async () =>
    {
        var config = TwoServers();
        config.Bouncer = BouncerKind.Soju;
        var t = WindowThread.Make(config);
        var window = new BouncerWindow(null!, t.App, t.Network);
        try
        {
            List<string> questions = [];
            Assert.False(await window.ChangeCommandsAsync("libera", " ", text => { questions.Add(text); return false; }));
            Assert.Contains("libera", Assert.Single(questions), StringComparison.Ordinal);
        }
        finally
        {
            window.Close();
        }
    });

    [Fact]
    public Task A_disconnected_operator_does_not_hear_sent() => windows.Run(async () =>
    {
        var t = WindowThread.Make(TwoServers());
        var window = new OperatorWindow(null!, t.App, t.Network.Server);
        try
        {
            await window.SendAsync(["STATS", "u"]);
            Assert.Contains("Not connected", t.App.Announcer.Last, StringComparison.Ordinal);
            Assert.DoesNotContain("Sent", t.App.Announcer.Last, StringComparison.Ordinal);
        }
        finally
        {
            window.Close();
        }
    });
}
