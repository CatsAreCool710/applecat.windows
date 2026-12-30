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
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using AppleCat.Core;
using AppleCat.Irc.Session;

namespace AppleCat.Tests;

public partial class DescribedTests
{
    [Fact]
    public Task A_slow_background_picture_does_not_stop_the_keyboard() => windows.Run(async () =>
    {
        var app = WindowThread.Make().App;
        var window = SettingsFor(app);
        var path = Path.Combine(Directory.CreateDirectory(app.DataFolder).FullName, "back.png");
        MakePicture(path);
        var read = Backdrops.Reader;
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var allow = new ManualResetEventSlim();
        var onWindow = false;
        Backdrops.Reader = file =>
        {
            entered.TrySetResult();
            if (window.Dispatcher.CheckAccess())
            {
                onWindow = true;
            }
            else
            {
                Assert.True(allow.Wait(TimeSpan.FromSeconds(15)));
            }

            return read(file);
        };
        try
        {
            Setting<TextBox>(window, "Background picture behind").Text = path;
            var still = Setting<TextBox>(window, "Your usual nick");
            still.Text = "newnick";
            var saving = window.AcceptAsync(null, _ => false, text => Assert.Fail(text));
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            var waiting = !saving.IsCompleted && app.Preferences.UsualNick != "newnick";
            await window.Dispatcher.InvokeAsync(() => allow.Set(), System.Windows.Threading.DispatcherPriority.Input);
            Assert.True(await saving);
            Assert.False(onWindow);
            Assert.True(waiting);
            Assert.Equal("newnick", app.Preferences.UsualNick);
            Assert.Equal(path, app.Preferences.BackgroundPicture);
        }
        finally
        {
            allow.Set();
            Backdrops.Reader = read;
            window.Close();
        }
    });

    [Fact]
    public Task OK_uses_the_finished_preview_and_a_changed_file_is_read_again() => windows.Run(async () =>
    {
        Assert.SkipWhen(Theme.IsContrast, Contrast);
        var app = WindowThread.Make().App;
        var window = SettingsFor(app);
        var path = Path.Combine(Directory.CreateDirectory(app.DataFolder).FullName, "background.png");
        MakePicture(path);
        var read = Backdrops.Reader;
        var time = Backdrops.LastWrite;
        var count = 0;
        var onWindow = false;
        Backdrops.Reader = file =>
        {
            Interlocked.Increment(ref count);
            return read(file);
        };
        Backdrops.LastWrite = file =>
        {
            onWindow |= window.Dispatcher.CheckAccess();
            return time(file);
        };
        try
        {
            var list = new MessageList { Preferences = new Preferences { BackgroundPicture = path } };
            using var source = Unseen(list, 420, 240);
            Backdrops.Show(list);
            PassUntil(() => list.Background is ImageBrush);
            var first = Assert.IsType<ImageBrush>(list.Background);
            Setting<TextBox>(window, "Background picture behind").Text = path;
            Assert.True(await window.AcceptAsync(null, _ => false, text => Assert.Fail(text)));
            Assert.Equal(1, count);
            Assert.False(onWindow);
            File.SetLastWriteTimeUtc(path, File.GetLastWriteTimeUtc(path).AddMinutes(1));
            Backdrops.Show(list);
            PassUntil(() => list.Background is ImageBrush brush && brush != first);
            Assert.NotSame(first, Assert.IsType<ImageBrush>(list.Background));
            Assert.Equal(2, count);
        }
        finally
        {
            Backdrops.Reader = read;
            Backdrops.LastWrite = time;
            window.Close();
        }
    });

