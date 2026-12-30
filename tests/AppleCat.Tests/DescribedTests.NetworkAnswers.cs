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
}
