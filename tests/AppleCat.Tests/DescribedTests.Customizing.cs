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

using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;
using AppleCat.Core;
using AppleCat.Irc.Text;
using Xunit;

namespace AppleCat.Tests;

public partial class DescribedTests
{
    [Fact]
    public Task A_size_set_by_command_can_be_changed_to_the_next_one() => windows.Run(async () =>
    {
        var t = WindowThread.Make();
        var p = t.App.Preferences;
        p.MessageSize = p.BoxSize = p.TreeSize = p.NickListSize = p.LineHeight = 120;
        var settings = SettingsFor(t.App);
        try
        {
            foreach (var label in new[] { "Text size of messages", "Text size of the message box", "Text size of the buffer list", "Line height" })
            {
                var size = Setting<ComboBox>(settings, label);
                Assert.Equal(1.2.ToString("P0", CultureInfo.CurrentCulture), size.SelectedItem);
                size.SelectedItem = 1.25.ToString("P0", CultureInfo.CurrentCulture);
            }

            Assert.True(await settings.AcceptAsync(null, _ => false, text => Assert.Fail(text)));
            Assert.Equal((125, 125, 125, 125, 120), (p.MessageSize, p.BoxSize, p.TreeSize, p.LineHeight, p.NickListSize));
        }
        finally
        {
            settings.Close();
        }
    });

    [Fact]
    public Task Setup_shows_the_actual_size_between_two_choices() => windows.Run(() =>
    {
        var app = WindowThread.Make().App;
        app.Preferences.TextScale = 1.2;
        var setup = new SetupWindow(null!, app);
        try
        {
            var size = Assert.Single(LogicalTree(setup).OfType<ComboBox>(), c => AutomationProperties.GetName(c) == "Text size");
            Assert.Equal(1.2.ToString("P0", CultureInfo.CurrentCulture), size.SelectedItem);
            size.SelectedIndex++;
            Assert.Equal(1.25.ToString("P0", CultureInfo.CurrentCulture), size.SelectedItem);
        }
        finally
        {
            setup.Close();
        }
    });

    [Fact]
    public Task A_saved_line_height_between_choices_still_follows_spacing() => windows.Run(() =>
    {
        var app = WindowThread.Make().App;
        app.Preferences.LineHeight = 120;
        var settings = SettingsFor(app);
        try
        {
            var spacing = NetworkField<ComboBox>(settings, "Space");
            var height = Setting<ComboBox>(settings, "Line height");
            foreach (var density in new[] { Density.Relaxed, Density.Compact, Density.Normal })
            {
                var p = new Preferences();
                Densities.Apply(p, density);
                spacing.SelectedIndex = (int)density;
                Assert.Equal((p.LineHeight / 100.0).ToString("P0", CultureInfo.CurrentCulture), height.SelectedItem);
            }

            height.SelectedItem = 1.2.ToString("P0", CultureInfo.CurrentCulture);
            Assert.Equal((int)Density.Custom, spacing.SelectedIndex);
        }
        finally
        {
            settings.Close();
        }
    });

    [Fact]
    public Task The_pattern_for_messages_can_show_just_the_hour() => windows.Run(async () =>
    {
        var app = WindowThread.Make().App;
        app.Preferences.TimeFormat = TimeFormat.Custom;
        var settings = SettingsFor(app);
        try
        {
            Setting<TextBox>(settings, "Custom pattern, such as HH").Text = "H";
            Assert.True(await settings.AcceptAsync(null, _ => false, text => Assert.Fail(text)));
            Assert.Equal("H", app.Preferences.TimePattern);
        }
        finally
        {
            settings.Close();
        }
    });

    [Fact]
    public Task A_custom_log_name_starts_with_the_chosen_way_of_splitting() => windows.Run(() =>
    {
        var settings = SettingsFor(WindowThread.Make().App);
        try
        {
            var split = Setting<ComboBox>(settings, "Separate log files");
            var period = Setting<ComboBox>(settings, "Start a new file");
            foreach (var way in Enum.GetValues<LogSplit>())
            {
                foreach (var every in Enum.GetValues<LogPeriod>())
                {
                    split.SelectedIndex = (int)way;
                    period.SelectedIndex = (int)every;
                    split.SelectedIndex = 3;
                    var name = Setting<TextBox>(settings, "File name pattern");
                    Assert.Equal(LogStyle.NameFor(way, every, LogFolders.Network), name.Text);
                }
            }
        }
        finally
        {
            settings.Close();
        }
    });

