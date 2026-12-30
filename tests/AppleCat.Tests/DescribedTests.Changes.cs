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
}
