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
using System.Windows.Controls;
using AppleCat.Core;
using AppleCat.Irc.Protocol;

namespace AppleCat.Tests;

public partial class DescribedTests
{
    private static T NetworkField<T>(Window window, string name)
        where T : Control => Assert.IsAssignableFrom<T>(Assert.Single(LogicalTree(window).OfType<Pages>().Single().Fields(), f => f.Field is T && f.Name == name).Field);

    private static NetworkConfig TwoServers() => new()
    {
        Name = "Net",
        Host = "one.test",
        Port = 6697,
        ConnectAtStart = false,
        Nick = "me",
        ServerOptions = "-4 -host 127.0.0.1",
        OtherServers = ["two.test 7000 -6 -host ::1"],
    };

    [Theory]
    [InlineData("no")]
    [InlineData("65536")]
    [InlineData("0")]
    public Task A_wrong_port_leaves_both_servers_where_they_were(string text) => windows.Run(() =>
    {
        var config = TwoServers();
        var window = new NetworkEditor(null!, WindowThread.Make(config).App, config.Copy(), false);
        try
        {
            var port = NetworkField<TextBox>(window, "Port");
            var host = NetworkField<TextBox>(window, "Server address");
            var servers = NetworkField<RowList>(window, "Other servers, tried in turn when that one can't be reached");
            servers.SelectedIndex = 0;
            var other = Assert.Single(servers.Items.Cast<object>());
            port.Text = text;
            List<(string Reason, Control Field)> warnings = [];
            window.MakeFirst((reason, field) => warnings.Add((reason, field)));
            var (reason, field) = Assert.Single(warnings);
            Assert.Contains("65535", reason, StringComparison.Ordinal);
            Assert.Same(port, field);
            Assert.Equal(text, port.Text);
            Assert.Equal("one.test", host.Text);
            Assert.Same(other, Assert.Single(servers.Items.Cast<object>()));
        }
        finally
        {
            window.Close();
        }
    });

    [Fact]
    public Task The_first_server_has_its_own_address_and_ip_version_too() => windows.Run(() =>
    {
        var config = TwoServers();
        var window = new NetworkEditor(null!, WindowThread.Make(config).App, config.Copy(), false);
        try
        {
            var servers = NetworkField<RowList>(window, "Other servers, tried in turn when that one can't be reached");
            servers.SelectedIndex = 0;
            var kind = NetworkField<ComboBox>(window, "IP version for this server");
            var local = NetworkField<TextBox>(window, "Local address (blank for that of the network)");
            Assert.Equal(1, kind.SelectedIndex);
            Assert.Equal("127.0.0.1", local.Text);
            local.Text = "words";
            Control? refused = null;
            window.MakeFirst((_, field) => refused = field);
            Assert.Same(local, refused);
            local.Text = "127.0.0.2";
            kind.SelectedIndex = 0;
            window.MakeFirst((text, _) => Assert.Fail(text));
            Assert.Equal(2, kind.SelectedIndex);
            Assert.Equal("::1", local.Text);
            Assert.Contains("127.0.0.2", Assert.Single(servers.Items.Cast<object>()).ToString(), StringComparison.Ordinal);
            servers.SelectedIndex = 0;
            window.MakeFirst((text, _) => Assert.Fail(text));
            Assert.Equal(0, kind.SelectedIndex);
            Assert.Equal("127.0.0.2", local.Text);
        }
        finally
        {
            window.Close();
        }
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Chosen_ban_parts_stay_as_they_were(bool own) => windows.Run(() =>
    {
        var config = TwoServers();
        var app = WindowThread.Make(config).App;
        if (own)
        {
            config.Own["ban_type"] = "custom nick domain";
        }
        else
        {
            app.Preferences.BanType = BanKind.Custom;
            app.Preferences.BanParts = BanParts.Nick | BanParts.Domain;
        }

        var changed = config.Copy();
        var window = new NetworkEditor(null!, app, changed, false);
        try
        {
            var box = NetworkField<ComboBox>(window, "Ban by default");
            Assert.Equal((int)BanKind.Custom, box.SelectedIndex);
            window.ApplySettings();
            Assert.Equal(config.Own.GetValueOrDefault("ban_type"), changed.Own.GetValueOrDefault("ban_type"));
            box.SelectedIndex = -1;
            window.ApplySettings();
            Assert.Equal(config.Own.GetValueOrDefault("ban_type"), changed.Own.GetValueOrDefault("ban_type"));
            box.SelectedIndex = (int)BanKind.Nick;
            window.ApplySettings();
            Assert.Equal("nick", changed.Own["ban_type"]);
        }
        finally
        {
            window.Close();
        }
    });

    [Fact]
    public Task Channel_tools_use_the_ban_type_of_the_network() => windows.Run(() =>
    {
        var config = TwoServers();
        config.Own["ban_type"] = "custom nick domain";
        var t = WindowThread.Make(config);
        var channel = t.Network.Open("#cats", ConversationKind.Channel);
        Assert.Equal(BanKind.Custom, t.Network.Preferences.BanType);
        var window = new ChannelWindow(null!, channel, "ann");
        try
        {
            Assert.Equal((int)BanKind.Custom, NetworkField<ComboBox>(window, "Ban by").SelectedIndex);
        }
        finally
        {
            window.Close();
        }
    });

    [Fact]
    public Task Anyone_can_invite_unless_the_channel_is_invite_only() => windows.Run(() =>
    {
        var t = WindowThread.Make(TwoServers());
        var channel = t.Network.Open("#cats", ConversationKind.Channel);
        channel.TakeModes([]);
        channel.SetPeople([new(new("me"), "")]);
        var window = new ChannelWindow(null!, channel, "ann");
        try
        {
            var invite = ButtonOf(window, "Invite");
            Assert.True(invite.IsEnabled);
            Assert.False(ButtonOf(window, "Kick").IsEnabled);
            channel.ChangeModes(ModeChange.ParseChannel("+i", [], t.Network.Rules));
            Assert.False(invite.IsEnabled);
            channel.ChangeModes(ModeChange.ParseChannel("-i", [], t.Network.Rules));
            Assert.True(invite.IsEnabled);
            channel.ChangeModes(ModeChange.ParseChannel("+i", [], t.Network.Rules));
            channel.SetPeople([new(new("me"), "@")]);
            PassUntil(() => invite.IsEnabled);
            Assert.True(invite.IsEnabled);
        }
        finally
        {
            window.Close();
        }
    });
}
