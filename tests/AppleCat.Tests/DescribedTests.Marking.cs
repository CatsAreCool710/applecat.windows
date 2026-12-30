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
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using AppleCat.Core;
using AppleCat.Core.Tests;
using AppleCat.Irc.Protocol;
using AppleCat.Irc.Session;

namespace AppleCat.Tests;

/// <summary>Emoji in color, words that were found, and the marks beside the scroll bar.</summary>
public partial class DescribedTests
{
    /// <summary>How many points of a part have a color, and not only a shade of gray. With APPLECAT_DUMP it is kept as a picture too.</summary>
    private static int Colored(FrameworkElement part, string name)
    {
        const int scale = 2;
        var (width, height) = ((int)part.RenderSize.Width * scale, (int)part.RenderSize.Height * scale);
        var picture = new RenderTargetBitmap(width, height, 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        picture.Render(part);
        if (Environment.GetEnvironmentVariable("APPLECAT_DUMP") is { Length: > 0 } file)
        {
            using var to = File.Create(Path.Combine(Path.GetDirectoryName(file)!, name + ".png"));
            new PngBitmapEncoder { Frames = { BitmapFrame.Create(picture) } }.Save(to);
        }

        var points = new byte[width * height * 4];
        picture.CopyPixels(points, width * 4, 0);
        return points.Chunk(4).Count(p => p[3] > 200 && Math.Max(p[0], Math.Max(p[1], p[2])) - Math.Min(p[0], Math.Min(p[1], p[2])) > 90);
    }

    private static List<string> LookAtMarking()
    {
        List<string> wrong = [];
        void Is(object? wanted, object? got, string what)
        {
            if (!Equals(wanted, got))
            {
                wrong.Add($"{what}: {got} and not {wanted}");
            }
        }

        // The usual background of a field is part of what is looked at.
        Theme.Use(new Preferences { Theme = ThemeChoice.Light });
        foreach (var emoji in new[] { "😀", "❤️", "👍🏽", "👨‍👩‍👧", "🏳️‍🌈", "👩🏽‍⚕️" })
        {
            if (ColorEmoji.Of(emoji, Colors.White) is null)
            {
                wrong.Add($"{emoji} has no colors");
            }
        }

        Is(null, ColorEmoji.Of("a", Colors.White), "a letter");

        const string text = "hi 😀, 👍🏽!";
        var block = new EmojiBlock { Shown = text, FontSize = 20 };
        Is(2, block.Inlines.OfType<InlineUIContainer>().Count(), "emoji in a text");
        Is(text, UIElementAutomationPeer.CreatePeerForElement(block).GetName(), "what a screen reader gets");
        var plain = new EmojiBlock { Shown = "hi", FontSize = 20 };
        using (Unseen(new StackPanel { Children = { block, plain } }, 400, 100))
        {
            Is(plain.ActualHeight, block.ActualHeight, "the height of a line with emoji");
        }

        Theme.Use(new Preferences { Theme = ThemeChoice.Light, ColorsEmoji = false });
        block.Shown = text;
        Is(0, block.Inlines.OfType<InlineUIContainer>().Count(), "emoji of a text that was there before they lost their color");
        Is(0, new EmojiBlock { Shown = text }.Inlines.OfType<InlineUIContainer>().Count(), "emoji without color");

        foreach (var theme in new[] { ThemeChoice.Light, ThemeChoice.Dark })
        {
            Theme.Use(new Preferences { Theme = theme });
            wrong.AddRange(LookAtField(theme.ToString()));
            wrong.AddRange(LookAtMarks(theme));
        }

        Theme.Use(new Preferences { Theme = ThemeChoice.Light });
        return wrong;
    }

    [Fact]
    public Task Tab_says_that_there_is_nothing_more_before_it_leaves_the_box() => windows.Run(() =>
    {
        var t = WindowThread.Make();
        var where = t.App.Networks[0].Open("#cats", ConversationKind.Channel);
        where.SetPeople([new ChannelMember(new UserInfo("ann"), ""), new ChannelMember(new UserInfo("bob"), ""), new ChannelMember(new UserInfo("bobby"), "")]);
        var box = new WriteBox(t.App);
        box.Show(where);
        using var source = Unseen(box, 430, 100);
        // What is said, or nothing when Tab goes on to the next control.
        string[] Tab(string? typed = null)
        {
            if (typed is not null)
            {
                box.Text = typed;
                box.CaretIndex = typed.Length;
            }

            t.Listener.Take();
            var tab = new KeyEventArgs(new Held(), source, 0, Key.Tab) { RoutedEvent = Keyboard.PreviewKeyDownEvent };
            box.RaiseEvent(tab);
            var said = t.Listener.Take();
            Assert.Equal(tab.Handled, said.Length > 0);
            return [.. said.Select(l => l.TrimStart('!', ' '))];
        }

        // The same once more says it once more.
        for (var i = 0; i < 2; i++)
        {
            Assert.Equal(["highlight_word"], Tab("/beep hi"));
            Assert.Equal("/beep highlight_word ", box.Text);
            Assert.Equal(["No more matches"], Tab());
            Assert.Equal("/beep highlight_word ", box.Text);
        }

        Assert.Empty(Tab());

        // What can follow comes first.
        Assert.Equal(["tab_completion"], Tab("/set tab_comp"));
        Assert.Contains(Assert.Single(Tab()), new[] { "on", "off" });

        // Several are gone through, and a word that fits nothing stays as it was.
        Assert.Equal(["ann"], Tab("hi an"));
        Assert.Equal(["No more matches"], Tab());
        Assert.Empty(Tab());
        Assert.Equal(["bob", "bobby", "bob"], [.. Tab("hi bo"), .. Tab(), .. Tab()]);
        Assert.Equal(["No match"], Tab("hi zz"));
        Assert.Empty(Tab());
        Assert.Empty(Tab("hello "));
        Assert.Empty(Tab(""));
    });

    [Fact]
    public Task Only_suggestions_that_fit_are_made_and_all_can_be_reached() => windows.Run(async () =>
    {
        var app = WindowThread.Make().App;
        var where = app.Networks[0].Open("#cats", ConversationKind.Channel);

        // Every third has a letter that is drawn higher than the others.
        where.SetPeople([.. Enumerable.Range(0, 300).Select(i => new ChannelMember(new UserInfo($"ann{i:000}{(i % 3 == 0 ? "\u0e35\u0e49\u0302\u0323" : "")}"), ""))]);
        var box = new WriteBox(app);
        box.Show(where);
        var found = Assert.IsType<Completion>(Completion.Suggest(where, "@an", 3));
        var inside = box.Choices.Fill(found);
        var list = inside.Children.OfType<ListBox>().Single();
        inside.Measure(new Size(360, 240));
        inside.Arrange(new Rect(0, 0, 360, 240));
        inside.UpdateLayout();
        var made = Enumerable.Range(0, list.Items.Count).Count(i => list.ItemContainerGenerator.ContainerFromIndex(i) is not null);
        Assert.InRange(made, 5, 25);
        for (var i = 0; i < list.Items.Count + 1; i++)
        {
            Assert.True(box.Choices.Move(1));
            inside.UpdateLayout();
            Assert.NotNull(list.ItemContainerGenerator.ContainerFromIndex(list.SelectedIndex));
        }

        Assert.Equal(0, box.Choices.Chosen);

        // A letter only asks for the list. It is drawn when nothing else is to do, or when it is used.
        box.Choices.Show(Completion.Suggest(where, "@ann1", 5));
        Assert.Equal((true, -1), (box.Choices.IsOpen, box.Choices.Chosen));
        box.Choices.Move(1);
        Assert.StartsWith("ann1", (string)list.SelectedItem, StringComparison.Ordinal);
        box.Choices.Show(Completion.Suggest(where, "@ann2", 5));
        box.Choices.Hide();
        await Dispatcher.Yield(DispatcherPriority.ContextIdle);
        Assert.False(box.Choices.IsOpen);
    });

    [Fact]
    public Task A_suggestion_does_not_take_the_keyboard_from_the_box() => windows.Run(() =>
    {
        var app = WindowThread.Make().App;
        var where = app.Networks[0].Open("#cats", ConversationKind.Channel);
        where.SetPeople([new ChannelMember(new UserInfo("ann"), ""), new ChannelMember(new UserInfo("anna"), "")]);
        var box = new WriteBox(app);
        box.Show(where);
        box.Text = "@an";
        var found = Assert.IsType<Completion>(Completion.Suggest(where, box.Text, box.Text.Length));
        var inside = box.Choices.Fill(found);
        var list = inside.Children.OfType<ListBox>().Single();
        var scope = new StackPanel { Children = { box } };
        FocusManager.SetIsFocusScope(scope, true);
        FocusManager.SetFocusedElement(scope, box);
        using var source = Unseen(scope, 430, 230);
        inside.Measure(new Size(360, 240));
        inside.Arrange(new Rect(0, 0, 360, 240));
        inside.UpdateLayout();
        var row = Assert.IsType<ListBoxItem>(list.ItemContainerGenerator.ContainerFromIndex(0));
        Assert.False(row.Focusable);
        Assert.True(!VirtualizingPanel.GetIsVirtualizing(list) || VirtualizingPanel.GetScrollUnit(list) == ScrollUnit.Pixel);
        var down = new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = Mouse.PreviewMouseDownEvent };
        row.RaiseEvent(down);
        var up = new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = Mouse.PreviewMouseUpEvent };
        row.RaiseEvent(up);
        Assert.True(up.Handled);
        Assert.Equal(found.Text, box.Text);
        Assert.StartsWith("@ann", box.Text, StringComparison.Ordinal);
        Assert.Same(box, FocusManager.GetFocusedElement(scope));
    });

    [Fact]
    public Task A_mark_keeps_its_text_while_the_mouse_crosses_to_it() => windows.Run(() =>
    {
        var (_, cats) = ManyLines();
        var app = cats.Network.App;
        app.Current = cats;
        var window = WindowOf(app);
        var pane = window.Split.Active;
        var list = pane.Messages;
        var bar = pane.Marks;
        var target = cats.Lines[12];
        cats.CountUnread(target);
        var text = "";
        bar.Preview = s => text = s;
        var whole = (FrameworkElement)window.Content!;
        window.Content = null;
        bar.Use(list.Preferences);
        using var source = Unseen(whole, 1200, 600);
        bar.Show(cats);
        Settle(whole);
        bar.Look();
        var y = Enumerable.Range(0, (int)bar.ActualHeight).First(y => bar.At(y).Any(m => m.Line == target));
        bar.Point(y);
        Assert.NotEmpty(text);
        bar.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = Mouse.MouseLeaveEvent });
        Assert.NotEmpty(text);
        bar.Tip.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = Mouse.MouseEnterEvent });
        Assert.NotEmpty(text);
        Assert.False(bar.Tip.StaysOpen);
        Assert.Equal(System.Windows.Controls.Primitives.PlacementMode.Left, bar.Tip.Placement);
        var escape = new KeyEventArgs(new Held(), source, 0, Key.Escape) { RoutedEvent = Keyboard.PreviewKeyDownEvent };
        window.RaiseEvent(escape);
        Assert.True(escape.Handled);
        Assert.Empty(text);
        ChatLine? chosen = null;
        bar.Wanted += line => chosen = line;
        Assert.True(bar.Choose(y));
        Assert.Same(target, chosen);
        bar.Show(null);
        list.Show(null);
    });

    /// <summary>A field draws emoji in color over its own, and stays a field with the text that it has.</summary>
    private static List<string> LookAtField(string name)
    {
        List<string> wrong = [];
        var field = new FieldText { IsReadOnly = true, TextWrapping = TextWrapping.Wrap, Text = "nothing here" };
        var under = new StackPanel { Children = { field } };
        under.SetResourceReference(Panel.BackgroundProperty, Theme.Back);
        var whole = new AdornerDecorator { Child = under };
        using var source = Unseen(whole, 300, 80);
        PassUntil(() => field.IsLoaded);
        var layer = AdornerLayer.GetAdornerLayer(field)!;
        if (layer.GetAdorners(field) is { Length: > 0 })
        {
            wrong.Add("A field without emoji has something over it");
        }

        var before = Colored(whole, name + "-field-plain");
        field.Text = "Cats 😺 and hearts ❤️, 🎉🎉 this topic is long enough for a second line with 🐟";
        PassUntil(() => layer.GetAdorners(field) is [EmojiOver { } over] && over.IsArrangeValid);
        whole.UpdateLayout();
        Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        if (Colored(whole, name + "-field") is var colored && colored < before + 300)
        {
            wrong.Add($"The emoji of a field have {colored} colored points, and {before} without them");
        }

        if (layer.GetAdorners(field) is not [EmojiOver { IsHitTestVisible: false, Focusable: false } one] || UIElementAutomationPeer.CreatePeerForElement(one) is not null)
        {
            wrong.Add("What draws over a field can be reached");
        }

        return wrong;
    }

    private static List<string> LookAtMarks(ThemeChoice theme)
    {
        List<string> wrong = [];
        void Is(object? wanted, object? got, string what)
        {
            if (!Equals(wanted, got))
            {
                wrong.Add($"{what}, {theme}: {got} and not {wanted}");
            }
        }

        var app = WindowThread.Make().App;
        app.Preferences.Theme = theme;
        Theme.Use(app.Preferences);
        var network = app.Networks[0];
        var here = network.Open("#cats", ConversationKind.Channel);
        void Say(int minute, string text) => network.Handle(new MessageEvent
        {
            Sender = new IrcSource("ann", "u", "h"),
            Conversation = "#cats",
            Text = text,
            Kind = MessageKind.Message,
            Time = DateTimeOffset.UnixEpoch.AddMinutes(minute),
        });
        for (var i = 0; i < 40; i++)
        {
            Say(i, i switch { 5 => "me: a mention", 38 => "🎉👍🏽", 37 => "Dinner 🐟 is \u0002dinner\u0002 at https://example.org/dinner 😀", 36 => "me: dinner with 🇩🇪", _ => $"message {i}" });
        }

        app.Current = here;
        var list = new MessageList { Preferences = app.Preferences };
        var bar = new ScrollMarkBar(list);
        var whole = bar.Beside();
        whole.SetResourceReference(Panel.BackgroundProperty, Theme.Back);
        bar.Use(app.Preferences);
        using var source = Unseen(whole, 500, 260);
        list.Show(here);
        bar.Show(here);
        void Settle()
        {
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            whole.UpdateLayout();
            bar.Look();
            whole.UpdateLayout();
        }

        MessageRow RowOf(string start) => Shown<MessageRow>(list).First(r => r.IsVisible && r.Item is ChatLine l && l.PlainText.StartsWith(start, StringComparison.Ordinal));
        IEnumerable<Inline> Parts(Inline i) => i is Span span ? span.Inlines.SelectMany(Parts) : [i];
        List<Inline> InlinesOf(MessageRow row) => [.. Shown<TextBlock>(row).SelectMany(t => t.Inlines).SelectMany(Parts)];
        string MarkedIn(string start) => string.Join("|", InlinesOf(RowOf(start)).OfType<Run>().Where(r => r.TextDecorations == TextDecorations.Underline && r.Background is SolidColorBrush b
            && b.Color == ((SolidColorBrush)Application.Current.Resources[Theme.Found]).Color).Select(r => r.Text));
        Settle();
        Is("", MarkedIn("Dinner"), "what is marked before anything is looked for");
        var name = RowOf("Dinner").Item!.ToString();
        Finding.Start(here, "dinner");
        Settle();
        Is("Dinner|dinner|dinner", MarkedIn("Dinner"), "what was found");
        Is(name, System.Windows.Automation.AutomationProperties.GetName(RowOf("Dinner")), "the name of a row with words that were found");
        Is(true, name!.Contains("😀", StringComparison.Ordinal), "the emoji in the name of its row");

        var large = InlinesOf(RowOf("🎉")).OfType<InlineUIContainer>().Select(i => i.Child).OfType<EmojiPicture>().ToList();
        Is(2, large.Count, "emoji in a message");
        Is(list.FontSize * 2, large[0].GetValue(EmojiPicture.FontSizeProperty), "the size of emoji alone");
        Is(true, Colored(whole, theme + "-messages") > 500, "colors in the messages");

        // Beside the scroll bar.
        Is(null, UIElementAutomationPeer.CreatePeerForElement(bar), "what screen readers get of the marks");
        Is(false, bar.Focusable, "focus on the marks");
        var kinds = Enumerable.Range(0, (int)bar.ActualHeight).SelectMany(y => bar.At(y)).Select(m => m.Kind).Distinct().Order().ToList();
        Is("Unread, Mention, Found", string.Join(", ", kinds), "marks");
        var mention = Enumerable.Range(0, (int)bar.ActualHeight).First(y => bar.At(y) is [{ Kind: ScrollMarkKind.Mention }, ..]);
        Is(true, mention < bar.ActualHeight / 3, "the place of an early mention");

        app.Preferences.MarksFound = false;
        list.Redraw();
        Settle();
        Is("", MarkedIn("Dinner"), "what was found, when that isn't marked");
        app.Preferences.MarksFound = true;
        Finding.Stop(here);
        Settle();
        Is("", MarkedIn("Dinner"), "what was found, after the search");
        app.Preferences.ShowsScrollMarks = false;
        bar.Use(app.Preferences);
        Is(Visibility.Collapsed, bar.Visibility, "the marks, when they are off");
        list.Show(null);
        bar.Show(null);
        return wrong;
    }
}
