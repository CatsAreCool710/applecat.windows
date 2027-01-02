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

namespace AppleCat.Tests;

public partial class DescribedTests
{
    private static SettingsWindow SettingsFor(ChatApp app) => new(null!, app.Preferences, [], (_, _, _) => { }, dataFolder: app.DataFolder, app: app);

    private static T Setting<T>(SettingsWindow window, string label)
        where T : Control
    {
        var pages = LogicalTree(window).OfType<Pages>().Single();
        return Assert.IsAssignableFrom<T>(Assert.Single(pages.Fields(), f => f.Field is T && f.Name.StartsWith(label, StringComparison.Ordinal)).Field);
    }

    [Fact]
    public Task The_icon_and_system_quiet_switches_are_also_in_settings() => windows.Run(async () =>
    {
        var app = WindowThread.Make(new NetworkConfig { Name = "Test", ConnectAtStart = false }).App;
        WindowsQuiet.Install(app);
        var window = SettingsFor(app);
        try
        {
            var keep = Setting<CheckBox>(window, "Keep running");
            var tray = Setting<CheckBox>(window, "Show an icon in the notification area");
            Assert.True(tray.IsChecked);
            tray.IsChecked = false;
            keep.IsChecked = true;
            Assert.True(tray.IsChecked);
            Assert.False(tray.IsEnabled);
            keep.IsChecked = false;
            Assert.True(tray.IsEnabled);
            Assert.False(tray.IsChecked);
            var sounds = Setting<CheckBox>(window, "Mute sounds when Windows");
            var speech = Setting<CheckBox>(window, "Mute speech when Windows");
            Assert.True(sounds.IsChecked);
            Assert.False(speech.IsChecked);
            sounds.IsChecked = false;
            speech.IsChecked = true;
            Assert.True(await window.AcceptAsync(null, _ => false, text => Assert.Fail(text)));
            Assert.Equal("off", app.Preferences.OfSystem["tray_icon"]);
            Assert.Equal("off", app.Preferences.OfSystem["dnd_system_sounds"]);
            Assert.Equal("on", app.Preferences.OfSystem["dnd_system_speech"]);
        }
        finally
        {
            window.Close();
        }
    });

