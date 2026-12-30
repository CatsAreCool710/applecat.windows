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
}