    [Fact]
    public Task A_buffer_also_checks_a_picture_away_from_the_window_thread() => windows.Run(async () =>
    {
        var app = WindowThread.Make().App;
        var cats = app.Networks[0].Open("#cats", ConversationKind.Channel);
        var path = Path.Combine(Directory.CreateDirectory(app.DataFolder).FullName, "cats.png");
        MakePicture(path);
        var window = new ConversationWindow(null!, cats);
        var read = Backdrops.Reader;
        var onWindow = false;
        Backdrops.Reader = file =>
        {
            onWindow |= window.Dispatcher.CheckAccess();
            return read(file);
        };
        try
        {
            var pages = LogicalTree(window).OfType<Pages>().Single();
            ((ComboBox)pages.Fields().Single(f => f.Name == "Background picture").Field).SelectedIndex = 2;
            ((TextBox)pages.Fields().Single(f => f.Name == "Picture file").Field).Text = path;
            Assert.True(await window.AcceptAsync(text => Assert.Fail(text)));
            Assert.False(onWindow);
            Assert.Equal(path, cats.BackgroundPicture);
        }
        finally
        {
            Backdrops.Reader = read;
            window.Close();
        }
    });

    [Fact]
    public Task The_background_command_checks_the_file_like_the_window() => windows.Run(async () =>
    {
        var app = WindowThread.Make(new NetworkConfig { Name = "Net", ConnectAtStart = false }).App;
        app.Client = WindowOf(app);
        var folder = Directory.CreateDirectory(app.DataFolder).FullName;
        var notes = Path.Combine(folder, "notes.txt");
        var file = Path.Combine(folder, "picture.png");
        File.WriteAllText(notes, "Not a picture");
        MakePicture(file);
        var server = app.Networks[0].Server;
        Assert.False(await Commands.TypedAsync(app, server, "/set background_picture " + notes));
        Assert.Contains("as a picture", app.Announcer.Last, StringComparison.Ordinal);
        Assert.Empty(app.Preferences.BackgroundPicture);
        Assert.True(await Commands.TypedAsync(app, server, "/set background_picture " + file));
        Assert.Equal(file, app.Preferences.BackgroundPicture);
    });

    [Fact]
    public Task A_full_size_picture_scrolls_by_keyboard() => windows.Run(() =>
    {
        var window = PictureFor(WindowThread.Make().App, new("Cats", "Black cat", SamplePicture()))!;
        try
        {
            var full = LogicalTree(window).OfType<CheckBox>().Single(b => b.Content is "_Full size");
            var place = LogicalTree(window).OfType<ScrollViewer>().Single(s => s.Content is Image);
            ((Panel)place.Parent).Children.Remove(place);
            using var source = Unseen(place, 120, 100);
            full.IsChecked = true;
            Settle(place);
            Assert.True(place.Focusable && place.IsTabStop);
            Assert.Equal("Picture", AutomationProperties.GetName(place));
            foreach (var key in new[] { Key.PageDown, Key.Right })
            {
                WaitForKeys();
                place.RaiseEvent(new KeyEventArgs(new Held(), source, 0, key) { RoutedEvent = Keyboard.KeyDownEvent });
                Settle(place);
            }

            Assert.True(place.VerticalOffset > 0 && place.HorizontalOffset > 0);
            full.IsChecked = false;
            Assert.False(place.IsTabStop || place.Focusable);
        }
        finally
        {
            window.Close();
        }
    });

    [Fact]
    public Task A_burst_of_avatars_draws_each_list_once() => windows.Run(() =>
    {
        var (_, cats) = ManyLines();
        cats.SetPeople([new ChannelMember(new UserInfo("ann"), "@")]);
        var app = cats.Network.App;
        app.Current = cats;
        app.Preferences.ConversationTabs = TabPlace.Top;
        var window = WindowOf(app);
        var content = (FrameworkElement)window.Content;
        window.Content = null;
        using var source = Unseen(content, 1240, 800);
        Settle(content);
        var tabs = LogicalTree(content).OfType<ConversationTabs>().Single();
        var people = LogicalTree(window.Around.People).OfType<RowList>().Single();
        var rows = new[] { tabs, people, window.Split.Active.Messages }.Select(list => Enumerable.Range(0, list.Items.Count)
            .Select(list.ItemContainerGenerator.ContainerFromIndex).OfType<Row>().First()).ToList();
        var changes = new Dictionary<Row, int>();
        var descriptor = DependencyPropertyDescriptor.FromProperty(ContentControl.ContentProperty, typeof(Row));
        void Changed(object? sender, EventArgs e) => changes[(Row)sender!]++;
        foreach (var row in rows)
        {
            changes[row] = 0;
            descriptor.AddValueChanged(row, Changed);
        }

        try
        {
            for (var i = 0; i < 100; i++)
            {
                window.OnPictureCame(cats.Network);
            }

            Settle(content);
            Assert.All(changes.Values, count => Assert.Equal(1, count));
        }
        finally
        {
            foreach (var row in rows)
            {
                descriptor.RemoveValueChanged(row, Changed);
            }
        }
    });