    [Theory]
    [InlineData("history", null)]
    [InlineData("history", "writing")]
    [InlineData("events", null)]
    [InlineData("size", null)]
    [InlineData("logs", null)]
    [InlineData("logs", "history")]
    public Task Shortening_history_waits_for_the_answer(string which, string? reset) => windows.Run(async () =>
    {
        var app = WindowThread.Make(new NetworkConfig { Name = "Net", ConnectAtStart = false }).App;
        var now = app.Clock.GetUtcNow();
        var id = app.Networks[0].Config.Id;
        var old = Path.Combine(app.DataFolder, "old.txt");
        var count = which == "size" ? 4000 : 1;
        if (which == "logs")
        {
            Directory.CreateDirectory(app.DataFolder);
            File.WriteAllText(old, "old log");
            File.SetLastWriteTimeUtc(old, now.AddDays(-10).UtcDateTime);
            File.WriteAllLines(Path.Combine(app.DataFolder, "own-logs.txt"), [old]);
        }

        for (var i = 0; i < count; i++)
        {
            app.History.Add(id, "ann", new StoredLine(now.AddDays(-10).AddSeconds(i),
                which == "events" ? LineKind.Traffic : LineKind.Message, "ann", $"{i} {new string('x', 300)}"));
        }

        app.History.Add(id, "ann", new StoredLine(now, LineKind.Message, "ann", "today"));
        var window = SettingsFor(app);
        try
        {
            var before = HistoryLimits.Of(app.Preferences);
            var keep = Setting<CheckBox>(window, "Keep running");
            keep.IsChecked = !app.Preferences.KeepsRunning;
            var wanted = which switch
            {
                "events" => before with { EventDays = 7 },
                "size" => before with { Megabytes = 1 },
                "logs" => before with { LogDays = 7 },
                _ => before with { Days = 7 },
            };
            if (which == "history")
            {
                Setting<ComboBox>(window, "Keep history for").SelectedIndex = 1;
            }
            else
            {
                var text = Setting<TextBox>(window, which == "events" ? "Keep joins, parts" : which == "size" ? "Largest history" : "Delete log files");
                text.Text = which == "size" ? "1" : "7";
            }

            var change = await app.WouldForgetAsync(wanted);
            Assert.NotNull(change.Question);
            List<string> asked = [];
            Assert.False(await window.AcceptAsync(reset, question =>
            {
                asked.Add(question);
                return false;
            }, text => Assert.Fail(text)));
            Assert.Equal(before, HistoryLimits.Of(app.Preferences));
            Assert.Contains(change.Question, Assert.Single(asked), StringComparison.Ordinal);
            Assert.NotEqual(keep.IsChecked, app.Preferences.KeepsRunning);
            Assert.Null(window.SectionToReset);
            Assert.Equal(count + 1, (await app.History.LatestAsync(id, "ann", count + 2)).Length);
            Assert.Equal(which == "logs", File.Exists(old));
            Assert.True(await window.AcceptAsync(reset, question =>
            {
                Assert.Equal(asked[0], question);
                return true;
            }, text => Assert.Fail(text)));
            Assert.Equal(wanted, HistoryLimits.Of(app.Preferences));
            Assert.Equal(keep.IsChecked, app.Preferences.KeepsRunning);
            Assert.Equal(reset, window.SectionToReset);
            var after = await app.History.LatestAsync(id, "ann", count + 2);
            Assert.Equal(count + 1 - change.Lines, after.Length);
            Assert.Equal("today", after[^1].Text);

            // Log files go when nothing else is to be written, which takes longer on a busy computer.
            for (var wait = 0; File.Exists(old) && wait < 200; wait++)
            {
                await Task.Delay(50, TestContext.Current.CancellationToken);
            }

            Assert.False(File.Exists(old));
        }
        finally
        {
            window.Close();
        }
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Changing_or_closing_settings_during_the_question_leaves_history_alone(bool closes) => windows.Run(async () =>
    {
        var app = WindowThread.Make(new NetworkConfig { Name = "Net", ConnectAtStart = false }).App;
        var id = app.Networks[0].Config.Id;
        app.History.Add(id, "ann", new StoredLine(app.Clock.GetUtcNow().AddDays(-10), LineKind.Message, "ann", "old"));
        var window = SettingsFor(app);
        var days = Setting<ComboBox>(window, "Keep history for");
        days.SelectedIndex = 1;
        var closed = false;
        try
        {
            var asked = false;
            Assert.False(await window.AcceptAsync("logs", question =>
            {
                asked = true;
                if (closes)
                {
                    window.Close();
                    closed = true;
                }
                else
                {
                    days.SelectedIndex = 2;
                }

                return true;
            }, text => Assert.Fail(text)));
            Assert.True(asked);
            Assert.Null(window.SectionToReset);
            Assert.Equal(0, app.Preferences.HistoryDays);
            Assert.Single(await app.History.LatestAsync(id, "ann", 2));
        }
        finally
        {
            if (!closed)
            {
                window.Close();
            }
        }
    });

    [Fact]
    public Task Only_one_OK_can_ask_at_a_time() => windows.Run(async () =>
    {
        var app = WindowThread.Make().App;
        var id = app.Networks[0].Config.Id;
        app.History.Add(id, "ann", new StoredLine(app.Clock.GetUtcNow().AddDays(-10), LineKind.Message, "ann", "old"));
        var window = SettingsFor(app);
        try
        {
            Setting<ComboBox>(window, "Keep history for").SelectedIndex = 1;
            Task<bool>? again = null;
            var disabled = false;
            var questions = 0;
            Assert.False(await window.AcceptAsync(null, _ =>
            {
                disabled = !ButtonOf(window, "OK").IsEnabled;
                again = window.AcceptAsync(null, _ =>
                {
                    questions++;
                    return false;
                }, text => Assert.Fail(text));
                return false;
            }, text => Assert.Fail(text)));
            Assert.NotNull(again);
            Assert.False(await again);
            Assert.Equal(0, questions);
            Assert.True(disabled);
            Assert.True(ButtonOf(window, "OK").IsEnabled);
            Assert.Equal(0, app.Preferences.HistoryDays);
        }
        finally
        {
            window.Close();
        }
    });

    [Fact]
    public Task Resetting_history_ignores_a_shorter_time_still_in_the_field() => windows.Run(async () =>
    {
        var app = WindowThread.Make(new NetworkConfig { Name = "Net", ConnectAtStart = false }).App;
        Assert.Null(await app.KeepLessAsync(await app.WouldForgetAsync(new HistoryLimits(30, 0, 0, 0))));
        var id = app.Networks[0].Config.Id;
        app.History.Add(id, "ann", new StoredLine(app.Clock.GetUtcNow().AddDays(-10), LineKind.Message, "ann", "old"));
        var window = SettingsFor(app);
        try
        {
            Setting<ComboBox>(window, "Keep history for").SelectedIndex = 1;
            Assert.True(await window.AcceptAsync("history", _ => false, text => Assert.Fail(text)));
            Assert.Equal("history", window.SectionToReset);
            _ = SettingSections.Reset(app, app.Preferences, window.SectionToReset!);
            Assert.Equal(new HistoryLimits(0, 0, 0, 0), app.Settings.AgreedLimits);
            Assert.Single(await app.History.LatestAsync(id, "ann", 2));
        }
        finally
        {
            window.Close();
        }
    });

    [Fact]
    public Task The_interval_for_friends_is_checked_even_with_notifications_off() => windows.Run(async () =>
    {
        var app = WindowThread.Make().App;
        var window = SettingsFor(app);
        try
        {
            var shows = Setting<CheckBox>(window, "Show Windows notifications");
            shows.IsChecked = true;
            var minutes = Setting<TextBox>(window, "Check which friends");
            minutes.Text = "";
            shows.IsChecked = false;
            Assert.True(minutes.IsEnabled);
            List<string> problems = [];
            Assert.False(await window.AcceptAsync(null, _ => false, problems.Add));
            Assert.Equal("Check which friends are online every (minutes), on servers that don't tell: a number from 1 to 60.", Assert.Single(problems));
        }
        finally
        {
            window.Close();
        }
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task A_number_turned_off_does_not_stop_other_settings(bool hidden) => windows.Run(async () =>
    {
        var app = WindowThread.Make().App;
        var window = SettingsFor(app);
        try
        {
            var on = Setting<CheckBox>(window, hidden ? "Use a proxy" : "Flood protection");
            on.IsChecked = true;
            var number = Setting<TextBox>(window, hidden ? "Proxy port" : "It is a flood after this many mentions and private messages");
            var row = Assert.IsAssignableFrom<UIElement>(number.Tag);
            Assert.True(number.IsEnabled);
            Assert.Equal(Visibility.Visible, row.Visibility);
            var old = number.Text;
            number.Text = "";
            on.IsChecked = false;
            Assert.Equal(hidden ? Visibility.Collapsed : Visibility.Visible, row.Visibility);
            Assert.Equal(hidden, number.IsEnabled);
            Setting<TextBox>(window, "Your usual nick").Text = "newnick";
            Assert.True(await window.AcceptAsync(null, _ => false, text => Assert.Fail(text)));
            Assert.Equal("newnick", app.Preferences.UsualNick);
            Assert.Equal(old, (hidden ? app.Preferences.ProxyPort : app.Preferences.FloodCount).ToString(System.Globalization.CultureInfo.CurrentCulture));
        }
        finally
        {
            window.Close();
        }
    });

    [Fact]
    public Task The_accent_color_is_checked_only_for_another_color() => windows.Run(async () =>
    {
        var app = WindowThread.Make().App;
        var window = SettingsFor(app);
        try
        {
            var accent = Setting<ComboBox>(window, "Accent color");
            accent.SelectedIndex = accent.Items.Count - 1;
            Setting<TextBox>(window, "Accent color name").Text = "orangge";
            List<string> problems = [];
            Assert.False(await window.AcceptAsync(null, _ => false, problems.Add));
            Assert.Contains(Accents.Set(new Preferences(), "orangge")!, Assert.Single(problems), StringComparison.Ordinal);
            accent.SelectedIndex = 1;
            Assert.True(await window.AcceptAsync(null, _ => false, text => Assert.Fail(text)));
            Assert.True(app.Preferences.FollowsSystemAccent);
        }
        finally
        {
            window.Close();
        }
    });

    [Fact]
    public Task Reset_of_the_accent_color_stops_following_Windows() => windows.Run(() =>
    {
        var colors = new ColorsWindow(null, new() { FollowsSystemAccent = true });
        try
        {
            var list = LogicalTree(colors).OfType<RowList>().First(l => l is not MessageList);
            list.SelectedIndex = ChatColors.Every.ToList().FindIndex(c => c.Name == "accent");
            Assert.True(list.SelectedIndex >= 0);
            ButtonOf(colors, "Reset to default").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Assert.False(colors.FollowsSystemAccent);
        }
        finally
        {
            colors.Close();
        }
    });

    [Fact]
    public Task Fields_left_alone_keep_changes_made_elsewhere() => windows.Run(async () =>
    {
        var app = WindowThread.Make().App;
        var p = app.Preferences;
        var window = SettingsFor(app);
        try
        {
            var options = Options.Program.Where(o => !o.IsSecret && SettingSections.Of(o.Name) is not ("encryption" or "history" or "logs" or "uploads")).ToList();
            var changed = 0;
            foreach (var option in options)
            {
                var old = option.Read(p);
                string[] choices = option.IsSwitch ? ["on", "off"] : option.Range is { } r
                    ? [r.Least.ToString(System.Globalization.CultureInfo.InvariantCulture), r.Most.ToString(System.Globalization.CultureInfo.InvariantCulture)]
                    : [.. option.Choices];
                if (choices.FirstOrDefault(v => v != old && option.Write(p, v) is null) is not null)
                {
                    changed++;
                }
            }

            Assert.True(changed > 150);
            p.UsualNick = "outside";
            p.SpellingWords = ["hello"];
            p.ExtraLogs = ["extra.log HILIGHT"];
            p.LogDays = 20;
            p.HistoryDays = 30;
            p.EventDays = 10;
            p.HistoryMegabytes = 100;
            var wanted = options.Select(o => (o.Name, Value: o.Read(p))).ToList();
            Assert.True(await window.AcceptAsync(null, _ => false, text => Assert.Fail(text)));
            Assert.All(wanted, (item, index) => Assert.Equal(item, (options[index].Name, options[index].Read(p))));
            Assert.Equal("hello", Assert.Single(p.SpellingWords));
            Assert.Equal("extra.log HILIGHT", Assert.Single(p.ExtraLogs));
            Assert.Equal(new HistoryLimits(30, 10, 100, 20), HistoryLimits.Of(p));
        }
        finally
        {
            window.Close();
        }
    });

    [Fact]
    public Task Missing_day_and_night_themes_stay_until_changed() => windows.Run(async () =>
    {
        var app = WindowThread.Make().App;
        var p = app.Preferences;
        p.DayColorTheme = "absent day";
        p.NightColorTheme = "absent night";
        var window = SettingsFor(app);
        try
        {
            Assert.True(await window.AcceptAsync(null, _ => false, text => Assert.Fail(text)));
            Assert.Equal(("absent day", "absent night"), (p.DayColorTheme, p.NightColorTheme));
        }
        finally
        {
            window.Close();
        }
    });

    [Fact]
    public Task An_alias_removed_here_does_not_replace_other_aliases_changed_elsewhere() => windows.Run(async () =>
    {
        var app = WindowThread.Make().App;
        app.Settings.Aliases = new() { ["one"] = "/me first", ["two"] = "/me second" };
        var window = SettingsFor(app);
        try
        {
            LogicalTree(window).OfType<Pages>().Single().Open("Aliases");
            var list = Setting<RowList>(window, "Aliases");
            list.SelectedIndex = 0;
            ButtonOf(window, "Remove").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            app.Settings.Aliases["two"] = "/me changed";
            app.Settings.Aliases["three"] = "/me new";
            Assert.True(await window.AcceptAsync(null, _ => false, text => Assert.Fail(text)));
            Assert.DoesNotContain("one", app.Settings.Aliases.Keys);
            Assert.Equal("/me changed", app.Settings.Aliases["two"]);
            Assert.Equal("/me new", app.Settings.Aliases["three"]);
        }
        finally
        {
            window.Close();
        }
    });
}
