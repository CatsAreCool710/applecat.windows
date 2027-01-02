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

using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using AppleCat.Core;

namespace AppleCat.Tests;

/// <summary>A window with many pages is there at once, and makes each page and tab when it is shown.</summary>
[Collection(nameof(WindowThread))]
public sealed class LaterPagesTests(WindowThread ui)
{
    private static (Pages Pages, List<string> Made) Make()
    {
        List<string> made = [];
        Func<Form> Of(string name) => () =>
        {
            made.Add(name);
            var form = new Form();
            form.AddCheck(name, false);
            return form;
        };
        var pages = new Pages("Categories");
        pages.AddLater("First", ("One", Of("one")), ("Two", Of("two")));
        pages.AddLater("Second", ("", Of("three")));
        pages.AddLater("Third", ("Four", Of("four")), ("Five", Of("five")));
        return (pages, made);
    }

    [Fact]
    public Task Each_tab_is_made_when_it_is_shown_and_only_once() => ui.Run(async () =>
    {
        var (pages, made) = Make();
        Assert.Equal(["one"], made);
        Assert.Equal(["First", "One", "Two", "Second", "Third", "Four", "Five"], pages.Names);
        Assert.Equal(5, pages.Count);

        // Nothing goes on by itself, which would keep a screen reader waiting.
        await Dispatcher.Yield(DispatcherPriority.SystemIdle);
        Assert.Equal(["one"], made);

        pages.Open("Third");
        Assert.Equal("Third", pages.Title);
        Assert.Equal(["one", "four"], made);
        Assert.Equal("Third, Five", pages.Select(4));
        Assert.Equal(["one", "four", "five"], made);
        pages.Open("First");
        pages.Open("Third");
        Assert.Equal(["one", "four", "five"], made);
        Assert.Equal(2, pages.Unmade);
    });

    [Fact]
    public Task Going_straight_to_a_tab_leaves_the_first_one_alone() => ui.Run(() =>
    {
        var (pages, made) = Make();
        Assert.Equal("Third, Five", pages.Select(4));
        Assert.Equal(["one", "five"], made);
    });

    [Fact]
    public Task A_form_that_another_one_needs_is_made_without_being_shown() => ui.Run(() =>
    {
        var (pages, made) = Make();
        pages.Need("Third", "Five");
        pages.Need("Third", "Five");
        Assert.Equal(["one", "five"], made);
        Assert.Equal("First", pages.Title);
    });

    [Fact]
    public Task Whoever_searches_gets_everything_in_its_order() => ui.Run(() =>
    {
        var (pages, made) = Make();
        pages.Open("Third");
        Assert.Equal(["one", "two", "three", "four", "five"], pages.Fields().Select(f => f.Name));
        Assert.Equal(["one", "four", "two", "three", "five"], made);
        Assert.Equal(0, pages.Unmade);
    });

    [Fact]
    public Task Finding_a_setting_opens_before_all_pages_are_there() => ui.Run(() =>
    {
        var (pages, made) = Make();
        var window = new FindSettingWindow(null, pages.MakeNext, () => [.. pages.Fields()], null);
        Assert.Equal(["one"], made);
        Assert.False(window.IsComplete);
        window.Complete();
        window.Complete();
        Assert.Equal(["one", "two", "three", "four", "five"], made);
        Assert.True(window.IsComplete);
        window.Close();
    });

