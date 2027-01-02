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
using System.Windows.Threading;
using AppleCat.Core;

namespace AppleCat.Tests;

public partial class DescribedTests
{
    private static (MessageList List, Conversation Where) ManyLines()
    {
        var app = WindowThread.Make(new NetworkConfig { Name = "Net", ConnectAtStart = false, Channels = [new() { Name = "#cats" }] }).App;
        var cats = app.Networks[0].Find("#cats")!;
        var list = new MessageList { Preferences = app.Preferences };
        for (var i = 0; i < 80; i++)
        {
            cats.Lines.Add(new(app.Wording) { Time = DateTimeOffset.UnixEpoch, Kind = LineKind.Message, Level = Levels.Public, Sender = "ann", Text = $"line {i}" });
        }

        list.Show(cats);
        return (list, cats);
    }

    private static void Settle(FrameworkElement list)
    {
        list.UpdateLayout();
        list.Dispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
    }

    [Fact]
    public Task A_last_message_higher_than_the_list_is_followed_to_its_bottom() => windows.Run(() =>
    {
        var (list, cats) = ManyLines();
        using var source = Unseen(list, 430, 290);
        Settle(list);
        cats.Lines.Add(new(cats.Network.App.Wording) { Time = DateTimeOffset.UnixEpoch, Kind = LineKind.Message, Level = Levels.Public, Sender = "ann", Text = string.Concat(Enumerable.Repeat("The cat sat on the mat. ", 200)) });
        Settle(list);
        var scroll = list.Scroller!;
        var last = Assert.IsType<MessageRow>(list.ItemContainerGenerator.ContainerFromItem(cats.Lines[^1]));
        Assert.True(last.ActualHeight > list.ActualHeight);
        Assert.InRange(last.TranslatePoint(new Point(0, last.ActualHeight), scroll).Y, scroll.ActualHeight - 3, scroll.ActualHeight + 1);
        Assert.True(list.IsFollowing);
        Assert.False(list.IsFarBack);
    });

    [Fact]
    public Task What_is_added_to_the_last_message_comes_into_view() => windows.Run(() =>
    {
        var (list, cats) = ManyLines();
        using var source = Unseen(list, 430, 290);
        Settle(list);
        var scroll = list.Scroller!;
        var last = Assert.IsType<MessageRow>(list.ItemContainerGenerator.ContainerFromItem(cats.Lines[^1]));
        var before = last.ActualHeight;
        cats.Lines[^1].Preview = new("https://example.org/cats", "Cats that sit on mats");
        Settle(list);
        Settle(list);
        Assert.True(last.ActualHeight > before);
        Assert.InRange(last.TranslatePoint(new Point(0, last.ActualHeight), scroll).Y, scroll.ActualHeight - 3, scroll.ActualHeight + 1);

        // Someone who reads further up stays there.
        list.Step(-20);
        Settle(list);
        var at = scroll.VerticalOffset;
        cats.Lines[^1].Preview = new("https://example.org/cats", "Cats that sit on mats. " + new string('x', 300));
        Settle(list);
        Assert.Equal(at, scroll.VerticalOffset);
    });

