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
using System.Windows.Media;
using System.Windows.Threading;
using AppleCat.Core;
using AppleCat.Core.Tests;

namespace AppleCat.Tests;

public partial class DescribedTests
{
    private static Dialog ForRoom(string what, ChatApp app) => what switch
    {
        "Setup" => new SetupWindow(null!, app),
        "Settings" => new SettingsWindow(null!, app.Preferences, [], (_, _, _) => { }, app: app),
        "Networks" => new NetworksWindow(null!, app),
        "Go to" => new GoToWindow(null!, app),
        "Themes" => new ColorThemesWindow(null, app.DataFolder, app.Preferences),
        "Find" => new FindSettingWindow(null, [new("Speech", "Speech, What is spoken", new FieldCheckBox())]),
        "Shortcuts" => new BindChoiceWindow(null, []),
        "Import" => new ImportWindow(null, app, Importing.Read("N=Example\nS=irc.example.org/6697\nJ=#cats\n")),
        "History" => new SavedHistoryWindow(null, app),
        "Logs" => new ImportLogsWindow(null, app),
        "Own buffer" => new OwnBufferWindow(null!, app, null, app.Networks[0].Open("#cats", ConversationKind.Channel)),
        "Emoji" => new EmojiWindow(null, "Emoji", SkinTone.None),
        "People" => new PeopleSoundsWindow(null, app.DataFolder, _ => { }, _ => { }, _ => ["ann"], (_, _) => { }),
        "Bookmarks" => new BookmarksWindow(null, app),
        "Scripts" => new ScriptsWindow(null!, app),
        "Editor" => Editor(app),
        _ => throw new ArgumentException(what),
    };

    private static FrameworkElement PartsOf(Dialog window)
    {
        var content = (FrameworkElement)window.Content!;
        window.Content = null;
        content.LayoutTransform = Transform.Identity;
        return content;
    }

    [Theory]
    [InlineData("Setup")]
    [InlineData("Settings")]
    [InlineData("Networks")]
    [InlineData("Go to")]
    [InlineData("Themes")]
    [InlineData("Find")]
    [InlineData("Shortcuts")]
    [InlineData("Import")]
    [InlineData("History")]
    [InlineData("Logs")]
    [InlineData("Own buffer")]
    [InlineData("Emoji")]
    [InlineData("People")]
    public Task Labels_boxes_and_buttons_fit_in_a_narrow_window(string what) => windows.Run(() =>
    {
        var window = ForRoom(what, WindowThread.Make().App);
        var content = PartsOf(window);
        try
        {
            using var source = Unseen(content, 320, 500);
            var pages = Shown<Pages>(content).FirstOrDefault();
            var cut = new List<string>();
            for (var i = 0; i < (pages?.Count ?? 1); i++)
            {
                var page = pages?.Select(i) ?? what;
                content.Measure(new Size(320, 500));
                content.Arrange(new Rect(0, 0, 320, 500));
                content.UpdateLayout();
                foreach (var field in Shown<Control>(content).Where(c => c is FieldLabel or FieldText or FieldButton or FieldCheckBox or FieldChoice or RowList))
                {
                    if (field.Visibility == Visibility.Visible && field.ActualWidth > 0 && field.TransformToAncestor(content).Transform(new Point(field.ActualWidth, 0)).X > 320)
                    {
                        cut.Add($"{page}, {field.GetType().Name} {NameOf(field)}");
                    }
                }
            }

            Assert.Empty(cut);
        }
        finally
        {
            window.Close();
        }
    });

    [Fact]
    public Task The_whole_label_of_a_setting_wraps() => windows.Run(() =>
    {
        var form = new Form { MinWidth = 0 };
        form.AddText("A long _name for a setting that says what happens when the field is left empty", "");
        using var source = Unseen(form, 225, 300);
        var label = Assert.Single(Shown<FieldLabel>(form));
        Assert.True(label.ActualHeight > 2 * label.FontSize);
        Assert.Equal(TextWrapping.Wrap, Assert.Single(Shown<AccessText>(label)).TextWrapping);
    });

    [Theory]
    [InlineData("Logs", false)]
    [InlineData("Logs", true)]
    [InlineData("Bookmarks", false)]
    [InlineData("Bookmarks", true)]
    [InlineData("Scripts", false)]
    [InlineData("Scripts", true)]
    [InlineData("Editor", false)]
    [InlineData("Editor", true)]
    public Task A_short_dialog_leaves_room_above_the_buttons(string what, bool large) => windows.Run(() =>
    {
        var usual = Theme.Preferences;
        Theme.Use(new Preferences { HasLargeTargets = large });
        var window = ForRoom(what, WindowThread.Make().App);
        var content = PartsOf(window);
        try
        {
            // 1280 by 600 at 400 percent.
            using var source = Unseen(content, 320, 150);
            var row = Shown<WrapPanel>(content).Last(p => p.Children.OfType<Button>().Any(b => b.IsCancel));
            var grid = Assert.IsAssignableFrom<Grid>(row.Parent);
            var body = (FrameworkElement)grid.Children[0];
            Assert.True(body.ActualHeight >= 64, $"Only {body.ActualHeight} left above the buttons");
            var last = row.Children.OfType<Button>().Last();
            last.BringIntoView();
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            content.UpdateLayout();
            var lower = last.TransformToAncestor(content).Transform(new Point(0, last.ActualHeight)).Y;
            Assert.InRange(lower, last.ActualHeight - 1, 151);
        }
        finally
        {
            window.Close();
            Theme.Use(usual);
        }
    });

