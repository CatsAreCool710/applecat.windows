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
            content.Explain("The first two of 300 files");
            var note = Assert.Single(LogicalTree(window).OfType<TextBox>(), b => b.IsReadOnly && b.Visibility == Visibility.Visible);
            Assert.Equal(content.About, note.Text);
            Assert.Same(before, list.SelectedItem);
            content.Explain("");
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

    [Theory]
    [InlineData("typing")]
    [InlineData("leaving")]
    [InlineData("waiting")]
    public Task Opening_a_found_message_after_a_wait_respects_the_box_and_buffer(string action) => windows.Run(async () =>
    {
        var t = WindowThread.Make(new NetworkConfig { Name = "Net", ConnectAtStart = false });
        var app = t.App;
        var cats = t.Network.Open("#cats", ConversationKind.Channel);
        var dogs = t.Network.Open("#dogs", ConversationKind.Channel);
        app.Current = dogs;
        var window = ChatWindow.Unseen(app);
        app.Client = window;
        window.ShowSplits();
        await cats.Loading;
        await dogs.Loading;
        var now = app.Clock.GetUtcNow();
        var line = new ChatLine(app.Wording) { Time = now, Sender = "ann", Text = "cats", Level = Levels.Public, Kind = LineKind.Message };
        cats.Add(line);
        var found = new FoundLine(t.Network.Config.Id, cats.Name, new StoredLine(now, line.Kind, line.Sender, line.Text));
        var load = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        cats.Loading = load.Task;
        List<ChatLine> went = [];
        window.Writing.Box.Text = "thought";
        var opening = window.GoToFoundAsync(found, went.Add);
        if (action == "typing")
        {
            window.Writing.Box.Text += "s";
        }
        else if (action == "leaving")
        {
            app.Current = t.Network.Server;
        }

        load.SetResult();
        await opening;
        if (action == "waiting")
        {
            Assert.Same(line, Assert.Single(went));
            Assert.Same(cats, app.Current);
        }
        else
        {
            Assert.Empty(went);
            Assert.Same(action == "typing" ? dogs : t.Network.Server, app.Current);
            Assert.NotNull(cats.Found);
            if (action == "typing")
            {
                Assert.Equal("thoughts", window.Writing.Box.Text);
            }
        }
    });
}
