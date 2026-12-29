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
using AppleCat.Core.Tests;
using AppleCat.Irc.Session;
using Xunit;

namespace AppleCat.Tests;

/// <summary>The lists beside the messages, what is quiet in them, two rows of buffers, and how high and wide things get.</summary>
public partial class DescribedTests
{
    private static ChatWindow WindowOf(ChatApp app)
    {
        var window = ChatWindow.Unseen(app);
        app.Splits.Changed += window.ShowSplits;
        app.PreferencesChanged += window.UseLook;
        app.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ChatApp.Current))
            {
                window.ShowSplits();
            }
        };
        window.ShowSplits();
        return window;
    }

    private static IEnumerable<string> LookAtAround() => [.. LookAtSides(), .. LookAtQuiet(), .. LookAtGrid(), .. LookAtDialogSizes()];

    private static IEnumerable<string> LookAtSides()
    {
        var app = new TestApp().App;
        var cats = app.Networks[0].Open("#cats", ConversationKind.Channel);
        cats.SetPeople([new ChannelMember(new UserInfo("ann"), "@"), new ChannelMember(new UserInfo("bea_with_quite_a_long_nick"), ""), new ChannelMember(new UserInfo("cid"), "")]);
        app.Current = cats;
        var window = WindowOf(app);
        var (all, tree, people, count, treeSizer, peopleSizer) = window.Around;
        var content = (FrameworkElement)window.Content!;
        window.Content = null;
        using var source = Unseen(content, 1200, 700);
        double Left(UIElement part) => part.TranslatePoint(new Point(), all).X;
        void Use(Action<Preferences> change)
        {
            change(app.Preferences);
            app.ApplyPreferences();
            all.UpdateLayout();
        }

        if (!(Left(tree!) < Left(window.Split.Area) && Left(window.Split.Area) < Left(people)) || tree!.ActualWidth != 220 || people.ActualWidth != 180)
        {
            yield return $"The lists are at {Left(tree!)} and {Left(people)}, {tree!.ActualWidth} and {people.ActualWidth} wide";
        }

        if (count.Text != "3 people, 1 op" || !count.IsVisible || NameOf(treeSizer!) != "Width of the buffer list, 220" || NameOf(peopleSizer) != "Width of the nick list, 180")
        {
            yield return $"The nick list has {count.Text} above it, with {NameOf(treeSizer!)} and {NameOf(peopleSizer)} beside the lists";
        }

        Use(p => (p.TreeSide, p.NickListSide) = (Side.Right, Side.Left));
        if (!(Left(people) < Left(window.Split.Area) && Left(window.Split.Area) < Left(tree!)))
        {
            yield return "The lists don't change sides";
        }

        // On the same side, the people are next to the messages.
        Use(p => p.TreeSide = Side.Left);
        if (!(Left(tree!) < Left(people) && Left(people) < Left(window.Split.Area)))
        {
            yield return "Both at the left, the lists are in another order";
        }

        Use(p => (p.NickListSide, p.CountsPeople, p.HasRoleHeadings) = (Side.Right, false, true));
        if (count.IsVisible)
        {
            yield return "The number of people is there after it was turned off";
        }

        var rows = Shown<PersonRow>(people).ToList();
        string Text(DependencyObject of) => string.Concat(Shown<TextBlock>(of).Select(t => t.Text + "|"));
        if (rows.Count != 3 || !Text(rows[0]).StartsWith("Ops, 1|", StringComparison.Ordinal) || !Text(rows[1]).StartsWith("Others, 2|", StringComparison.Ordinal) || NameOf(rows[0]).Contains("Ops", StringComparison.Ordinal))
        {
            yield return $"With names of roles, the nick list has {string.Join(" ", rows.Select(Text))}";
        }

        Arrange(content, 420, 700);
        if (people.IsVisible || !tree!.IsVisible || tree.ActualWidth < 100)
        {
            yield return $"In a narrow window there is {(people.IsVisible ? "" : "no ")}nick list, and a buffer list {tree!.ActualWidth} wide";
        }

        Arrange(content, 320, 700);
        if (people.IsVisible || tree!.IsVisible)
        {
            yield return "In a very narrow window, the lists take the room of the messages";
        }

        Arrange(content, 1200, 700);
        if (!people.IsVisible || !tree!.IsVisible || (tree.ActualWidth, people.ActualWidth) != (220, 180) || (app.Preferences.TreeWidth, app.Preferences.NickListWidth) != (220, 180))
        {
            yield return "With room again, the lists aren't back as they were";
        }

        // They are for the mouse. Tab goes from one part of the window to the next, and not to what is between them.
        if (new[] { treeSizer!, peopleSizer }.Any(z => z.Focusable || z.IsTabStop))
        {
            yield return "The edges of the lists can have the keyboard";
        }

        Use(p => p.TreeWidth = 240);
        peopleSizer.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = Control.MouseDoubleClickEvent });
        all.UpdateLayout();
        if (tree.ActualWidth != 240 || app.Preferences.NickListWidth is <= 180 or > 600 || people.ActualWidth != app.Preferences.NickListWidth)
        {
            yield return $"The buffer list is {tree.ActualWidth} wide, and a double click fits the nick list to {app.Preferences.NickListWidth}";
        }

        // The menu bar only loses its height, or Alt would find nothing.
        var menu = LogicalTree(content).OfType<Menu>().First();
        var (box, topic) = (window.Split.Active.Box, window.Split.Active.Topic);
        var low = box.ActualHeight;
        Use(p => (p.ShowsMenuBar, p.TopicLines, p.BoxLinesAtLeast, p.BoxLines) = (false, 1, 4, 2));
        content.UpdateLayout();
        if (menu.ActualHeight != 0 || !menu.IsVisible || topic.MaxLines != 1 || (box.MinLines, box.MaxLines) != (4, 4) || box.ActualHeight < low * 2 || ChatWindow.LinesOf(box, box.ActualHeight) != 4)
        {
            yield return $"The menu bar is {menu.ActualHeight} high, the topic has {topic.MaxLines} lines and the message box {box.MinLines} to {box.MaxLines}, {ChatWindow.LinesOf(box, box.ActualHeight)} by its height";
        }

        Use(p => p.ShowsMenuBar = true);
        content.UpdateLayout();
        if (menu.ActualHeight < 10)
        {
            yield return "The menu bar doesn't come back";
        }

        app.Networks[0].Handle(new MessageEvent { Sender = new("ann", "u", "h"), Conversation = "#cats", Text = string.Concat(Enumerable.Repeat("many words to read ", 30)), Kind = MessageKind.Message });
        var list = window.Split.Active.Messages;
        double Widest() => Shown<MessageRow>(list).SelectMany(Shown<TextBlock>).Select(t => t.ActualWidth).DefaultIfEmpty().Max();
        PassUntil(() => Widest() > 0);
        var wide = Widest();
        Use(p => p.MessageWidth = 40);
        PassUntil(() => Widest() < wide);
        if (Widest() > list.WidthOf(40) + 1 || Widest() < list.WidthOf(40) * 0.6)
        {
            yield return $"With 40 characters as the most, a message is {Widest():F0} wide, where 40 are {list.WidthOf(40):F0} and it was {wide:F0}";
        }
    }

    /// <summary>Only what is unread, open or pinned.</summary>
    private static IEnumerable<string> LookAtQuiet()
    {
        var app = new TestApp().App;
        var network = app.Networks[0];
        var all = new[] { "#ants", "#bees", "#cats" }.Select(n => network.Open(n, ConversationKind.Channel)).ToList();
        app.Current = all[0];
        var tree = new ConversationTree(app) { Shown = all[0] };
        string Now() => string.Join(" ", tree.Items.OfType<ConversationNode>().Single().Items.OfType<ConversationNode>().Select(n => n.Conversation.Name));
        app.Preferences.TreeFilter = TreeFilter.Unread;
        app.ApplyPreferences();
        tree.Redraw();
        List<string> seen = [Now()];
        network.Handle(new MessageEvent { Sender = new("ann", "u", "h"), Conversation = "#cats", Text = "hi", Kind = MessageKind.Message });
        seen.Add(Now());
        app.Current = all[2];
        tree.Shown = all[2];
        seen.Add(Now());
        all[1].IsPinned = true;
        seen.Add(Now());
        all[1].IsPinned = false;
        seen.Add(Now());
        app.Preferences.TreeFilter = TreeFilter.All;
        tree.Redraw();
        seen.Add(Now());
        string[] wanted = ["#ants", "#ants #cats", "#cats", "#bees #cats", "#cats", "#ants #bees #cats"];
        if (!seen.SequenceEqual(wanted))
        {
            yield return $"With only what is unread, the list has {string.Join(", then ", seen)}";
        }
    }

    private static IEnumerable<string> LookAtGrid()
    {
        var app = new TestApp().App;
        var all = new[] { "#ants", "#bees", "#cats", "#dogs" }.Select(n => app.Networks[0].Open(n, ConversationKind.Channel)).ToList();
        app.Current = all[0];
        var window = WindowOf(app);
        app.Splits.Arrange(isGrid: true);
        app.Splits.Open(all[1], isBelow: false);
        app.Splits.Open(all[2], isBelow: false);
        var content = (FrameworkElement)window.Content!;
        window.Content = null;
        using var source = Unseen(content, 1400, 900);
        var area = window.Split.Area;
        string Places()
        {
            area.UpdateLayout();
            return string.Join(" ", window.Split.Panes.Select(p => p.TranslatePoint(new Point(), area)).Select(p => $"{(p.X > 1 ? "right" : "left")}-{(p.Y > 1 ? "below" : "above")}"));
        }

        if (Places() != "left-above right-above left-below" || Math.Abs(window.Split.Panes[2].ActualWidth - area.ActualWidth) > 1)
        {
            yield return $"Three in two rows are {Places()}";
        }

        app.Splits.Open(all[3], isBelow: false);
        app.Splits.Resize(app.Splits.All[0], 70);
        app.Splits.ResizeRows(60);
        var sizers = Shown<SplitSizer>(area).Where(s => s.IsVisible).Select(NameOf).ToList();
        if (Places() != "left-above right-above left-below right-below" || !sizers.SequenceEqual(["Width of the buffers on the left, 70%", "Height of the first row, 60%"])
            || Math.Abs((window.Split.Panes[2].ActualWidth / area.ActualWidth) - 0.7) > 0.02 || Math.Abs((window.Split.Panes[0].ActualHeight / area.ActualHeight) - 0.6) > 0.02)
        {
            yield return $"Four in two rows are {Places()}, with {string.Join(" and ", sizers)} between them";
        }

        // Without room for two beside each other, it is as before.
        Arrange(content, 600, 900);
        if (area.IsGrid)
        {
            yield return "In a narrow window they are still two beside each other";
        }

        Arrange(content, 1400, 900);
        app.Splits.Arrange(isGrid: false);
        if (Places() != "left-above right-above right-above right-above" || Shown<SplitSizer>(area).Count(s => s.IsVisible) != 3)
        {
            yield return $"In one row again they are {Places()}";
        }
    }

    private static IEnumerable<string> LookAtDialogSizes()
    {
        var app = new TestApp().App;
        Dialog.App = app;
        try
        {
            var window = new HelpWindow(null, "Help", HelpPage.OfMarkdown("# Help\n\nwords"), _ => { });
            var (width, height) = (window.Width, window.Height);
            (window.Width, window.Height) = (width + 50, height + 30);
            window.Close();
            var again = new HelpWindow(null, "Help", HelpPage.OfMarkdown("# Help\n\nwords"), _ => { });
            if (Math.Abs(again.Width - width - 50) > 2 || Math.Abs(again.Height - height - 30) > 2 || app.Settings.DialogSizes.Count != 1)
            {
                yield return $"A dialog that was {width + 50} by {height + 30} opens at {again.Width} by {again.Height}";
            }

            again.Close();
            app.Preferences.KeepsDialogSizes = false;
            var usual = new HelpWindow(null, "Help", HelpPage.OfMarkdown("# Help\n\nwords"), _ => { });
            if (usual.Width != width)
            {
                yield return "A dialog keeps its size after that was turned off";
            }

            usual.Close();
        }
        finally
        {
            Dialog.App = null;
        }
    }

    [Fact]
    public void Lists_get_the_room_there_is()
    {
        Assert.Equal((220, 180), Sides.Fit(1200, 220, 180, hides: true));
        Assert.Equal((220, 180), Sides.Fit(0, 220, 180, hides: true));

        // Narrower first, then away, but never one that the user is in.
        var (tree, people) = Sides.Fit(600, 220, 180, hides: true);
        Assert.InRange(tree + people, 340, 348);
        Assert.True(tree > 120 && people > 100);
        Assert.Equal((168, 0), Sides.Fit(420, 220, 180, hides: true));
        Assert.Equal((0, 0), Sides.Fit(320, 220, 180, hides: true));
        Assert.Equal((0, 168), Sides.Fit(420, 220, 180, hides: true, keepsPeople: true));
        Assert.Equal((120, 0), Sides.Fit(320, 220, 180, hides: true, keepsTree: true));
        Assert.Equal((120, 100), Sides.Fit(320, 220, 180, hides: false));
        Assert.Equal((0, 180), Sides.Fit(1200, 0, 180, hides: true));
    }
}