    [Fact]
    public Task The_buttons_stay_at_hand_beside_a_long_list_of_networks() => windows.Run(() =>
    {
        var app = WindowThread.Make().App;
        for (var i = 0; i < 90; i++)
        {
            app.AddNetwork(new NetworkConfig { Name = $"Network {i}", ConnectAtStart = false });
        }

        var window = new NetworksWindow(null!, app);
        var content = PartsOf(window);
        using var source = Unseen(content, 820, 550);
        var list = Assert.Single(Shown<RowList>(content));
        Assert.True(list.Items.Count >= 90);
        var shown = Enumerable.Range(0, list.Items.Count).Count(i => list.ItemContainerGenerator.ContainerFromIndex(i) is not null);
        Assert.InRange(shown, 1, list.Items.Count - 1);
        Assert.Equal(ResizeMode.CanResize, window.ResizeMode);
        list.ScrollIntoView(list.Items[^1]);
        content.UpdateLayout();
        var connect = Shown<Button>(content).First(b => b.Content as string == "_Connect");
        Assert.InRange(connect.TransformToAncestor(content).Transform(new Point()).Y, 0, 500);
        window.Close();
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task The_buttons_are_below_the_list_on_a_short_narrow_screen(bool large) => windows.Run(() =>
    {
        var usual = Theme.Preferences;
        Theme.Use(new Preferences { HasLargeTargets = large });
        try
        {
            var window = new NetworksWindow(null!, WindowThread.Make().App);
            var content = PartsOf(window);
            using var source = Unseen(content, 320, 150);
            var list = Assert.Single(Shown<RowList>(content));
            var connect = Shown<Button>(content).First(b => b.Content as string == "_Connect");
            var bottom = list.TransformToAncestor(content).Transform(new Point(0, list.ActualHeight)).Y;
            var top = connect.TransformToAncestor(content).Transform(new Point()).Y;
            Assert.True(top >= bottom, $"Connect at {top} overlaps the list ending at {bottom}");
            foreach (var button in new[] { connect, Shown<Button>(content).First(b => b.Content as string == "Move do_wn") })
            {
                button.BringIntoView();
                Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                content.UpdateLayout();
                var origin = button.TransformToAncestor(content).Transform(new Point());
                Assert.InRange(origin.Y, -1, 151 - button.ActualHeight);
            }

            window.Close();
        }
        finally
        {
            Theme.Use(usual);
        }
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task A_dialog_that_moves_to_a_larger_screen_can_grow(bool resizable) => windows.Run(() =>
    {
        var first = new Size(800, 500);
        var next = new Size(1600, 1000);
        Assert.Equal(first, Dialog.Limits(first, next, resizable, loaded: false));
        Assert.Equal(resizable ? new Size(double.PositiveInfinity, double.PositiveInfinity) : next, Dialog.Limits(first, next, resizable, loaded: true));
    });

    [Fact]
    public Task Larger_buttons_change_while_the_window_is_open() => windows.Run(() =>
    {
        var usual = Theme.Preferences;
        try
        {
            Theme.Use(new Preferences { HasLargeTargets = false });
            Control[] all = [new FieldButton(), new FieldCheckBox(), new FieldChoice()];
            var together = new StackPanel();
            foreach (var control in all)
            {
                control.Style = new Style(control.GetType()) { Setters = { new Setter(FrameworkElement.MinHeightProperty, 29d) } };
                together.Children.Add(control);
            }

            // App-wide changes go to the windows of the application. Keep their logical tree intact.
            var window = new Dialog(null, "Buttons") { Content = together };
            together.Measure(new Size(300, 200));
            Assert.All(all, control => Assert.Equal(29, control.MinHeight));
            Theme.Use(new Preferences { HasLargeTargets = true });
            together.UpdateLayout();
            Assert.All(all, control => Assert.Equal(44, control.MinHeight));
            Theme.Use(new Preferences { HasLargeTargets = false });
            together.UpdateLayout();
            Assert.All(all, control => Assert.Equal(29, control.MinHeight));
            window.Close();
        }
        finally
        {
            Theme.Use(usual);
        }
    });
}
