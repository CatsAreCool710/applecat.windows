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
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Input;
using AppleCat.Core;
using AppleCat.Core.Tests;
using AppleCat.Irc.Text;
using Xunit;

namespace AppleCat.Tests;

public partial class DescribedTests
{
    private static string LabelOf(MenuItem item) => (item.Header as string ?? "").Replace("_", "", StringComparison.Ordinal);

    private static MenuItem EntryOf(ItemCollection menu, string name) => Assert.Single(menu.OfType<MenuItem>(), item => LabelOf(item) == name);

    [Theory]
    [InlineData(JoinedClosing.Ask, "Close")]
    [InlineData(JoinedClosing.KeepOpen, "Close")]
    [InlineData(JoinedClosing.Leave, "Leave and close")]
    public Task Closing_in_both_menus_says_what_it_does_and_you_can_reopen(JoinedClosing choice, string close) => windows.Run(async () =>
    {
        var t = WindowThread.Make();
        var room = t.App.Current = t.Network.Open("#cats", ConversationKind.Channel);
        room.IsIn = true;
        await t.Network.CloseAsync(t.Network.Open("bea", ConversationKind.Chat));
        t.App.Preferences.JoinedClosing = choice;
        var window = WindowOf(t.App);
        var onTop = window.BufferMenuFor(room);
        var byName = window.MenusFor(room, new ChatLine(t.App.Wording) { Kind = LineKind.Message, Text = "one", Time = t.App.Clock.GetUtcNow() }, "ann").Single(m => m.Name == "Buffer list").Items;
        Assert.True(EntryOf(onTop, close).IsEnabled);
        Assert.True(EntryOf(byName, close).IsEnabled);
        Assert.Empty(Doubled("Buffer", onTop));
        var reopen = EntryOf(onTop, "Reopen closed buffer");
        Assert.True(reopen.IsEnabled);
        reopen.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        await t.Until(() => t.Network.Find("bea") is not null, "chat reopened");
    });

    [Fact]
    public Task Closing_from_the_buffer_list_can_keep_the_channel_open() => windows.Run(async () =>
    {
        using var server = new ScriptedServer();
        await using var t = new TestApp(server.Config("#cats")) { Server = server };
        await t.Network.ConnectAsync();
        await server.Accept();
        await server.Expect("JOIN");
        await server.Send(":me!u@h JOIN #cats");
        await t.Until(() => t.Network.Find("#cats")?.IsIn == true, "joined");
        var cats = t.App.Current = t.Conversation("#cats");
        t.App.Preferences.JoinedClosing = JoinedClosing.KeepOpen;
        var line = new ChatLine(t.App.Wording) { Kind = LineKind.Message, Text = "one", Time = t.App.Clock.GetUtcNow() };
        var menu = WindowOf(t.App).MenusFor(cats, line, "ann").Single(m => m.Name == "Buffer list").Items;
        var close = Assert.Single(menu.OfType<MenuItem>(), i => LabelOf(i).EndsWith("close", StringComparison.OrdinalIgnoreCase));
        close.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        await server.Expect("PART #cats");
        await server.Send(":me!u@h PART #cats");
        await t.Until(() => !cats.IsIn || cats.IsClosed, "left");
        Assert.Same(cats, t.Network.Find("#cats"));
    });

    [Theory]
    [InlineData("Message")]
    [InlineData("Nick list")]
    [InlineData("Buffer list")]
    [InlineData("Buffer menu")]
    public Task Scripts_can_leave_items_out_for_one_message_nick_or_buffer(string name) => windows.Run(() =>
    {
        var t = WindowThread.Make();
        var a = t.App.Current = t.Network.Open("#cats", ConversationKind.Channel);
        var b = t.Network.Open("#dogs", ConversationKind.Channel);
        Directory.CreateDirectory(t.App.Extensions.ScriptFolder);
        File.WriteAllText(Path.Combine(t.App.Extensions.ScriptFolder, "menu.js"), """
            applecat.action("words", { title: "Keep words", menu: "message", isFor: ({message}) => message.text === "yes", run() {} });
            applecat.action("people", { title: "Keep nick", menu: "nick", isFor: ({nick}) => nick === "ann", run() {} });
            applecat.action("places", { title: "Keep room", menu: "conversation", isFor: ({conversation}) => conversation.name === "#cats", run() {} });
            """);
        Assert.Null(t.App.Extensions.Load("menu", isPlugin: false));
        var window = WindowOf(t.App);
        ItemCollection For(Conversation room, string who, string text)
        {
            var line = new ChatLine(t.App.Wording) { Kind = LineKind.Message, Sender = who, Text = text, Time = t.App.Clock.GetUtcNow() };
            return name == "Buffer menu"
                ? window.BufferMenuFor(room)
                : window.MenusFor(room, line, who).Single(m => m.Name == name).Items;
        }

        var title = name switch { "Message" => "Keep words", "Nick list" => "Keep nick", _ => "Keep room" };
        Assert.True(EntryOf(For(a, "ann", "yes"), title).IsEnabled);
        Assert.DoesNotContain(For(b, "bob", "no").OfType<MenuItem>(), item => LabelOf(item) == title);
    });

