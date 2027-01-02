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
using AppleCat.Core;
using AppleCat.Core.Tests;

namespace AppleCat.Tests;

public partial class DescribedTests
{
    private static void ChooseButton(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

    [Theory]
    [InlineData("Scheduled message", "Tea at four")]
    [InlineData("Timer", "tea")]
    [InlineData("Bookmark", "Meeting tomorrow")]
    [InlineData("Layout", "Work")]
    [InlineData("Friend", "ann")]
    [InlineData("Profile", "Evenings")]
    public Task Removing_a_saved_item_waits_for_an_answer(string which, string words) => windows.Run(async () =>
    {
        var t = WindowThread.Make(new NetworkConfig { Name = "Net", ConnectAtStart = false });
        var app = t.App;
        var network = t.Network;
        var cats = network.Open("#cats", ConversationKind.Channel);
        var now = app.Clock.GetUtcNow();
        Assert.Null(app.Later.Add(cats, "Tea at four", now.AddDays(1)));
        app.StartTimer("tea", "Ready", TimeSpan.FromHours(1), 1, cats);
        app.Layouts.Save("Work");
        Assert.Null(app.Bookmarks.Add(cats, new ChatLine(app.Wording)
        {
            Time = now,
            Kind = LineKind.Message,
            Level = Levels.Public,
            Sender = "ann",
            Text = "Tea",
        }, "Meeting tomorrow"));
        network.SetFriend("ann", true);
        SoundProfiles.Save(app.Preferences, "Evenings");
        Dialog window = which switch
        {
            "Scheduled message" => new LaterWindow(null, app),
            "Timer" => new TimersWindow(null, app, cats),
            "Bookmark" => new BookmarksWindow(null, app),
            "Layout" => new LayoutsWindow(null!, app),
            "Friend" => new IgnoredWindow(null!, network),
            _ => SettingsFor(app),
        };
        try
        {
            if (window is BookmarksWindow bookmarks)
            {
                await bookmarks.LoadAsync();
            }
            else if (window is IgnoredWindow)
            {
                LogicalTree(window).OfType<ComboBox>().Single().SelectedIndex = 1;
            }

            var list = window is SettingsWindow settings ? Setting<RowList>(settings, "Sound profile") : LogicalTree(window).OfType<RowList>().Single();
            var remove = which == "Profile"
                ? LogicalTree(LogicalTree(window).OfType<Pages>().Single().Forms.Single(f => LogicalTree(f).Contains(list))).OfType<Button>().Single(b => Equals(b.Content, "_Remove profile"))
                : ButtonOf(window, which == "Timer" ? "Stop" : "Remove");
            var count = list.Items.Count;
            Assert.True(count > 0);
            var yes = false;
            List<string> questions = [];
            window.AgreesToRemove = question =>
            {
                questions.Add(question);
                return yes;
            };
            ChooseButton(remove);
            Assert.Contains(words, Assert.Single(questions), StringComparison.Ordinal);
            Assert.Equal(count, list.Items.Count);
            yes = true;
            ChooseButton(remove);
            Assert.Equal(2, questions.Count);
            Assert.Equal(questions[0], questions[1]);
            await t.Until(() => list.Items.Count == count - 1, words + " removed", 4);
        }
        finally
        {
            window.Close();
        }
    });

    [Fact]
    public Task The_timer_confirmed_for_removal_may_have_finished() => windows.Run(() =>
    {
        var t = WindowThread.Make(new NetworkConfig { Name = "Net", ConnectAtStart = false });
        var app = t.App;
        void Add(string text) => app.StartTimer("tea", text, TimeSpan.FromHours(1), 1, t.Network.Server);
        Add("first");
        var window = new TimersWindow(null, app, t.Network.Server)
        {
            AgreesToRemove = _ =>
            {
                Add("second");
                return true;
            },
        };
        try
        {
            ChooseButton(ButtonOf(window, "Stop"));
            Assert.Equal("second", Assert.Single(app.Timers).Text);
            Assert.Contains("already", app.Announcer.Last, StringComparison.Ordinal);
        }
        finally
        {
            window.Close();
        }
    });

    [Theory]
    [InlineData("Use")]
    [InlineData("Remove")]
    [InlineData("Go to message")]
    [InlineData("Note…")]
    [InlineData("Copy message")]
    [InlineData("Remove bookmark")]
    public Task A_missing_selection_is_told(string what) => windows.Run(() =>
    {
        var app = WindowThread.Make(new NetworkConfig { Name = "Net", ConnectAtStart = false }).App;
        Dialog window = what is "Use" or "Remove" ? new LayoutsWindow(null!, app) : new BookmarksWindow(null, app);
        try
        {
            window.AgreesToRemove = _ => throw new InvalidOperationException("Nothing is selected");
            ChooseButton(ButtonOf(window, what == "Remove bookmark" ? "Remove" : what));
            Assert.Equal("Nothing selected", app.Announcer.Last);
        }
        finally
        {
            window.Close();
        }
    });

    [Theory]
    [InlineData("Keep all numbers", "Every buffer keeps its number")]
    [InlineData("Number as in the list", "Buffers are numbered as in the list")]
    public Task Layouts_number_buffers(string button, string reply) => windows.Run(() =>
    {
        var app = WindowThread.Make(new NetworkConfig { Name = "Net", ConnectAtStart = false }).App;
        var window = new LayoutsWindow(null!, app);
        try
        {
            ChooseButton(ButtonOf(window, button));
            Assert.Equal(reply, app.Announcer.Last);
        }
        finally
        {
            window.Close();
        }
    });
}
