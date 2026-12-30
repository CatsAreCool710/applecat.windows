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
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using AppleCat.Core;

namespace AppleCat.Tests;

public partial class DescribedTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task The_unread_filter_only_hides_rows_in_the_tree(bool quiet) => windows.Run(async () =>
    {
        var app = WindowThread.Make().App;
        app.IsActive = false;
        var network = app.Networks[0];
        var cats = network.Open("#cats", ConversationKind.Channel);
        app.Current = cats;
        app.Preferences.ConversationTabs = TabPlace.Top;
        app.Preferences.TreeFilter = quiet ? TreeFilter.Unread : TreeFilter.All;
        var closed = false;
        var main = ChatWindow.Unseen(app, own => own.Closed += (_, _) => closed = true);
        main.ShowSplits();
        var tabs = LogicalTree((FrameworkElement)main.Content).OfType<ConversationTabs>().Single();
        var changes = 0;
        main.Around.Tree!.Changed += () => changes++;
        var dogs = network.Open("#dogs", ConversationKind.Channel);
        var added = changes;
        changes = 0;
        var onTabs = tabs.Items.Cast<ConversationTab>().Select(t => t.Conversation).ToList();
        Assert.True(app.ListOrder.Move(dogs, 0));
        var moved = changes;
        var after = tabs.Items.Cast<ConversationTab>().Select(t => t.Conversation).ToList();
        Assert.Equal([network.Server, dogs, cats], app.Conversations);
        main.ToggleOwnWindow(dogs);
        Settle(main.Split.Area);
        Assert.True(app.HasOwnWindow(dogs));
        changes = 0;
        await network.CloseAsync(dogs);
        Settle(main.Split.Area);
        Assert.True(closed);
        Assert.False(app.HasOwnWindow(dogs));
        Assert.DoesNotContain(tabs.Items.Cast<ConversationTab>(), t => t.Conversation == dogs);
        Assert.Equal([network.Server, cats, dogs], onTabs);
        Assert.Equal([network.Server, dogs, cats], after);
        Assert.Equal((1, 1, 1), (added, moved, changes));
    });

    [Fact]
    public Task Only_the_two_channels_are_children_of_the_network_for_a_screen_reader() => windows.Run(() =>
    {
        var app = WindowThread.Make().App;
        var network = app.Networks[0];
        network.Open("#cats", ConversationKind.Channel);
        network.Open("#dogs", ConversationKind.Channel);
        var tree = new ConversationTree(app);
        using var source = Unseen(tree, 360, 500);
        Settle(tree);
        var peer = UIElementAutomationPeer.CreatePeerForElement(tree);
        var top = Assert.Single(peer.GetChildren());
        Assert.NotNull(top.GetPattern(PatternInterface.ExpandCollapse));
        var children = top.GetChildren();
        Assert.Equal([AutomationControlType.TreeItem, AutomationControlType.TreeItem], children.Select(c => c.GetAutomationControlType()));
        Assert.All(children, child =>
        {
            Assert.Equal(AutomationControlType.TreeItem, child.GetAutomationControlType());
            Assert.Empty(child.GetChildren() ?? []);
        });
    });

    [Fact]
    public Task Channels_move_to_the_top_while_their_status_window_is_closed() => windows.Run(() =>
    {
        var app = WindowThread.Make().App;
        var network = app.Networks[0];
        var cats = network.Open("#cats", ConversationKind.Channel);
        var dogs = network.Open("#dogs", ConversationKind.Channel);
        app.Current = cats;
        var tree = new ConversationTree(app) { Shown = cats };
        using var source = Unseen(tree, 360, 500);
        Settle(tree);
        static Conversation[] RowsOf(ItemsControl of) => [.. of.Items.Cast<ConversationNode>().Select(n => n.Conversation)];
        var top = Assert.IsType<ConversationNode>(Assert.Single(tree.Items));
        Assert.Equal([cats, dogs], RowsOf(top));
        var node = (ConversationNode)top.Items[1]!;
        Assert.True(app.CloseStatus(network.Server));
        Assert.Equal([cats, dogs], RowsOf(tree));
        Assert.Same(node, tree.Items[1]);
        Assert.Same(cats, tree.Selected);

        app.OpenStatus(network);
        top = Assert.IsType<ConversationNode>(Assert.Single(tree.Items));
        Assert.Equal([cats, dogs], RowsOf(top));
        Assert.Same(node, top.Items[1]);

        // One for all networks is the first row, and has none below it.
        app.Preferences.UsesStatusWindow = true;
        app.LookAtList();
        Assert.Equal([app.StatusWindow!, cats, dogs], RowsOf(tree));
        Assert.Empty(((ConversationNode)tree.Items[0]!).Items);

        // Two in one buffer are one row after the others.
        Assert.True(app.Share(cats, dogs));
        Assert.Equal([app.StatusWindow!, cats.Buffer], RowsOf(tree));
        Assert.True(app.Release(dogs));
        Assert.Equal([app.StatusWindow!, cats, dogs], RowsOf(tree));
        app.Preferences.UsesStatusWindow = false;
        app.LookAtList();
        Assert.Equal([network.Server], RowsOf(tree));
    });

    [Fact]
    public Task Going_to_another_channel_in_a_folded_network_leaves_it_folded() => windows.Run(() =>
    {
        var app = WindowThread.Make().App;
        var network = app.Networks[0];
        var cats = network.Open("#cats", ConversationKind.Channel);
        var dogs = network.Open("#dogs", ConversationKind.Channel);
        var tree = new ConversationTree(app) { Shown = cats };
        using var source = Unseen(tree, 360, 500);
        Settle(tree);
        var top = Assert.IsType<ConversationNode>(Assert.Single(tree.Items));
        top.IsExpanded = false;
        tree.Shown = dogs;
        Settle(tree);
        Assert.False(top.IsExpanded);
        Assert.Same(network.Server, tree.Selected);
    });

    [Fact]
    public Task The_open_tab_says_so_while_looking_at_another_one() => windows.Run(() =>
    {
        var app = WindowThread.Make().App;
        var network = app.Networks[0];
        network.Open("#cats", ConversationKind.Channel);
        var dogs = network.Open("#dogs", ConversationKind.Channel);
        var tabs = new ConversationTabs(app) { Shown = network.Server };
        using var source = Unseen(tabs, 900, 100);
        Settle(tabs);
        var open = (ConversationTabRow)tabs.ItemContainerGenerator.ContainerFromIndex(0);
        Assert.Equal(network.Server.Spoken, NameOf(open));
        for (var i = 0; i < 2; i++)
        {
            WaitForKeys();
            tabs.RaiseEvent(new KeyEventArgs(new Held(), source, 0, Key.Right) { RoutedEvent = Keyboard.KeyDownEvent });
        }

        Assert.Same(dogs, tabs.SelectedConversation);
        Assert.Equal($"{network.Server.Spoken}, open", NameOf(open));
        tabs.SelectedIndex = 0;
        Assert.Equal(network.Server.Spoken, NameOf(open));
        tabs.Release();
    });

    [Fact]
    public Task Escape_during_a_drag_keeps_the_search_marks() => windows.Run(() =>
    {
        var app = WindowThread.Make().App;
        var cats = app.Networks[0].Open("#cats", ConversationKind.Channel);
        app.Current = cats;
        var window = WindowOf(app);
        var tree = window.Around.Tree!;
        Finding.Start(cats, "needle");
        Assert.NotNull(cats.Found);
        using var source = Unseen(new Border(), 50, 50);
        window.PreviewKeyDown += (_, e) => window.OnKeys(e, hasAlt: false);
        var drag = new ConversationDrag<ConversationTree>(tree, app, isAcross: false);
        try
        {
            drag.Press(cats, new Point(10, 10));
            Assert.True(drag.MoveTo(new Point(20, 80)));
            void Escape()
            {
                var key = new KeyEventArgs(new Held(), source, 0, Key.Escape) { RoutedEvent = Keyboard.PreviewKeyDownEvent };
                window.RaiseEvent(key);
                Assert.True(key.Handled);
            }

            Escape();
            Assert.False(drag.IsDragging);
            Assert.NotNull(cats.Found);
            Escape();
            Assert.Null(cats.Found);
        }
        finally
        {
            drag.Cancel();
        }
    });
}