    [Fact]
    public Task The_network_and_message_menus_have_what_can_be_done_now() => windows.Run(async () =>
    {
        using var server = new ScriptedServer();
        await using var t = new TestApp(server.Config()) { Server = server };
        var window = WindowOf(t.App);
        var line = new ChatLine(t.App.Wording) { Kind = LineKind.Message, Level = Levels.Public, Sender = "ann", Text = "see https://example.org/cats", Time = t.App.Clock.GetUtcNow() };
        ItemCollection Menu(Conversation where, string title) => EntryOf(window.MenusFor(where, line, "ann").First().Items, title).Items;
        string[] Labels(ItemCollection items) => [.. items.OfType<MenuItem>().Select(LabelOf)];
        var chat = t.Network.OpenChat("ann");
        Assert.Contains("Connect", Labels(Menu(chat, "Network")));
        Assert.DoesNotContain("Disconnect", Labels(Menu(chat, "Network")));
        Assert.Equal(["No message here"], Labels(Menu(t.Network.Server, "Message")));
        await t.Network.ConnectAsync();
        await server.Accept();
        await t.Until(() => t.Network.ConnectedFor is not null, "connected");
        chat.Add(line);
        foreach (var where in new[] { chat, t.Network.Open("#cats", ConversationKind.Channel), t.Network.Server })
        {
            var (network, buffer) = (Menu(where, "Network"), window.BufferMenuFor(where));
            Assert.Empty(new[] { "Networks", "Network settings", "Disconnect", "Join channel…", "Server features", "Raw log" }.Except(Labels(network)));
            Assert.DoesNotContain("Connect", Labels(network));
            Assert.Empty(Labels(network).Intersect(Labels(buffer)));
            Assert.Empty(Doubled("Network", network));
            Assert.True(network[0] is MenuItem && network[^1] is MenuItem);
        }

        // It has the words and the order of the menu at the message.
        var message = Menu(chat, "Message");
        Assert.Empty(Doubled("Message", message));
        Assert.Equal(Labels(window.MenusFor(chat, line, "ann").Single(m => m.Name == "Message").Items), Labels(message));
        Assert.Equal("Ctrl+R", EntryOf(message, "Reply").InputGestureText);
        Assert.Contains("Open message in a window", Labels(message));
        Assert.Contains("Whois", Labels(EntryOf(message, "ann").Items));
    });

