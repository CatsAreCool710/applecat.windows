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
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using AppleCat.Core;
using AppleCat.Core.Tests;

namespace AppleCat.Tests;

/// <summary>What the windows do, apart from what they tell.</summary>
public partial class DescribedTests
{
    private static void PassUntil(Func<bool> isEnough)
    {
        for (var since = Environment.TickCount64; !isEnough() && Environment.TickCount64 - since < 5000;)
        {
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            Thread.Sleep(10);
        }
    }

    private static HwndSource Unseen(UIElement content, double width, double height)
    {
        var source = new HwndSource(new HwndSourceParameters("Unseen", (int)width, (int)height) { ParentWindow = MessageOnly, WindowStyle = 0 }) { RootVisual = (Visual)content };
        content.Measure(new Size(width, height));
        content.Arrange(new Rect(0, 0, width, height));
        content.UpdateLayout();
        return source;
    }

    private static IEnumerable<T> Shown<T>(DependencyObject from)
        where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(from); i++)
        {
            var child = VisualTreeHelper.GetChild(from, i);
            foreach (var one in Shown<T>(child).Prepend(child).OfType<T>())
            {
                yield return one;
            }
        }
    }

    private static Button ButtonOf(Window window, string title) => LogicalTree(window).OfType<Button>().First(b => ((b.Content as string) ?? "").Replace("_", "", StringComparison.Ordinal) == title);

    [Theory]
    [InlineData("open_irc_links", false)]
    [InlineData("open_irc_links", true)]
    [InlineData("find_older", false)]
    [InlineData("find_older", true)]
    [InlineData("find_newer", false)]
    [InlineData("find_newer", true)]
    public Task An_answering_command_stays_in_the_buffer_unless_quiet(string command, bool quiet) => windows.Run(async () =>
    {
        var t = WindowThread.Make();
        var here = t.App.Current = t.Network.Server;
        var window = WindowOf(t.App);
        var on = false;
        var asked = 0;
        window.LinkChoice = new(() => on, wants =>
        {
            on = wants;
            return null;
        }, _ => asked++);
        t.App.Client = window;
        Finding.Start(here, "absent");
        Assert.True(Finding.HasStarted(here));
        t.Listener.Take();
        var before = here.Lines.Count;
        Assert.True(await Commands.TypedAsync(t.App, here, (quiet ? "/^" : "/") + command));
        var beforeQuestion = asked;
        Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        Assert.Equal(command == "open_irc_links", on);
        Assert.Equal(0, beforeQuestion);
        Assert.Equal(on && !quiet ? 1 : 0, asked);
        var added = here.Lines.Skip(before).Where(l => !l.IsSeparator).ToList();
        var heard = t.Listener.Take();
        if (quiet)
        {
            Assert.Empty(added);
            Assert.Empty(heard);
        }
        else
        {
            Assert.Equal("! " + Assert.Single(added).Text, Assert.Single(heard));
        }
    });

    /// <summary>What a menu has answers as other commands do when it is typed: with a line, spoken once, and not at all when that isn't wanted.</summary>
    private static IEnumerable<string> LookAtAnswers()
    {
        var test = WindowThread.Make();
        var app = test.App;
        var cats = app.Networks[0].Open("#cats", ConversationKind.Channel);
        app.Current = cats;
        var window = ChatWindow.Unseen(app);
        app.Client = window;
        window.ShowSplits();
        foreach (var command in new[] { "speech_here", "sounds_here", "nick_list", "pinned", "status", "activity" })
        {
            foreach (var isQuiet in new[] { true, false })
            {
                test.Listener.Take();
                var before = cats.Lines.Count(l => !l.IsSeparator);
                _ = Commands.TypedAsync(app, cats, (isQuiet ? "/^" : "/") + command);
                Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                var said = test.Listener.Take();
                var added = cats.Lines.Count(l => !l.IsSeparator) - before;
                var wanted = isQuiet ? 0 : 1;
                if (said.Length != wanted || added != wanted || (!isQuiet && said[0] != "! " + cats.Lines[^1].Text))
                {
                    yield return $"/{(isQuiet ? "^" : "")}{command} adds {added} lines and says {string.Join(" | ", said)}";
                }
            }
        }
    }

    /// <summary>Everything is in a menu, or on a list of what needn't be. And what is put in the message box stays as it is.</summary>
    private static IEnumerable<string> LookAtPlaces()
    {
        var app = WindowThread.Make().App;
        app.Networks[0].Open("#cats", ConversationKind.Channel);
        var window = ChatWindow.Unseen(app);
        string[] known =
        [
            "copy", "copy_nick", "copy_with_time", "copy_words", "delete", "link", "link_down", "link_up", "mention_down", "mention_up", "message_down", "message_first", "message_last", "message_up",
            "open_irc_links", "open_packages", "person_down", "person_up", "react", "reply", "start_with_windows",
        ];
        foreach (var id in window.InNoMenu.Except(known))
        {
            yield return $"The action {id} is in no menu";
        }

        var box = window.Writing.Box;
        ((IClientActions)window).Insert("brb");
        if (box.Text != "brb" || box.CaretIndex != 3)
        {
            yield return $"/input brb makes \"{box.Text}\"";
        }

        box.Text = "a big cat";
        box.Select(2, 3);
        ((IClientActions)window).Insert("small");
        if (box.Text != "a small cat" || box.CaretIndex != 7)
        {
            yield return $"/input in place of a word makes \"{box.Text}\"";
        }

        box.Text = "";
        box.Mention("ann");
        if (box.Text != "ann: ")
        {
            yield return $"A mention at the start is \"{box.Text}\"";
        }

        box.Text = "hi";
        box.CaretIndex = 2;
        box.Mention("ann");
        if (box.Text != "hi ann ")
        {
            yield return $"A mention in a message is \"{box.Text}\"";
        }

        var look = (TextBlock)window.Writing.Look.Child;
        foreach (var (typed, wanted) in new[] { ("\u0002\u05e9\u05dc\u05d5\u05dd", FlowDirection.RightToLeft), ("\u0002hello", FlowDirection.LeftToRight) })
        {
            box.Text = typed;
            if (look.FlowDirection != wanted)
            {
                yield return $"The preview of {typed} runs {look.FlowDirection}";
            }
        }

        var text = new TextWindow(null!, "Text", "\u05e9\u05dc\u05d5\u05dd");
        if (LogicalTree(text).OfType<TextBox>().First().FlowDirection != FlowDirection.RightToLeft)
        {
            yield return "Hebrew in a window for text doesn't run from right to left";
        }

        text.Close();
    }

    private static IEnumerable<string> LookAtThemeColors()
    {
        Assert.SkipWhen(Theme.IsContrast, Contrast);
        var used = new Preferences { Theme = ThemeChoice.Light };
        Theme.Use(used);
        var dark = new Preferences { Theme = ThemeChoice.Dark, HasHighContrast = true };
        if (Theme.FitOf(used) != (Theme.TextBackground, Theme.Contrast) || Theme.FitOf(new() { Theme = ThemeChoice.Light }).Background != Theme.TextBackground)
        {
            yield return "Text isn't fitted to the theme in use";
        }

        if (Theme.FitOf(dark) != (Readable.From(WindowColors.StrongDark.Selected), ReadableColors.Strong))
        {
            yield return "The preview of a theme fits its colors to another one";
        }
    }

    private static IEnumerable<string> LookAtFit()
    {
        var used = new Preferences { Theme = ThemeChoice.Light };
        Theme.Use(used);
        Theme.Use(new Preferences { Theme = ThemeChoice.Light, TextScale = 3 });
        using (var source = Unseen(new Border(), 100, 100))
        {
            var tip = new ToolTip { Content = "Tip" };
            ((Border)source.RootVisual).Child = new TextBlock { ToolTip = tip };
            if ((Application.Current.TryFindResource(typeof(ToolTip)) as Style)?.Setters.OfType<Setter>().FirstOrDefault(s => s.Property == FrameworkElement.LayoutTransformProperty)?.Value is not ScaleTransform { ScaleX: var size } || size != Theme.Scale)
            {
                yield return "Tooltips don't grow with the zoom";
            }
        }

        Theme.Use(used);

        // What is left in a window at four times the size.
        var app = WindowThread.Make().App;
        foreach (var window in new Dialog[] { new SearchWindow(null!, app, app.Networks[0].Server, ""), new ChannelListWindow(null!, app, app.Networks[0]) })
        {
            var content = (FrameworkElement)window.Content!;
            window.Content = null;
            using (Unseen(content, 420, 260))
            {
                PassUntil(() => Shown<RowList>(content).First().ActualHeight >= 120);
                var list = Shown<RowList>(content).First();
                // The fields scroll together with the list. Outside them, the whole dialog can scroll too.
                var fields = Shown<ScrollViewer>(content).Single(s => s.Content is Grid grid && grid.Children.Contains(list));
                if (list.ActualHeight < 120 || fields.ScrollableHeight <= 0)
                {
                    yield return $"{window.Title} has {list.ActualHeight:F0} left for its list in a small window, and can't be scrolled";
                }

                fields.ScrollToEnd();
                content.UpdateLayout();
                var bottom = list.TransformToAncestor(fields).Transform(new Point(0, list.ActualHeight)).Y;
                if (bottom <= 0 || bottom > fields.ActualHeight + 1)
                {
                    yield return $"The bottom of the list in {window.Title} is out of reach";
                }

                content.Measure(new Size(420, 900));
                content.Arrange(new Rect(0, 0, 420, 900));
                content.UpdateLayout();
                if (list.ActualHeight < 400)
                {
                    yield return $"The list of {window.Title} is only {list.ActualHeight:F0} high in a large window";
                }
            }

            window.Close();
        }

        foreach (var (window, title) in new (Dialog, string)[]
        {
            (new EncryptionWindow(null!, app.Networks[0].OpenChat("ann")), "Encrypt with key"), (new ChannelListWindow(null!, app, app.Networks[0]), "Join"),
        })
        {
            if (LogicalTree(window).OfType<Button>().Where(b => b.IsDefault).ToList() is not [var only] || only != ButtonOf(window, title))
            {
                yield return $"{title} isn't what Enter does in {window.Title}";
            }

            window.Close();
        }
    }

    /// <summary>The tabs of conversations show in words what their names tell, and that there are more.</summary>
    private static IEnumerable<string> LookAtTabs()
    {
        var app = WindowThread.Make().App;
        var channel = app.Networks[0].Open("#a_channel_with_a_name_that_is_too_long_for_a_tab", ConversationKind.Channel);
        var tabs = new ConversationTabs(app);
        using var source = Unseen(tabs, 200, 60);
        var texts = Shown<TextBlock>(tabs).Select(t => t.Text).ToList();
        if (!texts.Contains(" (not joined)") || !texts.Contains(" (not connected)"))
        {
            yield return $"The tabs only show {string.Join("|", texts)}, for {channel.Spoken} and {app.Networks[0].Server.Spoken}";
        }

        if (Shown<ScrollViewer>(tabs).First() is not { ComputedHorizontalScrollBarVisibility: Visibility.Visible })
        {
            yield return "Nothing shows that there are more tabs than fit";
        }

        tabs.Release();
    }

    /// <summary>Channel tools keep the colors of a topic, and know when one becomes an operator.</summary>
    private static IEnumerable<string> LookAtChannelTools()
    {
        var app = WindowThread.Make().App;
        var channel = app.Networks[0].Open("#cats", ConversationKind.Channel);
        void Be(string status) => channel.SetPeople([new(new("me"), status), new(new("ann"), "@")]);
        Be("");
        (channel.FormattedTopic, channel.Topic) = ("\u0002Cats\u0002 only", "Cats only");
        List<string> said = [];
        app.Announcer.Answered += said.Add;
        var window = new ChannelWindow(null!, channel);
        var topic = LogicalTree(window).OfType<TextBox>().First(b => AutomationProperties.GetName(b) == "Topic");
        if (topic.Text != "\u0002Cats\u0002 only")
        {
            yield return $"The topic has lost its formatting: {topic.Text}";
        }

        ButtonOf(window, "Set topic").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        if (said is not ["The topic is the same as before"])
        {
            yield return $"A topic that didn't change says {string.Join("|", said)}";
        }

        (channel.FormattedTopic, channel.Topic) = ("\u0002Dogs\u0002 too", "Dogs too");
        if (topic.Text != "\u0002Dogs\u0002 too")
        {
            yield return $"A new topic isn't shown: {topic.Text}";
        }

        topic.Text = "mine";
        (channel.FormattedTopic, channel.Topic) = ("Birds", "Birds");
        if (topic.Text != "mine")
        {
            yield return $"A new topic takes the place of what is being written: {topic.Text}";
        }

        // Only the page that is shown is in the window.
        var apply = ButtonOf(window, "Apply modes");
        LogicalTree(window).OfType<Pages>().First().Select(2);
        var kick = ButtonOf(window, "Kick");
        if (kick.IsEnabled)
        {
            yield return "Someone who isn't an operator can kick";
        }

        Be("@");
        PassUntil(() => kick.IsEnabled);
        if (!kick.IsEnabled || !apply.IsEnabled)
        {
            yield return "Channel tools don't notice that one is an operator now";
        }

        Be("+");
        PassUntil(() => !kick.IsEnabled);
        if (kick.IsEnabled)
        {
            yield return "Channel tools don't notice that one is no operator any more";
        }

        window.Close();
    }

    /// <summary>Only the newest search says what it found, and none does after the window is closed.</summary>
    private static IEnumerable<string> LookAtSearching()
    {
        var app = WindowThread.Make().App;
        var window = new SearchWindow(null!, app, app.Networks[0].Open("#cats", ConversationKind.Channel), "");
        var box = LogicalTree(window).OfType<TextBox>().First();
        List<string> said = [];
        app.Announcer.Answered += said.Add;
        box.Text = "naps";
        var first = window.SearchAsync();
        box.Text = "treats";
        var second = window.SearchAsync();
        PassUntil(() => first.IsCompleted && second.IsCompleted);
        if (said is not ["Nothing found"])
        {
            yield return $"Two searches say {string.Join("|", said)}";
        }

        said.Clear();
        var last = window.SearchAsync();
        window.Close();
        PassUntil(() => last.IsCompleted);
        if (said.Count > 0)
        {
            yield return $"A search goes on after its window is closed: {string.Join("|", said)}";
        }
    }

    /// <summary>Scheduled messages go out while their window is open.</summary>
    private static IEnumerable<string> LookAtLater()
    {
        var app = WindowThread.Make().App;
        var where = app.Networks[0].Open("#cats", ConversationKind.Channel);
        var now = app.Clock.GetUtcNow();
        app.Later.Add(where, "one", now.AddHours(1));
        app.Later.Add(where, "two", now.AddHours(2));
        var window = new LaterWindow(null, app);
        var list = LogicalTree(window).OfType<RowList>().First();
        list.SelectedIndex = 1;
        app.Later.Remove(app.Later.All[0]);
        if (list.Rows<object>().Select(r => r.ToString()).ToList() is not [{ } only] || !only.EndsWith(": two", StringComparison.Ordinal) || list.SelectedIndex != 0)
        {
            yield return $"The scheduled messages are {string.Join("|", list.Rows<object>())}";
        }

        app.Later.Remove(app.Later.All[0]);
        if (list.Items.Count > 0 || ButtonOf(window, "Remove").IsEnabled)
        {
            yield return "A scheduled message that is gone is still shown";
        }

        window.Close();

        // An old time can stay when the text changes, and nothing isn't a time.
        var old = LaterWindow.Fields(app, "hi", "2020-01-01 8:00")[1].WhyNot!;
        var fresh = LaterWindow.Fields(app, "hi", "")[1].WhyNot!;
        if (old("2020-01-01 8:00") is not null || old("2020-01-01 9:00") is null || fresh("") is null || fresh("10m") is not null || fresh("soon") is null)
        {
            yield return "The time of a scheduled message is checked wrong";
        }
    }

    /// <summary>Timers run and end by themselves while the window is open.</summary>
    private static IEnumerable<string> LookAtTimers()
    {
        var app = WindowThread.Make().App;
        var where = app.Networks[0].Open("#cats", ConversationKind.Channel);
        app.StartTimer("tea", "/speak Tea", TimeSpan.FromMinutes(4), 3, where);
        app.StartTimer("cake", "/speak Cake", TimeSpan.FromMinutes(5), 1, where);
        var window = new TimersWindow(null, app, where);
        var list = LogicalTree(window).OfType<RowList>().First();
        list.SelectedIndex = 0;
        app.Timers[0].Left = 1;
        app.StopTimer("cake");
        if (list.Rows<object>().Select(r => r.ToString()).ToList() is not [{ } only] || !only.Contains("once more", StringComparison.Ordinal) || list.SelectedIndex != 0)
        {
            yield return $"The timers shown are {string.Join("|", list.Rows<object>())}";
        }

        app.StopTimers();
        if (list.Items.Count > 0 || ButtonOf(window, "Stop").IsEnabled)
        {
            yield return "A timer that ended is still shown";
        }

        window.Close();
    }
}
