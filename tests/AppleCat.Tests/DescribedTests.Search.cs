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
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using AppleCat.Core;
using AppleCat.Core.Tests;
using Xunit;

namespace AppleCat.Tests;

public partial class DescribedTests
{
    [Theory]
    [InlineData("words")]
    [InlineData("nick")]
    [InlineData("neither")]
    public Task A_search_keeps_its_words_and_leaves_you_typing(string changed) => windows.Run(async () =>
    {
        var t = WindowThread.Make();
        var room = t.Network.Open("#cats", ConversationKind.Channel);
        var waiting = new TaskCompletionSource<ImmutableArray<FoundLine>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var search = new SearchWindow(null!, t.App, room, "nap");
        try
        {
            var fields = LogicalTree(search).OfType<TextBox>().ToList();
            var list = Assert.Single(LogicalTree(search).OfType<RowList>());
            var looking = search.SearchAsync(() => true, waiting.Task);
            Assert.False(looking.IsCompleted);
            if (changed == "words")
            {
                fields[0].Text = "treats";
            }
            else if (changed == "nick")
            {
                fields[1].Text = "bob";
            }

            waiting.SetResult([new(t.Network.Config.Id, "#cats", new(t.App.Clock.GetUtcNow(), LineKind.Message, "ann", "a nap"))]);
            await looking;
            var hit = Assert.IsType<Hit>(Assert.Single(list.Items.Cast<object>()));
            Assert.Equal("a nap", hit.Found.Line.Text);
            Assert.Equal("nap", search.Words);
            Assert.Equal(changed == "neither" ? 0 : -1, list.SelectedIndex);
            fields[0].Text = "one more change";
            Assert.Equal("nap", search.Words);
        }
        finally
        {
            search.Close();
        }
    });

    [Fact]
    public Task Refreshing_the_list_of_channels_takes_the_old_choice_away() => windows.Run(async () =>
    {
        using var server = new ScriptedServer();
        await using var t = new TestApp(server.Config()) { Server = server };
        await t.Network.ConnectAsync();
        await server.Accept();
        await t.Until(() => t.Network.ConnectedFor is not null, "connected");
        var window = new ChannelListWindow(null!, t.App, t.Network);
        try
        {
            var refresh = ButtonOf(window, "Refresh");
            var list = Assert.Single(LogicalTree(window).OfType<RowList>());
            refresh.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await server.Expect("LIST");
            await server.Send(":s 322 me #cats 8 :naps", ":s 323 me :Done");
            await t.Until(() => list.Items.Count == 1, "first list");
            list.SelectedIndex = 0;
            refresh.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await server.Expect("LIST");
            var filter = LogicalTree(window).OfType<TextBox>().First();
            filter.Text = "dogs";
            ButtonOf(window, "Join").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.DoesNotContain(await server.Rest(t), line => line.StartsWith("JOIN ", StringComparison.Ordinal));
            Assert.Empty(list.Items);
            Assert.Equal("No channel selected", t.App.Announcer.Last);
            await server.Send(":s 322 me #cats 8 :naps", ":s 322 me #dogs 4 :walks", ":s 323 me :Done");
            await t.Until(() => list.Items.Count == 1, "new list");
            Assert.Contains("#dogs", list.Items[0].ToString(), StringComparison.Ordinal);
        }
        finally
        {
            window.Close();
        }
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task A_late_list_of_links_cannot_replace_the_last_choice(bool closed) => windows.Run(async () =>
    {
        var t = WindowThread.Make();
        var room = t.Network.Open("#cats", ConversationKind.Channel);
        var first = new TaskCompletionSource<ImmutableArray<FoundLink>>();
        var second = new TaskCompletionSource<ImmutableArray<FoundLink>>();
        var window = new FoundWindow(null, t.App, room, isLinks: true)
        {
            ReadLinks = where => where is null ? first.Task : second.Task,
        };
        try
        {
            var list = Assert.Single(LogicalTree(window).OfType<RowList>());
            var scope = Assert.Single(LogicalTree(window).OfType<ComboBox>());
            var found = new FoundLine(t.Network.Config.Id, "#cats", new(t.App.Clock.GetUtcNow(), LineKind.Message, "ann", "about these"));
            scope.SelectedIndex = 1;
            scope.SelectedIndex = 0;
            second.SetResult([new(found, "https://example.org/cat")]);
            await t.Until(() => list.Items.Count == 1, "new links");
            if (closed)
            {
                window.Close();
            }

            t.Listener.Take();
            first.SetResult([new(found, "https://example.org/dog"), new(found, "https://example.org/bird")]);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Empty(t.Listener.Take());
            Assert.Contains("/cat", Assert.Single(list.Items.Cast<object>()).ToString(), StringComparison.Ordinal);
        }
        finally
        {
            if (!closed)
            {
                window.Close();
            }
        }
    });
}