    [Theory]
    [InlineData("")]
    [InlineData("ann")]
    public Task Automatic_is_for_a_nick_whose_color_can_be_removed(string nick) => windows.Run(() =>
    {
        var t = WindowThread.Make();
        var color = new NickColorWindow(null, t.Network, nick);
        try
        {
            var all = LogicalTree(color).ToList();
            var name = Assert.Single(all.OfType<TextBox>().Select(AutomationProperties.GetName), s => s.StartsWith("Color name", StringComparison.Ordinal));
            Assert.Equal(nick.Length > 0, name.Contains("blank for automatic", StringComparison.Ordinal));
            Assert.Equal(nick.Length > 0, all.OfType<Button>().Any(b => Equals(b.Content, "_Automatic")));
        }
        finally
        {
            color.Close();
        }
    });

    [Fact]
    public Task Friends_can_be_checked_without_Windows_notifications() => windows.Run(async () =>
    {
        var app = WindowThread.Make().App;
        app.Preferences.ShowsNotifications = false;
        var settings = SettingsFor(app);
        try
        {
            Setting<TextBox>(settings, "On servers that don't tell").Text = "8";
            Setting<TextBox>(settings, "And ask whether friends").Text = "14";
            Assert.True(await settings.AcceptAsync(null, _ => false, text => Assert.Fail(text)));
            Assert.Equal((8, 14), (app.Preferences.FriendCheckMinutes, app.Preferences.FriendWhoisMinutes));
        }
        finally
        {
            settings.Close();
        }
    });

    [Fact]
    public Task A_network_can_read_levels_of_its_own() => windows.Run(() =>
    {
        var t = WindowThread.Make(TwoServers());
        t.App.Preferences.SpokenLevels = Levels.Public;
        var config = t.Network.Config.Copy();
        var network = new NetworkEditor(null!, t.App, config, false);
        try
        {
            var spoken = NetworkField<TextBox>(network, "Spoken levels");
            Assert.Equal(LevelText.Write(Levels.Public), spoken.Text);
            spoken.Text = LevelText.Write(Levels.Joins);
            network.ApplySettings();
            Assert.Equal(Levels.Joins, config.AlsoSpoken);
            Assert.Equal(Levels.Public, config.Unspoken);
        }
        finally
        {
            network.Close();
        }
    });

