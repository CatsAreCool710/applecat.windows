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
using System.Windows.Threading;
using AppleCat.Core;

namespace AppleCat.Tests;

public partial class DescribedTests
{
    [Theory]
    [InlineData("")]
    [InlineData("First page")]
    public Task A_list_can_say_how_many_rows_were_left_out(string initial) => windows.Run(() =>
    {
        var content = new ListContent("Files") { About = initial };
        content.Set([new("a", "First"), new("b", "Second")]);
        var window = new ListWindow(null, content);
        try
        {
            var list = LogicalTree(window).OfType<RowList>().Single();
            list.SelectedIndex = 1;
            var before = list.SelectedItem;
            content.About = "The first two of 300 files";
            var note = Assert.Single(LogicalTree(window).OfType<TextBox>(), b => b.IsReadOnly && b.Visibility == Visibility.Visible);
            Assert.Equal(content.About, note.Text);
            Assert.Same(before, list.SelectedItem);
            content.About = "";
            Assert.Equal(Visibility.Collapsed, note.Visibility);
            Assert.Same(before, list.SelectedItem);
        }
        finally
        {
            window.Close();
        }
    });

    [Fact]
    public Task Clear_in_the_menu_is_still_clear_with_an_alias() => windows.Run(async () =>
    {
        var t = WindowThread.Make(new NetworkConfig { Name = "Net", ConnectAtStart = false });
        var app = t.App;
        app.Current = t.Network.Server;
        var window = ChatWindow.Unseen(app);
        app.Client = window;
        window.ShowSplits();
        app.Settings.Aliases["clear"] = "/alias";
        Assert.True(await Commands.TypedAsync(app, t.Network.Server, "/clear"));
        Assert.NotEmpty(t.Network.Server.Lines);
        Assert.True(Assert.Single(((IClientActions)window).Actions, a => a.Name == "clear").Run());
        await Dispatcher.Yield(DispatcherPriority.ContextIdle);
        Assert.Empty(t.Network.Server.Lines);
    });
}