    [Fact]
    public Task A_choice_on_a_page_makes_no_tab() => ui.Run(() =>
    {
        var pages = new Pages("Categories");
        ComboBox? choice = null;
        Form One()
        {
            var form = new Form();
            choice = form.AddChoice("Which", ["a", "b"], 0);
            return form;
        }

        pages.AddLater("First", ("One", One), ("Two", static () => new Form()));
        choice!.SelectedIndex = 1;
        Assert.Equal(1, pages.Unmade);
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Scripts_and_plugins_have_their_pages_even_when_they_go_meanwhile(bool goes) => ui.Run(() =>
    {
        var app = WindowThread.Make().App;
        Directory.CreateDirectory(app.Extensions.ScriptFolder);
        foreach (var name in (string[])["Moods", "Songs"])
        {
            File.WriteAllText(Path.Combine(app.Extensions.ScriptFolder, name + ".js"), """
                // Says something.
                // @version 1.0.0
                applecat.setting("format", { about: "Format of it", default: "fine" });
                applecat.setting("count", { about: "How many", default: 3, least: 1, most: 9, tab: "More" });
                """);
            Assert.Null(app.Extensions.Load(name, isPlugin: false));
        }

        var titles = app.Extensions.Loaded.Select(e => e.Title).ToList();
        var window = new SettingsWindow(null!, app.Preferences, [], (_, _, _) => { }, extensions: app.Extensions.Loaded, app: app);
        if (goes)
        {
            app.Extensions.Unload(app.Extensions.Loaded.First());
        }

        foreach (var title in titles)
        {
            window.Show(title);
            Assert.Equal(title, window.Page);
        }

        var fields = window.Fields.Where(f => titles.Any(t => f.Place.StartsWith(t, StringComparison.Ordinal))).Select(f => f.Name).ToList();
        Assert.Equal(["Format of it", "How many", "Format of it", "How many"], fields);
        window.Close();
    });

    private static async Task Keep(SettingsWindow window) => Assert.True(await window.AcceptAsync(null, _ => true, w => Assert.Fail(w)));

    private static T Field<T>(SettingsWindow window, string name) where T : Control => (T)window.Fields.First(f => f.Name == name && f.Field is T).Field;

    [Fact]
    public Task What_nobody_looked_at_stays_as_it_is() => ui.Run(async () =>
    {
        var app = WindowThread.Make().App;
        var p = app.Preferences;
        (p.SoundVolume, p.NickListRoles, p.HistoryDays, p.EventDays, p.HistoryMegabytes, p.LogDays) = (40, RoleStyle.Words, 30, 9, 77, 5);

        // Not one that Settings would take, and nobody was there to change it.
        p.MissedMinutes = 5000;
        var window = new SettingsWindow(null!, p, [], (_, _, _) => { }, app: app);
        window.Show("Writing");
        await Keep(window);
        Assert.Equal((40, RoleStyle.Words, 30, 9, 77, 5), (p.SoundVolume, p.NickListRoles, p.HistoryDays, p.EventDays, p.HistoryMegabytes, p.LogDays));
        Assert.Equal(5000, p.MissedMinutes);
        window.Close();
    });

    [Fact]
    public Task Settings_makes_only_what_is_shown() => ui.Run(() =>
    {
        var window = new SettingsWindow(null!, WindowThread.Make().App.Preferences, [], (_, _, _) => { });
        var content = (UIElement)window.Content;
        content.Measure(new Size(800, 600));
        content.Arrange(new Rect(0, 0, 800, 600));
        var unmade = window.Unmade;
        Assert.True(unmade > 40, $"{unmade} are left");
        window.Show("Aliases");
        Assert.Equal(unmade - 1, window.Unmade);

        // It fits a narrow window when it comes, as the first does.
        content.Measure(new Size(400, 600));
        content.Arrange(new Rect(0, 0, 400, 600));
        var list = window.Fields.Select(f => f.Field).OfType<RowList>().First(l => l.IsVisible || l.ActualWidth > 0);
        Assert.InRange(list.ActualWidth, 1, 400);
        Assert.Equal(0, window.Unmade);
        window.Close();
    });

    [Theory]
    [InlineData("Appearance", "Window", "Messages", "Layout")]
    [InlineData("Messages", "Layout", "Appearance", "Window")]
    public Task One_choice_for_the_space_follows_the_others_whichever_came_first(string firstPage, string first, string secondPage, string second) => ui.Run(async () =>
    {
        var p = WindowThread.Make().App.Preferences;
        var window = new SettingsWindow(null!, p, [], (_, _, _) => { });
        window.Need(firstPage, first);
        window.Need(secondPage, second);
        var (space, lines) = (Field<ComboBox>(window, "Space"), Field<ComboBox>(window, "Line height"));
        lines.SelectedIndex = lines.Items.Count - 1;
        Assert.Equal("Custom", space.SelectedItem);
        space.SelectedItem = "Compact";
        await Keep(window);
        Assert.Equal(Density.Compact, Densities.Of(p));
        window.Close();
    });

    [Fact]
    public Task A_sound_profile_is_kept_when_only_its_tab_was_opened() => ui.Run(async () =>
    {
        var p = WindowThread.Make().App.Preferences;
        var window = new SettingsWindow(null!, p, [], (_, _, _) => { });
        window.Need("Sounds", "Profiles and themes");
        var profiles = Field<RowList>(window, "Sound profile");
        var other = profiles.Rows<SoundProfile>().First(r => r.Name != SoundProfiles.Current(new SoundChoice(p)).Name);
        profiles.SelectedItem = other;
        await Keep(window);
        Assert.Equal(other.Name, SoundProfiles.Current(new SoundChoice(p)).Name);
        window.Close();
    });
}