    [Fact]
    public Task Change_without_an_alias_does_not_ask_for_a_new_one() => windows.Run(() =>
    {
        var app = WindowThread.Make().App;
        List<string> answers = [];
        var settings = new SettingsWindow(null!, app.Preferences, [], (_, _, _) => { }, answers.Add, app.DataFolder, app: app);
        try
        {
            List<string> asked = [];
            settings.AskAlias = (_, title, _, _) =>
            {
                asked.Add(title);
                return null;
            };
            var aliases = Setting<RowList>(settings, "Aliases, names");
            aliases.SelectedIndex = -1;
            var button = Assert.Single(Under(FormOf(aliases)).OfType<Button>(), b => Equals(b.Content, "_Change…"));
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Empty(asked);
            Assert.Contains("Nothing selected", answers);
        }
        finally
        {
            settings.Close();
        }
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Showing_the_extra_fields_leaves_each_access_key_a_single_target(bool picture) => windows.Run(() =>
    {
        var t = WindowThread.Make();
        var room = t.Network.Open("#cats", ConversationKind.Channel);
        Window window = picture ? new ConversationWindow(null!, room) : SettingsFor(t.App);
        try
        {
            var choice = NetworkField<ComboBox>(window, picture ? "Background picture" : "Copy messages as");
            choice.SelectedIndex = choice.Items.Count - 1;
            var form = Under(FormOf(choice)).ToList();
            var labels = form.OfType<FieldLabel>().Select(f => (string)f.Content).Where(s => s.Contains('_')).ToList();
            var same = labels.GroupBy(s => char.ToUpperInvariant(s[s.IndexOf('_') + 1])).Where(group => group.Count() > 1);
            Assert.Empty(same.SelectMany(group => group));
        }
        finally
        {
            window.Close();
        }
    });

    [Fact]
    public Task The_buffer_number_hint_uses_digits() => windows.Run(() =>
    {
        var t = WindowThread.Make();
        var window = new ConversationWindow(null!, t.Network.Open("ann", ConversationKind.Chat));
        try
        {
            var field = NetworkField<TextBox>(window, "Window number (0 for the next free one)");
            var help = string.Join(" ", Under(FormOf(field)).OfType<TextBox>().Where(c => c.IsReadOnly).Select(c => c.Text));
            Assert.DoesNotContain("Alt+Q", help, StringComparison.Ordinal);
            Assert.Contains("Alt+Shift+1", help, StringComparison.Ordinal);
        }
        finally
        {
            window.Close();
        }
    });

    [Fact]
    public Task Windows_changes_only_redraw_the_look_once_when_it_changes() => windows.Run(async () =>
    {
        var count = 0;
        void Count() => count++;
        Theme.Changed += Count;
        try
        {
            for (var i = 0; i < 5; i++)
            {
                Theme.WindowsChanged();
            }

            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Equal(0, count);
            var accent = Accents.System == Rgb.From(0x773322) ? Rgb.From(0x224466) : Rgb.From(0x773322);
            for (var i = 0; i < 5; i++)
            {
                Theme.WindowsChanged(accent);
            }

            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Equal(1, count);
            Assert.Equal(accent, Accents.System);
        }
        finally
        {
            Theme.Changed -= Count;
            Theme.Use(new Preferences());
        }
    });

    [Fact]
    public Task The_menus_stay_until_their_keys_change() => windows.Run(() =>
    {
        var t = WindowThread.Make();
        var room = t.App.Current = t.Network.Server;
        var window = WindowOf(t.App);
        var line = new ChatLine(t.App.Wording) { Kind = LineKind.Message, Text = "one", Time = t.App.Clock.GetUtcNow() };
        object First() => window.MenusFor(room, line, "ann").First().Items[0];
        window.UseLook();
        var first = First();
        window.UseLook();
        Assert.Same(first, First());
        t.App.Preferences.Keys["bold"] = "F9";
        window.UseLook();
        Assert.NotSame(first, First());
        Assert.Equal("bold", ((IClientActions)window).ActionWith("F9")?.Name);
    });

    [Fact]
    public Task A_field_keeps_one_emoji_layer_when_it_comes_back() => windows.Run(async () =>
    {
        Assert.SkipWhen(Theme.IsContrast, Contrast);
        Theme.Use(new Preferences { ColorsEmoji = true });
        var field = new FieldText { Text = "cat \U0001F638" };
        var panel = new AdornerDecorator { Child = field };
        using var source = Unseen(panel, 300, 80);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        var layer = AdornerLayer.GetAdornerLayer(field)!;
        var first = Assert.IsType<EmojiOver>(Assert.Single(layer.GetAdorners(field)!));
        for (var i = 0; i < 20; i++)
        {
            panel.Child = null;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            panel.Child = field;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        }

        field.CaretIndex = 1;
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Assert.Same(first, Assert.Single(layer.GetAdorners(field)!));
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task All_the_themes_fit_their_mentions_as_well_as_the_selected_row(bool strong) => windows.Run(() =>
    {
        Assert.SkipWhen(Theme.IsContrast, Contrast);
        foreach (var theme in ColorThemes.Own)
        {
            var p = new Preferences { ColorTheme = theme, HasHighContrast = strong };
            Theme.Use(p);
            var colors = WindowColors.Of(p, false);
            var fit = Theme.FitOf(p);
            foreach (var row in new[] { colors.Back, colors.Mention, colors.Selected, colors.Shade })
            {
                void Check(Color text) => Assert.True(Readable.Contrast(text, Readable.From(row)) >= fit.Contrast,
                    $"{theme.Name}, {text} on {row}");

                Check(Readable.From(colors.Text));
                Check(Readable.From(colors.Dim));
                Assert.True(Readable.Contrast(Readable.From(colors.Line), Readable.From(row)) >= 3, theme.Name);
                foreach (var color in ChatColors.All)
                {
                    Check(((SolidColorBrush)Application.Current.Resources[Theme.Chat(color.Name)]).Color);
                }

                for (var i = 0; i < 99; i++)
                {
                    Check(Readable.ForNick("nick" + i, fit.Background, fit.Contrast));
                    var text = new Run("cat");
                    MessageRow.Dress(text, new TextStyle(Foreground: TextColor.Numbered(i)), p);
                    Check(((SolidColorBrush)text.Foreground).Color);
                }
            }
        }
    });

    [Theory]
    [InlineData("message")]
    [InlineData("nick")]
    [InlineData("sample")]
    public Task Text_that_fits_gray_keeps_showing_on_white_too(string what) => windows.Run(() =>
    {
        Assert.SkipWhen(Theme.IsContrast, Contrast);
        var t = WindowThread.Make();
        var p = t.App.Preferences;
        p.Colors["background"] = "#FFFFFF";
        p.Colors["window_text"] = "#000000";
        p.Colors["selected"] = "#757575";
        Assert.Null(t.Network.SetNickColor("ann", "#FFFFFF"));
        Theme.Use(p);
        var sample = new NickColorWindow(null, t.Network, "ann");
        try
        {
            var text = new Run("cat");
            MessageRow.Dress(text, new TextStyle(Foreground: TextColor.Numbered(0)), p);
            var brush = what switch
            {
                "nick" => ConversationColors.OfNick(t.Network, "ann", false, p),
                "sample" => Assert.Single(LogicalTree(sample).OfType<TextBlock>(), b => b.Text == "What it looks like").Foreground,
                _ => text.Foreground,
            };
            var color = Assert.IsType<SolidColorBrush>(brush).Color;
            Assert.True(Readable.Contrast(color, Readable.From(Theme.Colors.Selected)) >= Readable.Enough);
            Assert.True(Readable.Contrast(color, Readable.From(Theme.Colors.Back)) >= Readable.Enough);
        }
        finally
        {
            sample.Close();
        }
    });
}
