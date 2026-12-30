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
using System.Windows.Media.Imaging;
using AppleCat.Core;

namespace AppleCat.Tests;

public partial class DescribedTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task The_dialog_shows_its_own_answers_and_hints(bool hint) => windows.Run(() =>
    {
        var t = WindowThread.Make();
        var app = t.App;
        var main = WindowOf(app);
        var dialog = new PeopleSoundsWindow(main, app.DataFolder, _ => { }, app.Announcer.Answer, _ => [], (_, _) => { });
        app.Announcer.Answered += text => main.ShowAnswer(text, dialog);
        app.Preferences.ShowsStatusBar = false;
        var message = hint ? "No networks yet. New network adds one" : "No sound is selected";
        if (hint)
        {
            dialog.Hint(app.Announcer, message);
        }
        else
        {
            ButtonOf(dialog, "Remove").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }

        var line = Assert.Single(LogicalTree(dialog).OfType<TextBlock>(), t => t.Text == message);
        Assert.Equal(TextWrapping.Wrap, line.TextWrapping);
        Assert.Equal(Visibility.Visible, line.Visibility);
        Assert.Single(t.Listener.Take());
        dialog.Close();
    });

    [Theory]
    [InlineData(320)]
    [InlineData(640)]
    public Task An_answer_as_long_as_the_bar_leaves_the_name_of_the_sound(double width) => windows.Run(() =>
    {
        var app = WindowThread.Make().App;
        app.Preferences.ShowsStatusBar = true;
        var main = WindowOf(app);
        var (answer, caption) = main.Feedback;
        caption.Text = "Channel message";
        var content = Assert.IsAssignableFrom<FrameworkElement>(main.Content);
        main.Content = null;
        using var source = Unseen(content, width, 400);
        var before = caption.ActualWidth;
        Assert.True(before > 50);
        var text = "What went wrong\n" + new string('x', 320);
        main.ShowAnswer(text, null);
        content.UpdateLayout();
        Assert.Equal(before, caption.ActualWidth);
        var origin = caption.TransformToAncestor(content).Transform(new Point());
        Assert.InRange(origin.X, 0, width - caption.ActualWidth + 1);
        Assert.Equal(text, answer.ToolTip);
    });

    [Fact]
    public Task The_name_of_the_sound_expires_but_the_answer_waits() => windows.Run(() =>
    {
        var app = WindowThread.Make().App;
        app.Preferences.ShowsStatusBar = true;
        var main = WindowOf(app);
        var (answer, caption) = main.Feedback;
        main.ShowAnswer("Already open", null);
        caption.Text = "Channel message";
        main.CheckCaption(Environment.TickCount64 + 60_000);
        Assert.Empty(caption.Text);
        Assert.Equal("Already open", answer.Text);
        Assert.Equal("Already open", answer.ToolTip);
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Only_a_key_that_did_something_takes_away_the_previous_answer(bool inDialog) => windows.Run(() =>
    {
        var app = WindowThread.Make().App;
        app.Preferences.ShowsStatusBar = true;
        var main = WindowOf(app);
        var dialog = inDialog ? new TextWindow(main, "Sound", "Choose a sound") : null;
        Window window = dialog is null ? main : dialog;
        using var source = Unseen(new Border(), 40, 40);
        void Answer() => main.ShowAnswer("Already open", dialog);
        Answer();
        var line = inDialog ? Assert.Single(LogicalTree(window).OfType<TextBlock>(), one => one.Text == "Already open") : main.Feedback.Answer;
        void Press(Key key)
        {
            var args = new KeyEventArgs(new Held(), source, 0, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent };
            window.RaiseEvent(args);
            System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        }

        window.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.F18)
            {
                Answer();
            }

            e.Handled = e.Key is Key.F18 or Key.F19;
        };

        Press(Key.F17);
        Assert.Equal("Already open", line.Text);
        Press(Key.F18);
        Assert.Equal("Already open", line.Text);
        Press(Key.F19);
        Assert.Empty(line.Text);
        Assert.Null(line.ToolTip);
        dialog?.Close();
    });

    [Theory]
    [InlineData("list")]
    [InlineData("screen")]
    [InlineData("help")]
    [InlineData("page")]
    [InlineData("picture")]
    [InlineData("log")]
    [InlineData("text")]
    public Task A_window_with_its_own_taskbar_button_is_separate_until_the_main_window_closes(string kind) => windows.Run(() =>
    {
        var app = WindowThread.Make().App;
        var main = WindowOf(app);
        var picture = new ShownPicture("Cats", "A black cat", SamplePicture());
        Dialog page = kind switch
        {
            "list" => new ListWindow(main, SampleList()),
            "screen" => new ScreenWindow(main, SampleScreen()),
            "help" => new HelpWindow(main, "Help", "About help", _ => { }),
            "page" => new PageWindow(main, app, "Commands", "What you can type"),
            "picture" => new PictureWindow(main, app, picture, (BitmapSource)Pictures.Decode(picture.Image, 2560)!),
            "log" => new RawWindow(main, app),
            _ => new TextWindow(main, "Read", "A message").Separate(main),
        };
        Assert.True(page.ShowInTaskbar);
        Assert.Null(page.Owner);
        var closed = false;
        page.Closed += (_, _) => closed = true;
        main.CloseWindows();
        Assert.True(closed);
        main.CloseWindows();
    });

    [Fact]
    public Task A_text_to_read_in_a_dialog_stays_with_it() => windows.Run(() =>
    {
        var main = WindowOf(WindowThread.Make().App);
        var text = new TextWindow(main, "Read", "A message");
        Assert.False(text.ShowInTaskbar);
        text.Close();
    });
}
