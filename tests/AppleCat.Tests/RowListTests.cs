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

using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using AppleCat.Core;

namespace AppleCat.Tests;

[Collection(nameof(WindowThread))]
public sealed class RowListTests(WindowThread windows)
{
    private sealed class Entry(double height) : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        public double Height { get; private set; } = height;

        public void Grow()
        {
            Height += 19.2;
            PropertyChanged?.Invoke(this, new(nameof(Height)));
        }
    }

    private sealed class SizedRow : Row
    {
        protected override UIElement Draw(object item)
        {
            // As with a message, what is in the row makes its height. With one of its own, the list never goes round in circles.
            (MinHeight, Padding, BorderThickness) = (0, default, default);
            return new Border { Height = ((Entry)item).Height };
        }
    }

    public sealed class CountedPanel : VirtualizingStackPanel
    {
        public int Count { get; set; }

        protected override Size MeasureOverride(Size constraint)
        {
            if (++Count > 3000)
            {
                throw new InvalidOperationException("The same rows have been laid out more than 3000 times");
            }

            return base.MeasureOverride(constraint);
        }
    }

    private static T? Find<T>(DependencyObject root)
        where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if ((child as T ?? Find<T>(child)) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    [Fact]
    public Task Windows_of_tests_are_where_no_screen_reader_listens() => windows.Run(() => Assert.True(windows.HasOwnDesktop));

    [Fact]
    public Task An_empty_list_shows_and_tells_why() => windows.Run(() =>
    {
        var list = new RowList("Timers") { Width = 300, Height = 200, Empty = "No timers running" };
        using var source = new HwndSource(new HwndSourceParameters("Rows", 500, 900) { ParentWindow = -3, WindowStyle = 0 }) { RootVisual = list };
        var peer = System.Windows.Automation.Peers.UIElementAutomationPeer.CreatePeerForElement(list);
        TextBlock? Shown()
        {
            list.UpdateLayout();
            return VisualTreeHelper.GetChild(list, VisualTreeHelper.GetChildrenCount(list) - 1) as TextBlock is { IsVisible: true } text ? text : null;
        }

        Assert.Equal("No timers running", Shown()?.Text);
        Assert.InRange(Shown()!.TranslatePoint(new Point(0, 0), list).Y, 60, 130);
        Assert.Equal("Timers: No timers running", peer.GetName());

        // The text is told with the name, and not as a part of its own.
        Assert.Empty(peer.GetChildren() ?? []);

        list.Refill(["one"], r => r);
        Assert.Null(Shown());
        Assert.Equal("Timers", peer.GetName());

        list.Refill(Array.Empty<string>(), r => r);
        list.Empty = "None left";
        Assert.Equal("None left", Shown()?.Text);
        Assert.Equal("Timers: None left", peer.GetName());
    });

    [Fact]
    public Task A_list_never_scrolls_by_whole_items_of_different_heights() => windows.Run(() =>
    {
        var list = new RowList("Rows");
        Assert.Equal(ScrollUnit.Pixel, VirtualizingPanel.GetScrollUnit(list));
        Assert.True(VirtualizingPanel.GetIsVirtualizing(list));
        Assert.True(ScrollViewer.GetCanContentScroll(list));
    });

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(9)]
    public Task The_end_of_a_list_settles_after_the_rows_have_been_measured(int group) => windows.Run(() =>
    {
        var random = new Random(413 + group);
        double[] heights = [24, 24, 24, 24, 43.2, 43.2, 62.4, 80, 99.2, 176];
        double[] last = [43.2, 43.2, 80, 24, 43.2, 24, 24, 24, 24, 24, 24];
        Entry Next() => new(heights[random.Next(heights.Length)]);
        for (var trial = 0; trial < 20; trial++)
        {
            var fixedEnd = trial % 2 == 0;
            var list = new RowList("Rows", () => new SizedRow())
            {
                Width = 436.8,
                Height = fixedEnd ? 292 : random.Next(100, 501),
                ItemsPanel = new ItemsPanelTemplate(new FrameworkElementFactory(typeof(CountedPanel))),
            };
            for (var row = 0; row < 60; row++)
            {
                list.Items.Add(fixedEnd && row >= 60 - last.Length ? new Entry(last[row - (60 - last.Length)]) : Next());
            }

            using var source = new HwndSource(new HwndSourceParameters("Rows", 500, 900) { ParentWindow = -3, WindowStyle = 0 }) { RootVisual = list };
            void Layout()
            {
                list.Measure(new Size(list.Width, list.Height));
                list.Arrange(new Rect(0, 0, list.Width, list.Height));
                list.UpdateLayout();
                Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
            }

            Layout();
            var scroller = Assert.IsType<ScrollViewer>(Find<ScrollViewer>(list));
            var panel = Assert.IsType<CountedPanel>(Find<CountedPanel>(list));
            list.ScrollIntoView(list.Items[^1]);
            Layout();
            for (var step = 0; step < 14; step++)
            {
                panel.Count = 0;
                switch (random.Next(9))
                {
                    case 0:
                        list.ScrollIntoView(list.Items[^1]);
                        break;
                    case 1:
                        scroller.ScrollToEnd();
                        break;
                    case 2:
                        scroller.LineUp();
                        break;
                    case 3:
                        scroller.PageUp();
                        break;
                    case 4:
                        list.Items.Add(Next());
                        list.ScrollIntoView(list.Items[^1]);
                        break;
                    case 5:
                        list.Items.RemoveAt(0);
                        break;
                    case 6:
                        list.Height += list.Height > 125 && random.Next(2) == 0 ? -19.2 : 19.2;
                        break;
                    case 7:
                        list.Items[^(1 + random.Next(8))] = Next();
                        break;
                    case 8:
                        ((Entry)list.Items[^(1 + random.Next(8))]).Grow();
                        break;
                }

                Layout();
                Assert.True(panel.Count < 100, $"List {trial}, step {step} took {panel.Count} measures");
            }
        }
    });

    [Theory]
    [InlineData(1000)]
    [InlineData(6000)]
    public Task Many_lines_at_once_scroll_once(int count) => windows.Run(() =>
    {
        var app = WindowThread.Make(new NetworkConfig { Name = "Net", ConnectAtStart = false }).App;
        var log = new RawWindow(null!, app);
        try
        {
            var content = (FrameworkElement)log.Content;
            log.Content = null;
            using var source = new HwndSource(new HwndSourceParameters("Rows", 440, 290) { ParentWindow = -3, WindowStyle = 0 }) { RootVisual = content };
            content.Measure(new Size(440, 290));
            content.Arrange(new Rect(0, 0, 440, 290));
            content.UpdateLayout();

            // Only now has the dialog's scroll viewer put the list on screen.
            var list = Assert.IsType<RecentLines>(Find<RowList>(content));
            list.ItemsPanel = new ItemsPanelTemplate(new FrameworkElementFactory(typeof(CountedPanel)));
            content.UpdateLayout();
            var panel = Assert.IsType<CountedPanel>(Find<CountedPanel>(list));
            panel.Count = 0;
            var scrolls = 0;
            list.RequestBringIntoView += (_, _) => scrolls++;
            for (var i = 0; i < count; i++)
            {
                app.TellRaw(app.Networks[0], new($"{i} {new string('x', i % 151)}", IsFromServer: true));
            }

            Assert.Equal(0, panel.Count);
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
            Assert.InRange(list.Items.Count, Math.Min(count, 4500), Math.Min(count, 5000));
            Assert.Contains($"{count - 1} ", list.Items[^1].ToString(), StringComparison.Ordinal);
            Assert.InRange(scrolls, 0, 1);
            Assert.InRange(panel.Count, 1, 50);
            var scroller = Assert.IsType<ScrollViewer>(Find<ScrollViewer>(list));
            Assert.InRange(scroller.ScrollableHeight - scroller.VerticalOffset, 0, 1);
        }
        finally
        {
            log.Close();
        }
    });
}