    private sealed class PictureClient : IClientActions
    {
        public string Input { get; set; } = "";
        public IReadOnlyList<ClientAction> Actions => [];
        public string? Bind(string action, string? keys) => null;
        public List<ShownPicture> Shown { get; } = [];

        public bool ShowPicture(ShownPicture picture)
        {
            Shown.Add(picture);
            return true;
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task Show_picture_can_choose_the_second_link(bool firstHasPicture) => windows.Run(async () =>
    {
        var (_, cats) = ManyLines();
        var app = cats.Network.App;
        app.Current = cats;
        var window = WindowOf(app);
        var client = new PictureClient();
        app.Client = client;
        var line = cats.Lines[^1];
        var first = new LinkPreview("https://example.org/first", "A cat") { Image = SamplePicture() };
        var second = new LinkPreview("https://example.org/second", "", PictureText: "A black cat") { Image = SamplePicture() };
        line.Preview = firstHasPicture ? first : null;
        line.MorePictures = [second];
        await window.ShowPictureAsync(line, choices =>
        {
            Assert.True(firstHasPicture);
            Assert.Equal(2, choices.Length);
            Assert.Contains("A black cat", choices[1], StringComparison.Ordinal);
            return 1;
        });
        var shown = Assert.Single(client.Shown);
        Assert.Equal(second.Target, shown.Link);
        Assert.Equal(second.Image, shown.Image);
        Assert.Equal(second.PictureText, shown.Text);
        if (firstHasPicture)
        {
            await window.ShowPictureAsync(line, _ => null);
            Assert.Single(client.Shown);
        }
    });

    private static PictureWindow? PictureFor(ChatApp app, ShownPicture picture)
    {
        var reading = PictureWindow.ForAsync(null, app, picture);
        PassUntil(() => reading.IsCompleted);
        Assert.True(reading.IsCompletedSuccessfully);
        return reading.GetAwaiter().GetResult();
    }

    [Fact]
    public Task Avatars_and_link_cards_wait_for_the_picture_too() => windows.Run(() =>
    {
        var file = SamplePicture();
        var round = Avatar.Of(file, 24);
        Assert.NotNull(round);
        var card = LinkCards.Draw(new LinkPreview("https://example.org/cats", "Cats") { Image = file }, "https://example.org/cats");
        var cardImage = Assert.Single(card.Children.OfType<Image>());
        Assert.Null(cardImage.Source);
        Assert.Null((round.Fill as ImageBrush)?.ImageSource);
        PassUntil(() => cardImage.Source is not null && (round.Fill as ImageBrush)?.ImageSource is not null);
        Assert.True(cardImage.Source?.IsFrozen);
        Assert.True(Assert.IsType<ImageBrush>(round.Fill).ImageSource?.IsFrozen);
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task A_picture_takes_its_place_while_Windows_reads_it(bool firstHasPreview) => windows.Run(() =>
    {
        var (list, cats) = ManyLines();
        var line = cats.Lines[^1];
        var picture = new LinkPreview("https://example.org/cat", "Cat") { Image = SamplePicture() };
        if (firstHasPreview)
        {
            line.Preview = picture;
        }
        else
        {
            line.MorePictures = [picture];
        }

        var row = new MessageRow(list);
        row.Show(line);
        var panel = new StackPanel { Children = { row } };
        using var source = Unseen(panel, 520, 360);
        var image = Assert.Single(Shown<Image>(row), i => i.Cursor == Cursors.Hand);
        var height = row.ActualHeight;
        Assert.Null(image.Source);
        PassUntil(() => image.Source is not null);
        Assert.True(image.Source?.IsFrozen);
        Settle(panel);
        Assert.Equal(height, row.ActualHeight);
    });
}