    [Theory]
    [InlineData("message")]
    [InlineData("field")]
    [InlineData("plain")]
    public Task The_Insert_key_never_has_typing_replace_what_is_there(string kind) => windows.Run(() =>
    {
        var box = kind switch { "message" => new WriteBox(WindowThread.Make().App), "field" => new FieldText(), _ => new TextBox() };
        box.Text = "cats";
        using var source = Unseen(box, 400, 80);
        box.Focus();
        box.CaretIndex = 1;
        box.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, Key.Insert) { RoutedEvent = Keyboard.KeyDownEvent });
        box.RaiseEvent(new TextCompositionEventArgs(Keyboard.PrimaryDevice, new TextComposition(InputManager.Current, box, "h")) { RoutedEvent = TextCompositionManager.TextInputEvent });
        box.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ContextIdle);
        Assert.Equal("chats", box.Text);
    });

    [Theory]
    [InlineData("cat5", 3)]
    [InlineData("5cats", 1)]
    [InlineData("5cats", 0)]
    [InlineData("cat,5", 3)]
    public Task Choosing_a_color_leaves_the_digits_in_the_text(string text, int length) => windows.Run(() =>
    {
        var box = new WriteBox(WindowThread.Make().App) { Text = text };
        box.Select(0, length);
        box.Format('\u0003', "red", "4");
        Assert.Equal(text, FormattedText.Strip(box.Text));
        Assert.Equal(text[length..], box.Text[box.CaretIndex..]);
        var spans = FormattedText.Parse(box.Text);
        Assert.Equal(4, spans[0].Style.Foreground?.Value);
        if (length > 0 && length < text.Length)
        {
            Assert.Null(spans[^1].Style.Foreground);
        }
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Sending_from_a_menu_keeps_both_paste_questions(bool inBox) => windows.Run(async () =>
    {
        using var server = new ScriptedServer();
        await using var t = new TestApp(server.Config()) { Server = server };
        var connecting = t.Network.ConnectAsync();
        await server.Accept();
        await connecting;
        await t.Until(() => t.Network.ConnectedFor is not null, "connected");
        var chat = t.App.Current = t.Network.Open("bob", ConversationKind.Chat);
        t.App.Preferences.PasteAsksFrom = 2;
        t.App.Preferences.LongPaste = LongPaste.Ask;
        var window = WindowOf(t.App);
        var box = window.Writing.Box;
        List<string> asked = [];
        box.AskBeforeSending = question =>
        {
            asked.Add(question);
            return null;
        };

        void Send(string text)
        {
            box.NotePaste(text);
            box.Text = text;
            var line = new ChatLine(t.App.Wording) { Kind = LineKind.Message, Text = "one", Time = t.App.Clock.GetUtcNow() };
            var edit = EntryOf(window.MenusFor(chat, line, "bob").First().Items, "Edit");
            edit.RaiseEvent(new RoutedEventArgs(MenuItem.SubmenuOpenedEvent, edit));
            var menu = inBox ? box.EditMenu().Items : edit.Items;
            var send = EntryOf(menu, "Send message");
            Assert.True(send.IsEnabled);
            send.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        }

        Send("/echo one");
        Assert.Equal("/echo one", box.Text);
        Assert.Equal("Pasted command", Assert.Single(asked));
        box.Clear();
        asked.Clear();
        const string Several = "one\r\ntwo\r\nthree";
        Send(Several);
        Assert.Equal(Several, box.Text);
        Assert.Equal(PasteGuard.Question(chat, Several, 3), Assert.Single(asked));
        box.Clear();
        asked.Clear();
        Send("hello");
        Assert.Equal("PRIVMSG bob hello", await server.Expect("PRIVMSG bob "));
        Assert.Empty(box.Text);
        Assert.Empty(asked);
        Assert.Single(await server.Rest(t), s => s.Contains("PRIVMSG bob", StringComparison.Ordinal));
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task A_text_fields_menu_has_the_editing_commands_that_fit(bool readOnly) => windows.Run(() =>
    {
        var field = new FieldText { IsReadOnly = readOnly, Text = "hello" };
        var menu = field.EditMenu();
        var names = menu.Items.OfType<MenuItem>().Select(LabelOf);
        Assert.Equal(readOnly ? ["Copy", "Select all"] : new[] { "Undo", "Cut", "Copy", "Paste", "Delete", "Select all" }, names);
        Assert.Empty(Doubled("Text", menu.Items));
        var copy = EntryOf(menu.Items, "Copy");
        Assert.Same(ApplicationCommands.Copy, copy.Command);
        Assert.Same(field, copy.CommandTarget);
    });

    [Fact]
    public Task The_message_box_offers_corrections_and_can_keep_a_word() => windows.Run(() =>
    {
        var t = WindowThread.Make();
        var box = new WriteBox(t.App) { Text = "helllo world", CaretIndex = 3 };
        using var source = Unseen(box, 400, 80);
        t.App.Preferences.ChecksSpelling = true;
        t.App.Preferences.SpellingLanguage = "en-US";
        box.CheckSpelling(t.App.Preferences, Path.Combine(t.App.DataFolder, "words.lex"));
        Assert.SkipWhen(box.GetSpellingError(3) is not { } mistake || !mistake.Suggestions.Contains("hello", StringComparer.Ordinal), "Windows has no English spelling suggestion for helllo");
        var menu = box.EditMenu();
        Assert.True(EntryOf(menu.Items, "Ignore all").IsEnabled);
        EntryOf(menu.Items, "hello").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Assert.Equal("hello world", box.Text);
        box.CaretIndex = 2;
        Assert.DoesNotContain(box.EditMenu().Items.OfType<MenuItem>(), item => LabelOf(item) == "Ignore all");
        box.Text = "helllo world";
        box.CaretIndex = 2;
        EntryOf(box.EditMenu().Items, "Add to dictionary").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Assert.Contains("helllo", t.App.Preferences.SpellingWords);
    });

    [Fact]
    public Task A_long_buffer_is_read_as_plain_text_and_opens_at_once() => windows.Run(() =>
    {
        var t = WindowThread.Make();
        var room = t.App.Current = t.Network.Open("#cats", ConversationKind.Channel);
        for (var i = 0; i <= TextWindow.MostMarked; i++)
        {
            room.Add(new ChatLine(t.App.Wording) { Kind = LineKind.Message, Time = t.App.Clock.GetUtcNow(), Sender = "ann", Text = $"line \u0002{i}\u0002" });
        }

        var view = TextWindow.ForBuffer(WindowOf(t.App), room);
        try
        {
            Assert.Empty(LogicalTree(view).OfType<RichTextBox>());
            var box = Assert.Single(LogicalTree(view).OfType<TextBox>(), b => b.IsReadOnly);
            Assert.EndsWith($"line {TextWindow.MostMarked}", box.Text, StringComparison.Ordinal);
            Assert.Equal(room.Title, System.Windows.Automation.AutomationProperties.GetName(box));
        }
        finally
        {
            view.Close();
        }
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Reading_text_exposes_the_marks_of_each_word(bool one) => windows.Run(() =>
    {
        var t = WindowThread.Make();
        var room = t.App.Current = t.Network.Open("#cats", ConversationKind.Channel);
        var line = new ChatLine(t.App.Wording)
        {
            Kind = LineKind.Message,
            Time = t.App.Clock.GetUtcNow(),
            Sender = "ann",
            Text = "Meet at \u001efive\u001e \u0002six\u0002 \u001dsharp\u001d in \u000304red\u0003",
        };
        room.Add(line);
        var owner = WindowOf(t.App);
        var view = one ? TextWindow.ForMessage(owner, line, () => { }, null) : TextWindow.ForBuffer(owner, room);
        try
        {
            var box = Assert.Single(LogicalTree(view).OfType<RichTextBox>());
            Assert.True(box.IsReadOnly);
            Assert.True(box.IsReadOnlyCaretVisible);
            var content = (FrameworkElement)view.Content!;
            view.Content = null;
            using var source = Unseen(content, 640, 360);
            var text = (ITextProvider)UIElementAutomationPeer.CreatePeerForElement(box).GetPattern(PatternInterface.Text)!;
            var all = text.DocumentRange;
            Assert.Contains("Meet at five six sharp in red", all.GetText(-1), StringComparison.Ordinal);
            object Attribute(string word, AutomationTextAttribute which) => all.FindText(word, false, false).GetAttributeValue(which.Id);
            Assert.NotEqual(Attribute("six", TextPatternIdentifiers.StrikethroughStyleAttribute), Attribute("five", TextPatternIdentifiers.StrikethroughStyleAttribute));
            Assert.True(Assert.IsType<int>(Attribute("six", TextPatternIdentifiers.FontWeightAttribute)) >= 700);
            Assert.True(Assert.IsType<bool>(Attribute("sharp", TextPatternIdentifiers.IsItalicAttribute)));
            if (!Theme.IsContrast)
            {
                Assert.NotEqual(Attribute("five", TextPatternIdentifiers.ForegroundColorAttribute), Attribute("red", TextPatternIdentifiers.ForegroundColorAttribute));
            }
        }
        finally
        {
            view.Close();
        }
    });

    [Theory]
    [InlineData(SpeechFormatting.None, "five six sharp")]
    [InlineData(SpeechFormatting.StruckOut, "five struck out six sharp")]
    [InlineData(SpeechFormatting.All, "five struck out six bold sharp italic")]
    public Task The_spoken_line_describes_only_the_marks_that_were_chosen(SpeechFormatting how, string spoken) => windows.Run(() =>
    {
        var t = WindowThread.Make();
        t.App.Preferences.SpokenFormatting = how;
        var line = new ChatLine(t.App.Wording)
        {
            Kind = LineKind.Message,
            Time = t.App.Clock.GetUtcNow(),
            Sender = "ann",
            Text = "\u001efive\u001e \u0002six\u0002 \u001dsharp\u001d",
        };
        Assert.Contains(spoken, t.App.Wording.Line(line), StringComparison.Ordinal);
    });

    [Fact]
    public Task Formatting_can_be_checked_at_the_caret() => windows.Run(() =>
    {
        var t = WindowThread.Make();
        t.App.Current = t.Network.Server;
        var window = WindowOf(t.App);
        var box = window.Writing.Box;
        box.Text = "one \u0002two\u0002";
        box.CaretIndex = 6;
        var mark = Assert.Single(((IClientActions)window).Actions, action => action.Name == "say_formatting");
        t.Listener.Take();
        Assert.True(mark.Run());
        System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        Assert.Contains("bold", t.App.Announcer.Last, StringComparison.OrdinalIgnoreCase);
        box.CaretIndex = box.Text.Length;
        Assert.True(mark.Run());
        System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        Assert.Contains("plain", t.App.Announcer.Last, StringComparison.OrdinalIgnoreCase);
    });
}