    [Fact]
    public Task A_row_from_the_end_still_counts_as_there_but_three_do_not() => windows.Run(() =>
    {
        var (list, cats) = ManyLines();
        using var source = Unseen(list, 430, 290);
        Settle(list);
        var scroll = list.Scroller!;
        var height = Assert.IsType<MessageRow>(list.ItemContainerGenerator.ContainerFromItem(cats.Lines[^1])).ActualHeight;
        foreach (var (rows, follows) in new[] { (1, true), (3, false), (1, true) })
        {
            scroll.ScrollToVerticalOffset(scroll.ScrollableHeight - (rows * height));
            Settle(list);
            Assert.Equal(follows, list.IsFollowing);
        }

        list.GoToEnd();
        Settle(list);
        list.Step(-20);
        Assert.False(list.IsFollowing);
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task A_page_moves_by_its_height_or_by_half_of_it(bool half) => windows.Run(() =>
    {
        var (list, cats) = ManyLines();
        using var source = Unseen(list, 430, 290);
        Settle(list);
        list.Preferences.ScrollsHalfPages = half;
        var scroll = list.Scroller!;
        var row = Assert.IsType<MessageRow>(list.ItemContainerGenerator.ContainerFromItem(cats.Lines[^1]));
        var height = row.ActualHeight;
        var before = scroll.VerticalOffset;
        list.Page(-1);
        Settle(list);
        var distance = scroll.ActualHeight / (half ? 2 : 1);
        Assert.InRange(before - scroll.VerticalOffset, distance - 3, distance + 1);
        if (half)
        {
            list.GoToEnd();
            Settle(list);
            list.SelectedIndex = cats.Lines.Count - 1;
            var visible = (int)Math.Round(scroll.ActualHeight / height);
            var up = new KeyEventArgs(new Held(), source, 0, Key.PageUp) { RoutedEvent = Keyboard.PreviewKeyDownEvent };
            list.RaiseEvent(up);
            Settle(list);
            Assert.True(up.Handled);
            Assert.Equal(cats.Lines.Count - 1 - (visible / 2), list.SelectedIndex);
        }
    });

    [Fact]
    public Task Older_lines_leave_the_top_line_at_the_same_place() => windows.Run(() =>
    {
        var (list, cats) = ManyLines();
        using var source = Unseen(list, 430, 290);
        Settle(list);
        var scroll = list.Scroller!;
        scroll.ScrollToVerticalOffset(57);
        Settle(list);
        var first = Shown<MessageRow>(list).Where(r => r.TranslatePoint(new Point(0, r.ActualHeight), scroll).Y > 0).MinBy(r => r.TranslatePoint(default, scroll).Y)!;
        var line = Assert.IsType<ChatLine>(first.Item);
        var before = first.TranslatePoint(default, scroll).Y;
        var top = list.RememberTop();
        for (var i = 0; i < 24; i++)
        {
            cats.Lines.Insert(0, new(cats.Network.App.Wording) { Time = DateTimeOffset.UnixEpoch, Kind = LineKind.Message, Level = Levels.Public, Sender = "bob", Text = i % 2 == 0 ? "hello" : new string('a', 190) });
        }

        list.StayAt(line, 24, top);
        Settle(list);
        var same = Assert.IsType<MessageRow>(list.ItemContainerGenerator.ContainerFromItem(line));
        Assert.InRange(same.TranslatePoint(default, scroll).Y, before - 1, before + 1);
    });

    /// <summary>Up at the first line, again and again: older lines come in, and the keys go on from the same row.</summary>
    [Theory]
    [InlineData(0, false)]
    [InlineData(12, false)]
    [InlineData(0, true)]
    [InlineData(12, true)]
    public Task Going_up_through_the_history_keeps_the_row_and_does_not_make_all_the_others(int before, bool hasDay) => windows.Run(() =>
    {
        var (list, cats) = ManyLines();
        if (hasDay)
        {
            // The day stays the first line, and the older ones of that day come in below it.
            cats.Lines.Insert(0, new(cats.Network.App.Wording) { Time = DateTimeOffset.UnixEpoch, Kind = LineKind.Day, Level = Levels.None, Text = "Thursday" });
        }

        using var source = Unseen(list, 430, 290);
        Settle(list);
        for (var round = 0; round < 4; round++)
        {
            var line = cats.Lines[hasDay ? 1 : 0];
            list.FocusRow(cats.Lines[0]);
            Settle(list);
            Assert.True(list.IsKeyboardFocusWithin);
            var top = list.RememberTop();
            for (var i = 0; i < 220; i++)
            {
                cats.Lines.Insert(hasDay ? 1 : 0, new(cats.Network.App.Wording) { Time = DateTimeOffset.UnixEpoch, Kind = LineKind.Message, Level = Levels.Public, Sender = "bob", Text = i % 3 == 0 ? new string('a', 190 * (1 + (i % 4))) : $"old {round} {i}" });
                if (i == before)
                {
                    Settle(list);
                }
            }

            list.StayAt(line, 220, top);
            Assert.Same(line, (Keyboard.FocusedElement as MessageRow)?.Item);
            Settle(list);
            Assert.Same(line, (Keyboard.FocusedElement as MessageRow)?.Item);

            foreach (var (key, step) in new[] { (Key.Down, 1), (Key.Up, -1), (Key.Up, -1) })
            {
                var at = list.SelectedIndex;
                var layouts = 0;
                void Count(object? sender, EventArgs e) => layouts++;
                list.LayoutUpdated += Count;
                ((UIElement)Keyboard.FocusedElement).RaiseEvent(new KeyEventArgs(new Held(), source, 0, key) { RoutedEvent = Keyboard.KeyDownEvent });
                Settle(list);
                list.LayoutUpdated -= Count;
                Assert.Equal(at + step, list.SelectedIndex);

                // A line higher than the list takes some steps. A way through hundreds of lines would take thousands.
                Assert.InRange(layouts, 0, 60);
            }
        }
    });

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public Task Wheel_steps_are_lines_of_the_current_size(int zoom) => windows.Run(() =>
    {
        var (list, _) = ManyLines();
        list.FontSize = 13 * zoom;
        using var source = Unseen(list, 900, 480);
        Settle(list);
        var scroll = list.Scroller!;
        var before = scroll.VerticalOffset;
        var move = new MouseWheelEventArgs(Mouse.PrimaryDevice, 0, 120) { RoutedEvent = UIElement.PreviewMouseWheelEvent };
        list.RaiseEvent(move);
        Settle(list);
        Assert.True(move.Handled);
        var lines = SystemParameters.WheelScrollLines;
        var distance = lines < 0 ? scroll.ViewportHeight : lines * list.FontSize * list.FontFamily.LineSpacing;
        Assert.InRange(before - scroll.VerticalOffset, Math.Min(before, distance) - 1, distance + 1);
    });

    [Fact]
    public Task Dragging_a_buffer_scrolls_both_lists() => windows.Run(() =>
    {
        var app = WindowThread.Make().App;
        for (var i = 0; i < 40; i++)
        {
            app.Networks[0].Open($"#cats{i}", ConversationKind.Channel);
        }

        void CheckEdge<T>(T on, bool across)
            where T : ItemsControl, IConversationPlaces
        {
            using var source = Unseen(on, 450, 250);
            Settle(on);
            var drag = new ConversationDrag<T>(on, app, across);
            var scroll = Shown<ScrollViewer>(on).First();
            scroll.ScrollToHome();
            Settle(on);
            drag.Press(app.Networks[0].Find("#cats0")!, new Point(35, 30));
            try
            {
                Assert.True(drag.MoveTo(new Point(on.ActualWidth - 3, on.ActualHeight - 3)));
                double Offset() => across ? scroll.HorizontalOffset : scroll.VerticalOffset;
                PassUntil(() => Offset() > 0);
                Assert.True(Offset() >= 23);
            }
            finally
            {
                drag.Cancel();
            }
        }

        CheckEdge(new ConversationTree(app), false);
        var tabs = new ConversationTabs(app);
        CheckEdge(tabs, true);
        tabs.Release();
    });

    [Fact]
    public Task Answering_a_delayed_send_keeps_the_message_read_in_the_meantime() => windows.Run(async () =>
    {
        var (_, cats) = ManyLines();
        var app = cats.Network.App;
        app.Current = cats;
        var window = WindowOf(app);
        var list = window.Split.Active.Messages;
        var content = (FrameworkElement)window.Content!;
        window.Content = null;
        using var source = Unseen(content, 1200, 600);
        Settle(content);
        var sent = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task SendAsync()
        {
            list.Answering();
            await sent.Task;
            list.Answered();
        }

        var send = SendAsync();
        var line = cats.Lines[^4];
        list.SelectedItem = line;
        var row = Assert.IsType<MessageRow>(list.ItemContainerGenerator.ContainerFromItem(line));
        row.RaiseEvent(new KeyboardFocusChangedEventArgs(new Held(), 0, null, row) { RoutedEvent = Keyboard.GotKeyboardFocusEvent });
        Assert.Same(line, list.Selected);
        sent.SetResult();
        await send;
        Settle(list);
        Assert.Same(line, list.Selected);
        Assert.Same(line, list.SelectedItem);
        Assert.True(((IClientActions)window).Actions.Single(a => a.Name == "reply").Run());
        Settle(content);
        Assert.Same(line, cats.ReplyingTo);
    });

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static WeakReference ReadAndClose(MessageList list, ChatNetwork network)
    {
        var chat = network.OpenChat("ann");
        for (var i = 0; i < 8; i++)
        {
            chat.Lines.Add(new(network.App.Wording) { Time = DateTimeOffset.UnixEpoch, Kind = LineKind.Message, Sender = "ann", Text = $"line {i}" });
        }

        list.Show(chat);
        list.GoTo(chat.Lines[1]);
        list.Show(network.Server);
        var closed = network.CloseAsync(chat, isByUser: false);
        Assert.True(closed.IsCompletedSuccessfully);
        Assert.True(chat.IsClosed);
        return new WeakReference(chat);
    }

    [Fact]
    public Task Reading_back_does_not_keep_a_closed_chat_alive() => windows.Run(() =>
    {
        var app = WindowThread.Make().App;
        var list = new MessageList();
        using var source = Unseen(list, 430, 220);
        var weak = ReadAndClose(list, app.Networks[0]);
        // What was started for it can still be at work for a moment on a busy computer.
        for (var i = 0; i < 100 && weak.IsAlive; i++)
        {
            Settle(list);
            GC.Collect();
            GC.WaitForPendingFinalizers();
            Thread.Sleep(20);
        }

        Assert.False(weak.IsAlive);
        GC.KeepAlive(list);
        GC.KeepAlive(app);
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task The_buttons_are_in_front_of_the_messages_and_their_marks(bool marks) => windows.Run(() =>
    {
        var app = WindowThread.Make().App;
        app.Preferences.ShowsScrollMarks = marks;
        var cats = app.Networks[0].Open("#cats", ConversationKind.Channel);
        var line = new ChatLine(app.Wording) { Kind = LineKind.Message, Sender = "ann", Text = "hello", Time = DateTimeOffset.UnixEpoch };
        cats.Add(line);
        app.Current = cats;
        void CheckBar(MessageList list, MessageButtonBar buttons)
        {
            Settle(list);
            var beside = Assert.IsType<DockPanel>(list.Parent);
            var around = Assert.IsType<Grid>(beside.Parent);
            Assert.Equal(around.Children.IndexOf(beside) + 1, around.Children.IndexOf(buttons));
            var row = Assert.IsType<MessageRow>(list.ItemContainerGenerator.ContainerFromItem(line));
            buttons.Point(row);
            around.UpdateLayout();
            Assert.Same(line, buttons.Line);
            Assert.True(buttons.IsVisible);
            buttons.Hide();
        }

        var list = new MessageList { Preferences = app.Preferences };
        var bar = new MessageButtonBar(list);
        var strip = new ScrollMarkBar(list);
        strip.Use(app.Preferences);
        var around = new Grid { Children = { strip.Beside() } };
        bar.Follow(around, l => MessageButtons.For(cats, l));
        list.Show(cats);
        using (Unseen(around, 900, 500))
        {
            CheckBar(list, bar);
        }

        var window = WindowOf(app);
        var content = (FrameworkElement)window.Content!;
        window.Content = null;
        using (Unseen(content, 1400, 900))
        {
            var pane = window.Split.Active;
            CheckBar(pane.Messages, Assert.IsType<MessageButtonBar>(pane.OnMessage));
        }
    });
}
