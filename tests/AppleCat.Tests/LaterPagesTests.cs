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
using System.Windows.Threading;
using AppleCat.Core;

namespace AppleCat.Tests;

/// <summary>A window with many pages is there at once, and makes the others while nothing else is to do.</summary>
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
        pages.Finished = () => made.Add("finished");
        return (pages, made);
    }

    [Fact]
    public Task The_first_page_is_there_at_once_and_the_others_follow_in_order() => ui.Run(async () =>
    {
        var (pages, made) = Make();
        Assert.Equal(["one", "two"], made);
        Assert.Equal(["First", "One", "Two", "Second", "Third", "Four", "Five"], pages.Names);
        Assert.Equal(5, pages.Count);

        pages.FinishWhenIdle(() => false);
        Assert.Equal(["one", "two"], made);
        await Dispatcher.Yield(DispatcherPriority.SystemIdle);
        Assert.Equal(["one", "two", "three", "four", "five", "finished"], made);
        pages.Finish();
        Assert.Equal(6, made.Count);
    });

    [Fact]
    public Task Whoever_goes_on_or_searches_gets_everything() => ui.Run(() =>
    {
        var (pages, made) = Make();
        pages.Open("Third");
        Assert.Equal(["one", "two", "three", "four", "five", "finished"], made);
        Assert.Equal("Third", pages.Title);

        (pages, made) = Make();
        Assert.Equal(["one", "two", "three", "four", "five"], pages.Fields().Select(f => f.Name));
        Assert.Equal("finished", made[^1]);
    });

    [Fact]
    public Task A_closed_window_makes_no_more_pages() => ui.Run(async () =>
    {
        var (pages, made) = Make();
        pages.FinishWhenIdle(() => true);
        await Dispatcher.Yield(DispatcherPriority.SystemIdle);
        Assert.Equal(["one", "two"], made);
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

    [Fact]
    public Task Settings_can_be_kept_before_all_pages_were_there() => ui.Run(async () =>
    {
        var app = WindowThread.Make().App;
        app.Preferences.SoundVolume = 40;
        app.Preferences.NickListRoles = RoleStyle.Words;
        var window = new SettingsWindow(null!, app.Preferences, [], (_, _, _) => { }, app: app);
        Assert.True(await window.AcceptAsync(null, _ => true, w => Assert.Fail(w)));
        Assert.Equal(40, app.Preferences.SoundVolume);
        Assert.Equal(RoleStyle.Words, app.Preferences.NickListRoles);
        window.Close();
    });

    [Fact]
    public Task Settings_shows_before_its_other_pages_are_made() => ui.Run(() =>
    {
        var window = new SettingsWindow(null!, WindowThread.Make().App.Preferences, [], (_, _, _) => { });
        var content = (UIElement)window.Content;
        content.Measure(new Size(800, 600));
        content.Arrange(new Rect(0, 0, 800, 600));
        Assert.False(window.HasAllPages);

        // Each one fits a narrow window when it comes, as the first does.
        window.Show("Aliases");
        Assert.True(window.HasAllPages);
        content.Measure(new Size(400, 600));
        content.Arrange(new Rect(0, 0, 400, 600));
        var list = window.Fields.Select(f => f.Field).OfType<RowList>().First(l => l.IsVisible || l.ActualWidth > 0);
        Assert.InRange(list.ActualWidth, 1, 400);
        window.Close();
    });
}
