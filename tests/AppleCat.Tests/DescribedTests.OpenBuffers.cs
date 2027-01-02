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
using System.Windows.Input;
using AppleCat.Core;
using AppleCat.Irc.Protocol;
using AppleCat.Irc.Session;

namespace AppleCat.Tests;

public partial class DescribedTests
{
    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    public Task The_grid_is_there_before_the_main_window_and_the_other_windows(int count) => windows.Run(() =>
    {
        var app = WindowThread.Make().App;
        var network = app.Networks[0];
        var all = Enumerable.Range(0, count).Select(i => network.Open("#room" + i, ConversationKind.Channel)).ToArray();
        app.Current = all[0];
        app.Splits.Arrange(isGrid: true);
        foreach (var room in all.Skip(1))
        {
            Assert.Null(app.Splits.Open(room, isBelow: false));
        }

        Assert.True(app.Splits.IsGrid);
        ChatWindow? other = null;
        app.IsActive = false;
        var main = ChatWindow.Unseen(app, own => other = own);
        main.ShowSplits();
        Assert.True(main.Split.Area.IsGrid);
        Assert.Equal(count, main.Split.Panes.Count);
        var spare = network.OpenChat("ann");
        main.ToggleOwnWindow(spare);
        Assert.NotNull(other);
        Assert.False(other.Split.Area.IsGrid);
        Assert.Same(spare, Assert.Single(other.Split.Panes).Shown);
        Assert.True(app.HasOwnWindow(spare));
        other.Close();
        Assert.False(app.HasOwnWindow(spare));
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task A_window_that_cannot_open_gives_the_buffer_back(bool restored) => windows.Run(() =>
    {
        var app = WindowThread.Make().App;
        var network = app.Networks[0];
        var cats = network.Open("#cats", ConversationKind.Channel);
        app.Current = cats;
        var tried = 0;
        app.IsActive = false;
        var main = ChatWindow.Unseen(app, own =>
        {
            tried++;
            app.Client = own;
            throw new InvalidOperationException("Could not open");
        });
        main.ShowSplits();
        main.Split.Active.Box.Text = "half written";
        if (restored)
        {
            app.GiveOwnWindow(cats);
            network.OpenChat("ann");
            Settle(main.Split.Area);
        }
        else
        {
            main.ToggleOwnWindow(cats);
        }

        Assert.Equal(1, tried);
        Assert.False(app.HasOwnWindow(cats));
        Assert.Contains("#cats", app.Announcer.Last, StringComparison.Ordinal);
        app.Current = network.Server;
        app.Current = cats;
        Assert.Same(cats, main.Split.Active.Shown);
        Assert.Equal("half written", main.Split.Active.Box.Text);
        Assert.Same(main, app.Client);
    });

    [Fact]
    public Task The_other_split_stays_in_place_when_a_window_fails_to_open() => windows.Run(() =>
    {
        var app = WindowThread.Make().App;
        app.IsActive = false;
        var network = app.Networks[0];
        var cats = network.Open("#cats", ConversationKind.Channel);
        var dogs = network.Open("#dogs", ConversationKind.Channel);
        app.Current = cats;
        var main = ChatWindow.Unseen(app, _ => throw new InvalidOperationException("Could not open"));
        main.ShowSplits();
        app.Splits.Open(dogs, isBelow: true);
        main.ToggleOwnWindow(dogs);
        Assert.False(app.HasOwnWindow(dogs));
        Assert.Equal([cats, dogs], main.Split.Panes.Select(p => p.Shown));
        Assert.True(main.Split.Area.Now.IsBelow);
    });

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public Task The_menus_change_the_size_of_the_split(bool below, bool grid) => windows.Run(() =>
    {
        var app = WindowThread.Make().App;
        var network = app.Networks[0];
        var cats = network.Open("#cats", ConversationKind.Channel);
        app.Current = cats;
        var window = WindowOf(app);
        app.Splits.Open(network.OpenChat("ann"), below);
        if (grid)
        {
            app.Splits.Open(network.OpenChat("bea"), below);
            app.Splits.Arrange(true);
        }

        app.Current = cats;
        var split = app.Splits.Of(cats)!;
        var menu = window.MenusFor(cats, new ChatLine(app.Wording) { Time = app.Clock.GetUtcNow(), Kind = LineKind.Message, Text = "hi" }, "ann").First(m => m.Name == "Buffer list").Items;
        var entries = menu.OfType<MenuItem>().Single(i => (string)i.Header == "S_plits").Items.OfType<MenuItem>();
        MenuItem Choice(string title) => Assert.Single(entries, i => ((string)i.Header).Replace("_", "", StringComparison.Ordinal) == title);
        void Pick(string title) => Choice(title).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        var before = app.Splits.PercentOf(split);
        Pick(below ? "Higher" : "Wider");
        Assert.True(app.Splits.PercentOf(split) > before);
        Assert.Contains($"{app.Splits.PercentOf(split)}%", app.Announcer.Last, StringComparison.Ordinal);
        if (grid)
        {
            Pick("Higher");
            Assert.True(app.Splits.FirstRow > 50);
        }

        Pick("Same size");
        Assert.Equal(50, app.Splits.PercentOf(split));
        Assert.Equal(50, app.Splits.FirstRow);
        var top = LogicalTree((FrameworkElement)window.Content).OfType<MenuItem>().Single(i => i.Header is "_View");
        top.RaiseEvent(new RoutedEventArgs(MenuItem.SubmenuOpenedEvent, top));
        var view = Assert.Single(top.Items.OfType<MenuItem>(), i => i.Header is "S_plits");
        var less = Assert.Single(view.Items.OfType<MenuItem>(), i => ((string)i.Header).Replace("_", "", StringComparison.Ordinal) == (below ? "Lower" : "Narrower"));
        Assert.True(less.IsEnabled);
        less.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Assert.True(app.Splits.PercentOf(split) < 50);

        Assert.Null(((IClientActions)window).Bind("split_equal", "Ctrl+Shift+F12"));
        using var source = Unseen(new Border(), 50, 50);
        var key = new KeyEventArgs(new Held(Key.LeftCtrl, Key.LeftShift), source, 0, Key.F12) { RoutedEvent = Keyboard.PreviewKeyDownEvent };
        window.OnKeys(key, hasAlt: false);
        Assert.True(key.Handled);
        Assert.Equal(50, app.Splits.PercentOf(split));
    });

    [Fact]
    public Task Fitting_both_lists_says_both_widths_once_and_changes_the_other_window() => windows.Run(() =>
    {
        var app = WindowThread.Make().App;
        var cats = app.Networks[0].Open("#cats", ConversationKind.Channel);
        app.Current = cats;
        var first = WindowOf(app);
        var second = WindowOf(app);
        var content = (FrameworkElement)second.Content;
        second.Content = null;
        using var source = Unseen(content, 1200, 700);
        var answers = new List<string>();
        app.Announcer.Answered += answers.Add;
        Assert.True(((IClientActions)first).Actions.Single(a => a.Name == "fit_lists").Run());
        Settle(content);
        var p = app.Preferences;
        Assert.Equal($"List of buffers {p.TreeWidth}, nick list {p.NickListWidth}", Assert.Single(answers));
        Assert.Equal(p.TreeWidth, second.Around.Tree!.ActualWidth);
        Assert.Equal(p.NickListWidth, second.Around.People.ActualWidth);
    });

    [Fact]
    public Task Alt_and_the_number_of_an_open_buffer_with_two_channels_says_its_name() => windows.Run(() =>
    {
        var app = WindowThread.Make().App;
        var network = app.Networks[0];
        var made = app.AddWindow("pets", Levels.None)!;
        app.Hold(made, network.Open("#cats", ConversationKind.Channel));
        app.Hold(made, network.Open("#dogs", ConversationKind.Channel));
        app.Current = made;
        var window = WindowOf(app);
        var number = app.Numbered.ToList().IndexOf(made) + 1;
        Assert.InRange(number, 1, 9);
        using var source = Unseen(new Border(), 50, 50);
        var key = new KeyEventArgs(new Held(Key.LeftAlt), source, 0, Key.D0 + number) { RoutedEvent = Keyboard.KeyDownEvent };
        window.OnKeys(key, hasAlt: true);
        Assert.True(key.Handled);
        Assert.Equal(made.Spoken, app.Announcer.Last);
    });

    [Fact]
    public Task Older_messages_can_be_loading_in_more_than_one_split() => windows.Run(async () =>
    {
        var app = WindowThread.Make().App;
        var network = app.Networks[0];
        var cats = network.Open("#cats", ConversationKind.Channel);
        app.Current = cats;
        var window = WindowOf(app);
        var dogs = network.Open("#dogs", ConversationKind.Channel);
        app.Splits.Open(dogs, false);
        var pending = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var asked = new List<Conversation>();
        Task<int> Read(ChatApp _, Conversation where, bool says)
        {
            asked.Add(where);
            return where == dogs ? pending.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken) : Task.FromResult(0);
        }

        var first = window.LoadOlderAsync(true, Read);
        try
        {
            await window.LoadOlderAsync(false, Read);
            app.Current = cats;
            await window.LoadOlderAsync(true, Read);
            app.Current = dogs;
            await window.LoadOlderAsync(true, Read);
            Assert.Equal([dogs, cats], asked);
            Assert.Equal("Still loading", app.Announcer.Last);
        }
        finally
        {
            pending.SetResult(0);
            await first;
        }
    });

    [Fact]
    public Task A_changed_buffer_keeps_a_network_that_is_not_connected() => windows.Run(() =>
    {
        var app = WindowThread.Make(new NetworkConfig { Name = "Net", ConnectAtStart = false }).App;
        var made = app.AddWindow("pets", Levels.Joins)!;
        app.BindWindow(made, app.Networks[0]);
        Assert.False(app.Networks[0].IsShown);
        var dialog = new OwnBufferWindow(null!, app, made);
        try
        {
            Assert.Equal("Net", Assert.Single(LogicalTree(dialog).OfType<ComboBox>(), b => b.Items.Contains("Every network")).SelectedItem);
        }
        finally
        {
            dialog.Close();
        }
    });

    [Fact]
    public Task Who_was_taken_for_a_spammer_can_be_cleared() => windows.Run(() =>
    {
        var app = WindowThread.Make().App;
        app.Preferences.GuardsSpam = true;
        var network = app.Networks[0];
        network.Open("#cats", ConversationKind.Channel);
        void Say(string nick, string text)
        {
            for (var i = 0; i < 3; i++)
            {
                network.Handle(new MessageEvent { Sender = new IrcSource(nick, "u", "h"), Conversation = "#cats", Text = text, Kind = MessageKind.Message, Time = app.Clock.GetUtcNow() });
            }
        }

        Say("ann", "please look at my lovely cats");
        var window = new SpamWindow(null, app);
        try
        {
            var list = LogicalTree(window).OfType<RowList>().Single();
            Assert.Contains(", ann in #cats: please look at my lovely cats. Written 3 times", Assert.Single(list.Rows<object>()).ToString(), StringComparison.Ordinal);
            list.SelectedIndex = 0;
            Say("bob", "buy buy buy buy");
            window.Refill();
            Assert.Equal(2, list.Items.Count);
            Assert.Contains("ann", list.SelectedItem!.ToString(), StringComparison.Ordinal);
            ButtonOf(window, "It wasn't spam").RaiseEvent(new(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Assert.Equal("ann is known now", app.Announcer.Last);
            Assert.Contains("bob", Assert.Single(list.Rows<object>()).ToString(), StringComparison.Ordinal);
            ButtonOf(window, "Clear the list").RaiseEvent(new(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Assert.Empty(network.Spam.Caught);
            Assert.False(ButtonOf(window, "It wasn't spam").IsEnabled);
        }
        finally
        {
            window.Close();
        }
    });

    [Fact]
    public Task A_new_buffer_leaves_out_a_channel_that_closed_after_it_was_chosen() => windows.Run(async () =>
    {
        var app = WindowThread.Make().App;
        var network = app.Networks[0];
        var cats = network.Open("#cats", ConversationKind.Channel);
        var dialog = new OwnBufferWindow(null!, app, null, cats);
        try
        {
            await network.CloseAsync(cats);
            var other = network.Open("#cats", ConversationKind.Channel);
            var made = app.AddWindow("pets", Levels.None)!;
            dialog.UseChosen(made);
            Assert.Empty(made.Parts);
            Assert.False(cats.IsPart || other.IsPart);
        }
        finally
        {
            dialog.Close();
        }
    });
}
