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
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Automation.Text;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using AppleCat.Core;
using AppleCat.Core.Extensions;
using AppleCat.Core.Tests;
using AppleCat.Irc.Session;

namespace AppleCat.Tests;

/// <summary>
/// What the dialogs tell screen readers. They are only made and measured, never shown. With
/// APPLECAT_DUMP set to a file, everything they tell is written there.
/// </summary>
[Collection(nameof(WindowThread))]
public partial class DescribedTests(WindowThread windows)
{
    private static readonly nint MessageOnly = -3;

    private sealed record Told(int Depth, AutomationControlType Type, string Name, string Keys, bool TakesFocus);

    private const string Contrast = "Windows has a contrast theme, which has none of these colors";

    private Task Check(Func<IEnumerable<string>> look) => windows.Run(() => Check(wrong => wrong.AddRange(look())));

    private static void Check(Action<List<string>> read)
    {
        List<string> wrong = [];
        try
        {
            read(wrong);
        }
#pragma warning disable CA1031 // Keep both the exception and the problems found before it.
        catch (Exception e) when (wrong.Count > 0)
#pragma warning restore CA1031
        {
            throw new AggregateException(string.Join("\n", wrong), e);
        }

        Assert.True(wrong.Count == 0, string.Join("\n", wrong));
    }

    [Theory]
    [InlineData(0, "Networks")]
    [InlineData(1, "Settings")]
    [InlineData(2, "Layout")]
    [InlineData(3, "Colors")]
    [InlineData(4, "Scripts")]
    [InlineData(5, "Tools")]
    [InlineData(6, "Other")]
    public Task Dialogs_name_everything_give_whole_keys_and_have_the_order_on_screen(int order, string group) => windows.Run(() =>
    {
        var dump = new StringBuilder();
        try
        {
            Check(wrong => Look(wrong, dump, group));
        }
        finally
        {
            if (Environment.GetEnvironmentVariable("APPLECAT_DUMP") is { Length: > 0 } file)
            {
                windows.Dump(file, order, dump.ToString());
            }
        }
    });

    [Fact]
    public Task List_in_the_window() => Check(LookAtList);

    [Fact]
    public Task Pictures_in_the_window() => Check(LookAtPictures);

    [Fact]
    public Task Keys_in_the_window() => Check(LookAtKeys);

    [Fact]
    public Task Lines_in_the_window() => Check(LookAtLines);

    [Fact]
    public Task Line_height_in_the_window() => Check(LookAtLineHeight);

    [Fact]
    public Task A_missing_number_and_the_order_menu_refer_to_buffers() => windows.Run(async () =>
    {
        var t = WindowThread.Make();
        var room = t.App.Current = t.Network.Open("#cats", ConversationKind.Channel);
        await t.Network.CloseAsync(t.Network.Open("ann", ConversationKind.Chat));
        var window = WindowOf(t.App);
        window.UseLook();
        using var source = Unseen(new Border(), 50, 50);
        var key = new KeyEventArgs(new Held(Key.LeftAlt), source, 0, Key.D7) { RoutedEvent = Keyboard.KeyDownEvent };
        window.OnKeys(key, hasAlt: true);
        Assert.True(key.Handled);
        Assert.Equal("There is no buffer 7", t.App.Announcer.Last);
        var menu = window.BufferMenuFor(room);
        Assert.NotNull(EntryOf(menu, "Order and layout"));
        Assert.NotNull(EntryOf(menu, "Reopen closed buffer"));
        Assert.Empty(Doubled("Buffer", menu));
    });

    [Fact]
    public Task Menus_in_the_window() => Check(LookAtMenus);

    [Fact]
    public Task Writing_in_the_window() => Check(LookAtWriting);

    [Fact]
    public Task Accent_in_the_window() => Check(LookAtAccent);

    [Fact]
    public Task Examples_in_the_window() => Check(LookAtExamples);

    [Fact]
    public Task Presets_in_the_window() => Check(LookAtPresets);

    [Fact]
    public Task Own_text_in_the_window() => Check(LookAtOwnText);

    [Fact]
    public Task Refilling_in_the_window() => Check(LookAtRefilling);

    [Fact]
    public Task Help_in_the_window() => Check(LookAtHelp);

    [Fact]
    public Task Places_in_the_window() => Check(LookAtPlaces);

    [Fact]
    public Task Answers_in_the_window() => Check(LookAtAnswers);

    [Fact]
    public Task Fit_in_the_window() => Check(LookAtFit);

    [Fact]
    public Task Theme_colors_in_the_window() => Check(LookAtThemeColors);

    [Fact]
    public Task Tabs_in_the_window() => Check(LookAtTabs);

    [Fact]
    public Task Splits_in_the_window() => Check(LookAtSplits);

    [Fact]
    public Task Sides_in_the_window() => Check(LookAtSides);

    [Fact]
    public Task Quiet_in_the_window() => Check(LookAtQuiet);

    [Fact]
    public Task Grid_in_the_window() => Check(LookAtGrid);

    [Fact]
    public Task Dialog_sizes_in_the_window() => Check(LookAtDialogSizes);

    [Fact]
    public Task Own_buffers_in_the_window() => Check(LookAtOwnBuffers);

    [Fact]
    public Task Dragging_in_the_window() => Check(LookAtDragging);

    [Fact]
    public Task Hidden_bouncer_in_the_window() => Check(LookAtHiddenBouncer);

    [Fact]
    public Task Channel_tools_in_the_window() => Check(LookAtChannelTools);

    [Fact]
    public Task Searching_in_the_window() => Check(LookAtSearching);

    [Fact]
    public Task Timers_in_the_window() => Check(LookAtTimers);

    [Fact]
    public Task Later_in_the_window() => Check(LookAtLater);

    [Fact]
    public Task Marking_in_the_window() => Check(LookAtMarking);

    [Fact]
    public Task Dialog_frames_in_the_window() => Check(LookAtDialogFrames);

    [Fact]
    public Task Frames_in_the_window() => Check(LookAtFrames);

    [Fact]
    public Task Window_font_in_the_window() => Check(LookAtWindowFont);

    [Fact]
    public Task Room_in_the_window() => Check(LookAtRoom);

    [Fact]
    public Task Message_buttons_in_the_window() => Check(LookAtMessageButtons);

    [Fact]
    public Task Backdrop_in_the_window() => Check(LookAtBackdrop);

    [Fact]
    public Task Picture_files_in_the_window() => Check(LookAtPictureFiles);

    [Fact]
    public Task Motion_in_the_window() => Check(LookAtMotion);

    /// <summary>
    /// The page of keys in the guides is written by this test, with APPLECAT_WRITE_KEYS set to 1, and
    /// has to be as new as the program.
    /// </summary>
    private static IEnumerable<string> LookAtKeys()
    {
        var text = new StringBuilder("# Keyboard shortcuts\n\nMost of these can be changed on the Keyboard shortcuts page of Settings, which can also give a key to a [command](commands). In AppleCat, Ctrl+/ shows the keys as they are now.\n");
        foreach (var (category, entries) in ChatWindow.Unseen(WindowThread.Make().App).KeysByMenu())
        {
            var all = entries.ToList();
            if (all.Count > 0)
            {
                text.Append(System.Globalization.CultureInfo.InvariantCulture, $"\n## {category}\n\n").AppendJoin("", all.Select(e => $"- **{e.Name}**: {e.About}\n"));
            }
        }

        var file = Path.Combine(Path.GetDirectoryName(Here())!, "..", "..", "docs", "guide", "17-keys.md");
        if (Environment.GetEnvironmentVariable("APPLECAT_WRITE_KEYS") == "1")
        {
            File.WriteAllText(file, text.ToString());
        }

        if (File.ReadAllText(file).ReplaceLineEndings("\n") != text.ToString())
        {
            yield return "docs/guide/17-keys.md is out of date. Run the tests with APPLECAT_WRITE_KEYS=1 to write it anew.";
        }
    }

    /// <summary>The line above the message box is there while there is something to show, and never in the way.</summary>
    private static IEnumerable<string> LookAtWriting()
    {
        var app = WindowThread.Make().App;
        var (box, look, buttons) = ChatWindow.Unseen(app).Writing;
        var text = (TextBlock)look.Child;
        foreach (var (typed, typedStyles, isOn, shown) in new[]
        {
            ("hello", false, true, false), ("\u0002hello\u0002 all", false, true, true), ("a *cat*", false, true, false), ("a *cat*", true, true, true),
            ("/me \u0002waves", false, true, true), ("/join \u0002x", false, true, false), ("\u0002hello", false, false, false), ("", true, true, false),
        })
        {
            (app.Preferences.ShowsEmphasis, app.Preferences.ShowsFormatPreview) = (typedStyles, isOn);
            box.Text = "";
            box.Text = typed;
            if (look.Visibility == Visibility.Visible != shown)
            {
                yield return $"The preview of \"{typed}\" is {look.Visibility}";
            }
        }

        box.Text = "\u0002hello\u0002 all";
        app.Preferences.ShowsFormatPreview = true;
        box.Text += "!";
        if (string.Concat(text.Inlines.OfType<Run>().Select(r => r.Text)) != "hello all!" || text.Inlines.OfType<Run>().First().FontWeight != FontWeights.Bold)
        {
            yield return "The preview shows something else than the message";
        }

        if (look.Focusable || text.Focusable || AutomationProperties.GetLiveSetting(look) != AutomationLiveSetting.Off || AutomationProperties.GetLiveSetting(text) != AutomationLiveSetting.Off)
        {
            yield return "The preview takes focus or speaks by itself";
        }

        foreach (var button in buttons.Children.OfType<Button>())
        {
            if (button.Focusable || button.IsTabStop || AutomationProperties.GetName(button).Length < 4)
            {
                yield return $"The formatting button {button.Tag} is a tab stop or has no name: {AutomationProperties.GetName(button)}";
            }
        }
    }

    /// <summary>The example of a color theme has its colors and not those in use, and a screen reader gets it in words only.</summary>
    private static IEnumerable<string> LookAtExamples()
    {
        Theme.Use(new() { Theme = ThemeChoice.Light });
        Assert.SkipWhen(Theme.IsContrast, Contrast);

        var example = new ThemeExample();
        foreach (var theme in ColorThemes.Own)
        {
            var look = new Preferences { ColorTheme = theme, MessageSize = 300 };
            example.Show(look);
            var wanted = WindowColors.Of(look, Theme.IsWindowsDark());
            foreach (var (name, color) in new[] { (Theme.Back, wanted.Back), (Theme.Accent, wanted.Accent), (Theme.Selected, wanted.Selected) })
            {
                if ((example.TryFindResource(name) as SolidColorBrush)?.Color != Readable.From(color))
                {
                    yield return $"The example of {theme.Name} doesn't have its color {name}";
                }
            }
        }

        if (System.Windows.Automation.Peers.UIElementAutomationPeer.CreatePeerForElement(example).GetChildren() is { Count: > 0 })
        {
            yield return "A screen reader finds the parts of the example";
        }

        // Colors can be brought nearer to white or black, and put back.
        var colors = new ColorsWindow(null, new() { ColorTheme = ColorThemes.Own[0], FollowsSystemAccent = true });
        var list = LogicalTree(colors).OfType<RowList>().First(l => l is not MessageList);
        var text = LogicalTree(colors).OfType<TextBox>().First();
        var before = list.SelectedItem?.ToString() ?? "";
        ButtonOf(colors, "Darker").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        if (ChatColors.Parse(text.Text) is null || list.SelectedItem?.ToString() == before)
        {
            yield return $"Darker gave {text.Text}, and {list.SelectedItem}";
        }

        ButtonOf(colors, "Reset to default").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        if (list.SelectedItem?.ToString() != before)
        {
            yield return $"Reset to default left {list.SelectedItem} in place of {before}";
        }

        colors.Close();
    }

    /// <summary>The accent color of a theme is that of buttons too, and Windows' own is back without it.</summary>
    private static IEnumerable<string> LookAtAccent()
    {
        static Color? Of(Preferences preferences)
        {
            Theme.Use(preferences);
            var button = new FieldButton { Content = "OK", IsDefault = true };
            using var source = new HwndSource(new HwndSourceParameters("Button", 200, 100) { ParentWindow = MessageOnly, WindowStyle = 0 }) { RootVisual = button };
            button.Measure(new Size(200, 100));
            button.Arrange(new Rect(0, 0, 200, 100));
            button.UpdateLayout();
            return (button.TryFindResource("AccentFillColorDefaultBrush") as SolidColorBrush)?.Color;
        }

        var usual = Of(new() { Theme = ThemeChoice.Light });
        var preferences = new Preferences { ColorTheme = ColorThemes.Own[0] };
        var wanted = Readable.From(WindowColors.Of(preferences, false).Accent);
        Assert.SkipWhen(Theme.IsContrast, Contrast);

        if (usual is null || Of(preferences) != wanted)
        {
            yield return $"The accent color is {Of(preferences)}, and should be {wanted}. Without a theme it is {usual}";
        }

        if (Of(new() { Theme = ThemeChoice.Light }) != usual)
        {
            yield return "The accent color of a theme stays when the theme is gone";
        }
    }

    /// <summary>A letter that two entries of a menu have only moves between them, and does neither.</summary>
    private static IEnumerable<string> LookAtMenus()
    {
        var app = WindowThread.Make().App;
        var channel = app.Networks[0].Open("#cats", ConversationKind.Channel);
        var line = new ChatLine(app.Wording) { Kind = LineKind.Message, Sender = "ann", Text = "Look at https://example.org/cat.png", Time = DateTimeOffset.UtcNow };
        channel.Add(line);
        var window = ChatWindow.Unseen(app);
        return window.MenusFor(channel, line, "ann").SelectMany(m => Doubled(m.Name, m.Items)).ToList()
            .Concat(LookAtBufferMenu(app, window, channel))
            .Concat(window.MenusFor(channel, line, "ann").SelectMany(m => Doubled(m.Name + " with one Status window", m.Items)));

        // While the Status window is closed, the channel has what is about the server too. Then one is there for all.
        static IEnumerable<(string Name, Conversation Where, string[] Has, string[] Lacks)> WithoutServer(ChatApp app, Conversation channel)
        {
            app.Current = channel;
            app.CloseStatus(channel.Network.Server);
            yield return ("channel without its server", channel, ["Say topic", "Close"], ["Connection", "Server features", "Type to"]);
            app.Preferences.UsesStatusWindow = true;
            app.LookAtList();
            yield return ("server among others", channel.Network.Server, ["Type to", "Server settings", "Close"], ["Connection", "Network settings", "Say topic"]);
            var dogs = channel.Network.Open("#dogs", ConversationKind.Channel);
            app.Share(channel, dogs);
            yield return ("channel with another", channel, ["#cats", "Type to", "Order and layout", "Close"], ["Say topic"]);
        }

        // The menu of what is open has what makes sense there, and nothing else.
        static IEnumerable<string> LookAtBufferMenu(ChatApp app, ChatWindow window, Conversation channel)
        {
            var network = app.Networks[0];
            var own = app.AddWindow("pets", default)!;
            (string Name, Conversation Where, string[] Has, string[] Lacks)[] all =
            [
                ("server", network.Server, ["New buffer…", "Server settings", "Order and layout", "Close"],
                    ["Join channel…", "Connect", "Connection", "Server features", "Network settings", "Say topic", "Channel tools", "Whois", "Encryption", "Leave and close", "Type to"]),
                ("channel", channel, ["Encryption", "Mute", "Order and layout", "Channel settings", "Close"],
                    ["Join channel…", "Connection", "Server features", "Network settings", "Whois", "Type to"]),
                ("chat", network.Open("bob", ConversationKind.Chat), ["Encryption", "Chat settings", "Close"], ["Connection", "Say topic", "Channel tools", "Leave but keep open"]),
                ("own buffer", own, ["New buffer…", "Order and layout", "Buffer settings", "Close"], ["Connection", "Say topic", "Encryption", "Whois", "Channel settings"]),
            ];
            foreach (var (name, where, has, lacks) in all.Concat(WithoutServer(app, channel)))
            {
                var menu = window.BufferMenuFor(where);
                var there = menu.OfType<System.Windows.Controls.MenuItem>().Select(i => ((string)i.Header).Replace("_", "", StringComparison.Ordinal)).ToList();
                foreach (var missing in has.Except(there))
                {
                    yield return $"The Buffer menu of a {name} lacks {missing}: {string.Join(", ", there)}";
                }

                foreach (var wrong in lacks.Intersect(there))
                {
                    yield return $"The Buffer menu of a {name} has {wrong}";
                }

                if (there.Distinct().Count() != there.Count || menu[0] is System.Windows.Controls.Separator || menu[^1] is System.Windows.Controls.Separator
                    || Enumerable.Range(1, menu.Count - 1).Any(i => menu[i] is System.Windows.Controls.Separator && menu[i - 1] is System.Windows.Controls.Separator))
                {
                    yield return $"The Buffer menu of a {name} has something twice, or a line too many";
                }

                foreach (var doubled in Doubled($"Buffer menu of a {name}", menu))
                {
                    yield return doubled;
                }
            }
        }
    }

    private static IEnumerable<string> Doubled(string name, System.Windows.Controls.ItemCollection items)
    {
        // Two of them are read as one, and only what comes from others has any in its name. Nothing here does.
        foreach (var one in items.OfType<System.Windows.Controls.MenuItem>().Where(i => i.Header is string text && text.Contains("__", StringComparison.Ordinal)))
        {
            yield return $"\"{one.Header}\" is read with an underscore";
        }

        var all = items.OfType<System.Windows.Controls.MenuItem>().ToList();
        var letters = all.Select(i => (Title: (string)i.Header, At: ((string)i.Header).Replace("__", "  ", StringComparison.Ordinal).IndexOf('_', StringComparison.Ordinal)))
            .Where(i => i.At >= 0).GroupBy(i => char.ToUpperInvariant(i.Title[i.At + 1]));
        foreach (var wrong in letters.Where(l => l.Count() > 1).Select(l => $"{name}: {l.Key} is for {string.Join(" and ", l.Select(i => i.Title))}")
            .Concat(all.Where(i => i.HasItems).SelectMany(i => Doubled($"{name}, {i.Header}", i.Items))))
        {
            yield return wrong;
        }
    }

    /// <summary>Choosing the keys that another one has makes the two change places.</summary>
    private static IEnumerable<string> LookAtNumberKeys(Pages pages)
    {
        var all = pages.Fields().Where(f => f.Name.EndsWith(" and", StringComparison.Ordinal)).Select(f => f.Field).OfType<System.Windows.Controls.ComboBox>().ToList();
        if (all.Count != 4)
        {
            yield return $"There are {all.Count} fields for number keys";
            yield break;
        }

        var before = all.Select(b => b.SelectedIndex).ToList();
        all[0].SelectedIndex = before[1];
        if (all[1].SelectedIndex != before[0] || all.Select(b => b.SelectedIndex).Distinct().Count() != 4)
        {
            yield return $"Two uses of the numbers have the same keys: {string.Join(", ", all.Select(b => b.SelectedItem))}";
        }

        all[1].SelectedIndex = before[1];
        if (!all.Select(b => b.SelectedIndex).SequenceEqual(before))
        {
            yield return "The number keys didn't change back";
        }
    }

    private sealed record Switch(string Name, bool IsOn)
    {
        public override string ToString() => $"{Name}, {(IsOn ? "on" : "off")}";
    }

    /// <summary>A row that changes is still the same row, or focus and a screen reader would lose it.</summary>
    private static IEnumerable<string> LookAtRefilling()
    {
        var list = new RowList("Switches");
        using var source = new HwndSource(new HwndSourceParameters("Rows", 640, 1000) { ParentWindow = MessageOnly, WindowStyle = 0 }) { RootVisual = list };
        System.Windows.Automation.Peers.AutomationPeer Fill(int selected, params Switch[] rows)
        {
            list.Refill(rows, r => r.Name);
            list.SelectedIndex = selected < 0 ? list.SelectedIndex : selected;
            list.Measure(new Size(640, 1000));
            list.Arrange(new Rect(0, 0, 640, 1000));
            list.UpdateLayout();
            var peer = System.Windows.Automation.Peers.UIElementAutomationPeer.CreatePeerForElement(list);
            peer.InvalidatePeer();
            System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            peer.GetChildren();

            // What a screen reader has of the row: the item, which the row on screen tells for.
            var row = (UIElement)list.ItemContainerGenerator.ContainerFromIndex(list.SelectedIndex);
            return System.Windows.Automation.Peers.UIElementAutomationPeer.CreatePeerForElement(row).EventsSource;
        }

        var (before, row) = (Fill(1, new("Join", true), new("Part", true), new("Quit", true)), list.ItemContainerGenerator.ContainerFromIndex(1));
        var after = Fill(-1, new("Join", true), new("Part", false), new("Quit", true));
        if (!ReferenceEquals(before, after) || !ReferenceEquals(row, list.ItemContainerGenerator.ContainerFromIndex(1)) || after.GetName() != "Part, off")
        {
            yield return $"A changed row became another one, {after.GetName()}";
        }

        // Others that come, go and move leave the selected one alone too.
        after = Fill(-1, new("Action", true), new("Quit", true), new("Part", false));
        if (!ReferenceEquals(before, after) || list.SelectedIndex != 2 || list.SelectedItem is not Switch { Name: "Part" })
        {
            yield return $"The selected row was lost: {list.SelectedItem}, {list.SelectedIndex}, {after?.GetName()}";
        }

        Fill(-1, new Switch("Action", true), new("Quit", true));
        if (list.SelectedItem is not Switch { Name: "Quit" } || list.Rows<Switch>().Count() != 2)
        {
            yield return $"The row after a removed one isn't selected, but {list.SelectedItem}";
        }
    }

    /// <summary>A list as a plugin shows it, with everything that one can have.</summary>
    private static byte[] SamplePicture()
    {
        var pixels = System.Windows.Media.Imaging.BitmapSource.Create(400, 200, 96, 96, System.Windows.Media.PixelFormats.Gray8, null, new byte[400 * 200], 400);
        using var file = new MemoryStream();
        new System.Windows.Media.Imaging.PngBitmapEncoder { Frames = { System.Windows.Media.Imaging.BitmapFrame.Create(pixels) } }.Save(file);
        return file.ToArray();
    }

    private static ListContent SampleList()
    {
        var list = new ListContent("Files")
        {
            About = "What bots offer in this channel.",
            Empty = "Nothing yet",
            HasFilter = true,
            TakesSeveral = true,
            Buttons = [new("Get", _ => { }), new("Clear the list", _ => { }) { NeedsRow = false }],
        };
        list.Set([new("1", "holiday.zip, 12 MB, from bot"), new("2", "music.zip, 80 MB, from bot")]);
        return list;
    }

    private static ScriptEditor Editor(ChatApp app)
    {
        app.Extensions.Make("hello");
        return new ScriptEditor(null, app, "hello");
    }

    /// <summary>A mistake is saved and gone to, and without one the script loads.</summary>
    private static IEnumerable<string> LookAtEditor(ScriptEditor editor, ChatApp app)
    {
        var first = editor.Text.Text;
        editor.Text.Text = "let a = 1;\r\nlet b ! 2;";
        editor.SaveAndLoad();
        if (editor.Place() != (2, 7) || !editor.State.StartsWith("Line 2, column 7: ", StringComparison.Ordinal) || app.Extensions.Find("hello") is not null
            || File.ReadAllText(app.Extensions.ScriptPath("hello")) != "let a = 1;\nlet b ! 2;")
        {
            yield return $"The editor is at {editor.Place()} and says {editor.State}";
        }

        editor.Text.Text = first;
        editor.SaveAndLoad();
        if (editor.State != "None" || app.Extensions.Find("hello") is null)
        {
            yield return $"The script doesn't load: {editor.State}";
        }

        // What isn't saved is kept beside it, and goes once there is nothing to keep.
        var draft = app.Extensions.ScriptPath("hello") + ".unsaved";
        editor.Text.Text += "\n// more";
        editor.Keep();
        if (!File.Exists(draft) || !File.ReadAllText(draft).EndsWith("// more", StringComparison.Ordinal))
        {
            yield return "What isn't saved isn't kept";
        }

        editor.Text.Text = editor.Text.Text[..^8];
        editor.Keep();
        if (File.Exists(draft))
        {
            yield return "What was kept stays";
        }

        foreach (var problem in LookAtDrafts(editor, app, draft))
        {
            yield return problem;
        }

        app.Extensions.TurnOff("hello");
    }

    /// <summary>A draft that can't be written leaves the last one whole, is told once, and holds up closing until the user has said what to do.</summary>
    private static IEnumerable<string> LookAtDrafts(ScriptEditor editor, ChatApp app, string draft)
    {
        var saved = editor.Text.Text;
        editor.Text.Text = saved + "\n// one";
        editor.Keep();
        var one = File.ReadAllText(draft);

        editor.WriteDraft = _ => throw new IOException("No room left");
        editor.Text.Text = saved + "\n// two";
        List<string> asked = [];
        Func<ScriptEditor, string, string, UnkeptAnswer> Answering(params UnkeptAnswer[] answers) => (_, name, _) =>
        {
            asked.Add(name);
            return answers[asked.Count - 1];
        };
        if (editor.Keep() is null || File.ReadAllText(draft) != one)
        {
            yield return "A draft that can't be written doesn't leave the last one as it was";
        }

        editor.KeepWhileTyping();
        var told = editor.State;
        if (!told.StartsWith("Your unsaved changes can't be kept", StringComparison.Ordinal) || editor.State != told || app.Announcer.Last != told)
        {
            yield return $"A draft that can't be written is told as {told}, then {editor.State}, and {app.Announcer.Last} is spoken";
        }

        app.Announcer.Hint("something else");
        editor.KeepWhileTyping();
        if (app.Announcer.Last != "something else")
        {
            yield return "A draft that can't be written is told at every pause";
        }

        if (ScriptEditor.MayClose(Answering(UnkeptAnswer.TryAgain, UnkeptAnswer.Stay)) || !asked.SequenceEqual(["hello", "hello"]))
        {
            yield return $"Trying again and then staying asks about {string.Join(", ", asked)} or closes";
        }

        asked.Clear();
        if (!ScriptEditor.MayClose(Answering(UnkeptAnswer.Close)) || !ScriptEditor.MayClose(Answering()) || asked.Count != 1)
        {
            yield return "Letting go of the changes doesn't close, or is asked again";
        }

        editor.Text.Text += "!";
        asked.Clear();
        if (ScriptEditor.MayClose(Answering(UnkeptAnswer.Stay)))
        {
            yield return "Changes since the last question are lost without one";
        }

        editor.WriteDraft = null;
        editor.KeepWhileTyping();
        if (editor.State != "None" || !ScriptEditor.MayClose(Answering()) || !File.ReadAllText(draft).EndsWith("// two!", StringComparison.Ordinal))
        {
            yield return $"Once a draft can be written again, the editor says {editor.State} or closing asks";
        }

        // Undone, and closed before the pause in typing is over.
        editor.Text.Text = saved;
        editor.Keep();
        var brief = new ScriptEditor(null, app, "hello");
        brief.Text.Text = saved + "\n// three";
        brief.Keep();
        brief.Text.Text = saved;
        brief.Close();
        if (File.Exists(draft))
        {
            yield return "Changes that were undone are back the next time";
        }

        // One that can't be read isn't taken away unseen.
        File.WriteAllText(draft, "// four");
        using (File.Open(draft, FileMode.Open, FileAccess.Read, FileShare.Delete))
        {
            new ScriptEditor(null, app, "hello").Close();
        }

        if (!File.Exists(draft))
        {
            yield return "A draft that couldn't be read is gone";
        }

        File.Delete(draft);
    }

    private static ScreenContent SampleScreen()
    {
        var screen = new ScreenContent("Dice");
        var rolls = 0;
        void Draw() => screen.Set(
        [
            new("about", "", "Roll until you like it."),
            new("last", "Last roll", $"{rolls}") { IsLive = true, Buttons = [new("_Roll", () => { rolls++; Draw(); }), new("_Undo", () => { }) { IsEnabled = rolls > 0 }] },
        ]);
        Draw();
        return screen;
    }

    /// <summary>A button of a screen changes its text and the other button, and stays the same button.</summary>
    private static IEnumerable<string> LookAtScreen(ScreenWindow window)
    {
        static IEnumerable<T> All<T>(DependencyObject of) where T : DependencyObject =>
            LogicalTreeHelper.GetChildren(of).OfType<DependencyObject>().SelectMany(c => All<T>(c)).Concat(of is T own ? [own] : []);
        var roll = All<Button>(window).First(b => (string)b.Content == "_Roll");
        roll.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        var texts = All<TextBox>(window).Select(t => t.Text).ToList();
        if (!texts.SequenceEqual(["Roll until you like it.", "1"]) || !All<Button>(window).Contains(roll) || All<Button>(window).First(b => (string)b.Content == "_Undo") is { IsEnabled: false })
        {
            yield return $"The screen shows {string.Join(" | ", texts)} after a roll";
        }
    }

    /// <summary>Choosing a preset puts its formats in the fields.</summary>
    private static IEnumerable<string> LookAtPresets()
    {
        foreach (var (name, set, inherited) in new[] { ("Speech", SpeechFormats.Speech, null), ("Speech of a network", SpeechFormats.Speech, new SpeechFormats()), ("Reading", SpeechFormats.Reading, null), ("List", SpeechFormats.List, null) })
        {
            var window = new FormatsWindow(null, set, new SpeechFormats(), inherited);
            var all = LogicalTree(window).ToList();
            var choice = all.OfType<ComboBox>().Single();
            var content = (FrameworkElement)window.Content;
            window.Content = null;
            using var source = new HwndSource(new HwndSourceParameters(name, 640, 1000) { ParentWindow = MessageOnly, WindowStyle = 0 }) { RootVisual = content };
            void Settle()
            {
                content.Measure(new Size(640, 1000));
                content.Arrange(new Rect(content.DesiredSize));
                content.UpdateLayout();
                System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            }

            Settle();
            var boxes = all.OfType<TextBox>().Where(b => !b.IsReadOnly).Take(set.All.Length).ToList();
            for (var i = choice.Items.Count - set.Presets.Length; i < choice.Items.Count; i++)
            {
                choice.SelectedIndex = i;
                Settle();
                var formats = set.Presets[i - (choice.Items.Count - set.Presets.Length)].Formats;
                var wanted = set.All.Select(f => SpeechFormats.InUse(f, formats)).ToList();
                var read = boxes.Select(b => ((System.Windows.Automation.Provider.IValueProvider)UIElementAutomationPeer.CreatePeerForElement(b).GetPattern(PatternInterface.Value)).Value);
                if (!boxes.Select(b => b.Text).SequenceEqual(wanted) || !read.SequenceEqual(wanted) || choice.SelectedIndex != i)
                {
                    yield return $"{name}, {choice.Items[i]}: {string.Join(" | ", boxes.Select(b => b.Text))}";
                }
            }

            window.Close();
        }
    }

    /// <summary>Going through the presets of a plugin's text and back to Custom gives the user's own text again.</summary>
    private static IEnumerable<string> LookAtOwnText()
    {
        var setting = new ExtensionSetting("format", "Text", "a") { Presets = [("Short", "a"), ("Long", "a b")] };
        var form = new Form();
        var presets = form.AddChoice("Preset", ["Short", "Long", "Custom"], 0);
        var box = form.AddText("Text", "mine");
        SettingsWindow.LinkPresets(presets, setting, box);
        var seen = new List<string> { $"{presets.SelectedIndex} {box.Text}" };
        foreach (var index in new[] { 1, 0, 2 })
        {
            presets.SelectedIndex = index;
            seen.Add($"{presets.SelectedIndex} {box.Text}");
        }

        box.Text = "a b";
        seen.Add($"{presets.SelectedIndex} {box.Text}");
        box.Text = "a b!";
        presets.SelectedIndex = 0;
        presets.SelectedIndex = 2;
        seen.Add($"{presets.SelectedIndex} {box.Text}");
        if (!seen.SequenceEqual(["2 mine", "1 a b", "0 a", "2 mine", "1 a b", "2 a b!"]))
        {
            yield return $"Presets and own text: {string.Join(" | ", seen)}";
        }
    }

    /// <summary>Tab goes from the last link of a help page to its Close button, and doesn't stay in the page.</summary>
    private static IEnumerable<string> LookAtHelp()
    {
        foreach (var (links, body) in new[] { (0, "<h2>Keys</h2><p>None</p>"), (2, "<p><a href=\"https://a.example/\">A</a> <a href=\"https://b.example/\">B</a></p>") })
        {
            var window = new HelpWindow(null, "Help", body, _ => { });
            var all = LogicalTree(window).ToList();
            var page = all.OfType<WebBrowser>().Single();
            if (all.OfType<Button>().SingleOrDefault() is not { IsCancel: true, Content: "Close" })
            {
                yield return "Help has no Close button";
            }

            var content = (FrameworkElement)window.Content;
            window.Content = null;
            var isRead = false;
            page.LoadCompleted += (_, _) => isRead = true;
            using var source = new HwndSource(new HwndSourceParameters("Help", 640, 1000) { ParentWindow = MessageOnly, WindowStyle = 0 }) { RootVisual = content };
            for (var waited = System.Diagnostics.Stopwatch.StartNew(); !isRead && waited.Elapsed < TimeSpan.FromSeconds(20);)
            {
                System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(() => Thread.Sleep(5), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            }

            if (!isRead)
            {
                yield return "Help didn't show its page";
                continue;
            }

            List<(bool Next, bool Back)> told = [(PageView.IsLastStop(page.Document, isBack: false), PageView.IsLastStop(page.Document, isBack: true))];
            for (var i = 0; i < links; i++)
            {
                var link = PageView.Ask(PageView.Ask(page.Document, "getElementsByTagName", "a"), "item", i)!;
                link.GetType().InvokeMember("setActive", System.Reflection.BindingFlags.InvokeMethod, null, link, null, CultureInfo.InvariantCulture);
                told.Add((PageView.IsLastStop(page.Document, isBack: false), PageView.IsLastStop(page.Document, isBack: true)));
            }

            (bool, bool)[] wanted = links == 0 ? [(true, true)] : [(false, true), (false, true), (true, false)];
            if (!told.SequenceEqual(wanted))
            {
                yield return $"Help with {links} links leaves the page at {string.Join(", ", told)}";
            }

            window.Close();
        }
    }

    private static IEnumerable<object> LogicalTree(object from) =>
        from is DependencyObject parent ? LogicalTreeHelper.GetChildren(parent).Cast<object>().SelectMany(LogicalTree).Prepend(from) : [from];

    private static string Here([System.Runtime.CompilerServices.CallerFilePath] string path = "") => path;

    private static void Look(List<string> wrong, StringBuilder dump, string group)
    {
        var config = new NetworkConfig { Name = "Net", Host = "irc.test", Nick = "me", Bouncer = BouncerKind.Znc, Login = LoginKind.Certificate, ProxyUse = ProxyUse.On, AcceptedCertificates = ["x"] };
        var app = WindowThread.Make(config).App;
        Directory.CreateDirectory(app.Extensions.ScriptFolder);
        File.WriteAllText(Path.Combine(app.Extensions.ScriptFolder, "Example.js"), """
            // Says hello.
            // @version 1.0.0
            // @change 1.0.0 The first one
            applecat.variable("mood", "fine", "how it is");
            applecat.setting("format", { about: "Format of what it says", default: "$mood", variables: true, presets: { "Short": "$mood", "Long": "It is $mood" } });
            applecat.conversationSetting("line", { about: "Line here", default: "It is $mood", variables: true });
            applecat.setting("on", { about: "Format it", default: true });
            applecat.conversationSetting("here", { about: "Greet people here", default: false });
            applecat.setting("count", { about: "How many", default: 3, least: 1, most: 9 });
            applecat.setting("look", { about: "Look", default: "a", choices: { a: "First", b: "Second" }, tab: "More" });
            """);
        Assert.Null(app.Extensions.Load("Example", isPlugin: false));
        var network = app.Networks[0];
        var channel = network.Open("#my_cats", ConversationKind.Channel);
        var actions = new[] { new AppAction("a", "_Do it", "Ctrl+D", () => { }) };

        List<(string Name, Dialog Dialog)> Networks() =>
        [
            ("Networks", new NetworksWindow(null!, app)),
            ("Edit network", new NetworkEditor(null!, app, config, isNew: false)),
            ("Edit network with NickServ", new NetworkEditor(null!, app, new NetworkConfig { Login = LoginKind.NickServ }, isNew: true)),
            ("Edit network with a certificate", new NetworkEditor(null!, app, new NetworkConfig { Login = LoginKind.Certificate }, isNew: true)),
            ("Edit network with soju", new NetworkEditor(null!, app, new NetworkConfig { Bouncer = BouncerKind.Soju }, isNew: true)),
        ];

        List<(string Name, Dialog Dialog)> SettingsDialogs() =>
        [
            ("Settings", new SettingsWindow(null!, app.Preferences, actions, (_, _, _) => { }, extensions: app.Extensions.Loaded, app: app)),
        ];

        List<(string Name, Dialog Dialog)> Layout() =>
        [
            ("Settings with their own layout", new SettingsWindow(null!, new Preferences { Layout = MessageLayout.Custom }, actions, (_, _, _) => { })),
        ];

        List<(string Name, Dialog Dialog)> ColorsDialogs() =>
        [
            ("Speech formats", new FormatsWindow(null, SpeechFormats.Speech, app.Preferences.SpeechFormats, null)),
            ("Message formats", new FormatsWindow(null, SpeechFormats.List, new(), null)),
            ("Reading order", new FormatsWindow(null, SpeechFormats.Reading, new(), null)),
            ("Colors", new ColorsWindow(null, new Preferences { Colors = new() { ["op"] = "orange", ["bot"] = "what" }, ColorTheme = ColorThemes.Own[0] })),
            ("Color themes", new ColorThemesWindow(null, app.DataFolder, app.Preferences)),
            ("Color of text", new TextColorWindow(null, app.Preferences)),
            ("Emoji", new EmojiWindow(null, "Emoji", SkinTone.None)),
            ("Speech formats of a network", new FormatsWindow(null, SpeechFormats.Speech, new(), app.Preferences.SpeechFormats)),
            ("Remove network", new RemoveWindow(null!, "Libera", "Remove Libera and its saved passwords?")),
            ("Buffer", new ConversationWindow(null!, channel)),
            ("Encryption", new EncryptionWindow(null!, network.OpenChat("ann"))),
            ("Back up", new BackupWindow(null)),
            ("Restore", new RestoreWindow(null, new BackupContents(true, true, true))),
            ("Files", new FilesWindow(null!, app)),
        ];

        List<(string Name, Dialog Dialog)> Scripts() =>
        [
            ("Scripts", new ScriptsWindow(null!, app)),
            ("Scripts, left behind", Leftovers(app, hasSome: true)),
            ("Scripts, nothing left behind", Leftovers(new TestApp().App, hasSome: false)),
            ("Remove a script", Removing(app)),
            ("Edit script", Editor(app)),
            ("Changes that can't be kept", new UnkeptWindow(null, "hello", "There is not enough space on the disk.")),
            ("What's new", new NewsWindow(null, "Example", "You have 1.0.0. 1.1.0 is available.", [new("1.1.0", ["Something new"])], canUpdate: true, _ => { })),
            ("Get scripts and plugins", new CatalogWindow(null, app)),
            ("List", new ListWindow(null, SampleList())),
            ("Screen", new ScreenWindow(null, SampleScreen())),
            ("Empty list", new ListWindow(null, new ListContent("Rolls") { Empty = "No rolls yet" })),
            ("Question", new QuestionWindow(null, app, new Question("Search for files", "Several words can be in any order.",
            [
                new("words", "Words"), new("isExact", "Whole words only", "off") { Kind = Core.Extensions.ExtensionSettingKind.Switch },
                new("most", "Most results", "50") { Kind = Core.Extensions.ExtensionSettingKind.Number, Least = 1 },
            ]))),
            ("Yes or no", new QuestionWindow(null, app, new Question("Clear the list?", "Finished ones are removed.", []) { Yes = "Clear" })),
            ("Picture", PictureFor(app, new("Feeding cats", "A gray cat beside a bowl", SamplePicture(), "https://example.org/cats"))!),
            ("Update", new UpdateWindow(null, app, new Updater(app, "0.1.0"), new("0.2.0", false, "## New\n- **More**", new("https://example.org/"), new("https://example.org/a"), 5, ""), _ => { }, () => Task.CompletedTask)),
            ("Install", new InstallWindow(null, app, Package())),
            ("Import networks", new ImportWindow(null, app, Importing.Read("N=Example\nI=ann\nP=secret\nL=6\nF=4\nS=irc.example.org/6697\nJ=#cats\n\nN=Other\nS=irc.other.example\n"))),
        ];

        List<(string Name, Dialog Dialog)> Tools() =>
        [
            ("Your buffer", new OwnBufferWindow(null!, app, null, channel)),
            ("Levels", new LevelsWindow(null!, "Levels", Levels.All)),
            ("Go to", new GoToWindow(null!, app)),
            ("Search", new SearchWindow(null!, app, channel, "")),
            ("Timers", new TimersWindow(null, app, channel)),
            ("Add sound of a person", new PersonSoundWindow(null, null, "", app.DataFolder, ["Net"], _ => { }, _ => null)),
            ("Add shortcut", new ShortcutWindow(null, new(actions, new()), null, () => [])),
            ("Choose what it does", new BindChoiceWindow(null, BindChoice.All(actions, [("_File", ["networks"])], app, new(actions, new())))),
            ("Manage people sounds", new PeopleSoundsWindow(null, app.DataFolder, _ => { }, _ => { }, _ => ["ann"], (_, _) => { })),
            ("Change sound of a person", new PersonSoundWindow(null, new() { Who = "ann", Sound = @"C:\ann.wav", Place = PersonPlace.Channels, Channels = "#a,#b", Network = "Net" }, "", app.DataFolder, ["Net"], _ => { }, _ => null)),
            ("Add timer", new FieldsWindow(null!, "Add timer", null, TimersWindow.Fields("timer1"))),
            ("Scheduled messages", new LaterWindow(null, app)),
            ("Send later", new FieldsWindow(null!, "Send later to #cats", null, LaterWindow.Fields(app, "hello", ""))),
            ("Bookmarks", new BookmarksWindow(null, app)),
            ("Layouts", new LayoutsWindow(null!, app)),
            ("Mentions", new FoundWindow(null, app, channel, isLinks: false)),
            ("Links", new FoundWindow(null, app, channel, isLinks: true)),
        ];

        List<(string Name, Dialog Dialog)> Other() =>
        [
            ("Channel list", new ChannelListWindow(null!, app, network)),
            ("Channel tools", new ChannelWindow(null!, channel)),
            ("Add bouncer", new FieldsWindow(null!, "Add bouncer", null, NetworksWindow.BouncerFields(app))),
            ("ZNC", new BouncerWindow(null!, app, network)),
            ("soju", new BouncerWindow(null!, WindowThread.Make(new NetworkConfig { Bouncer = BouncerKind.Soju }).App is var other ? other : null!, other.Networks[0])),
            ("IRCop tools", new OperatorWindow(null!, app, channel)),
            ("Setup", new SetupWindow(null!, app)),
            ("About", new AboutWindow(null!, "C:\\Data", app)),
            ("Ignored", new IgnoredWindow(null!, network)),
            ("Nick color", new NickColorWindow(null, network, "ann")),
            ("Add nick color", new NickColorWindow(null, network, "")),
            ("Saved history", new SavedHistoryWindow(null, app)),
            ("Export history", new ExportWindow(null, app, [new(network.Config.Id, "#cats", 1, default, default)], "#cats")),
            ("Import old logs", new ImportLogsWindow(null, app)),
            ("Find a setting", new FindSettingWindow(null, [new("Speech", "Speech, What is spoken", new CheckBox())])),
            ("Debug report", TextWindow.ForReport(null!, app)),
            ("Message", TextWindow.ForMessage(null!, new ChatLine(app.Wording) { Time = DateTimeOffset.Now, Kind = LineKind.Message, Sender = "ann", Text = "See https://example.org" }, () => { }, () => { })),
            ("Edit network with a password", new NetworkEditor(null!, app, new NetworkConfig { Login = LoginKind.Password }, isNew: true)),
            ("Fields", new FieldsWindow(null!, "Fields", "What it is about", new Field("_Name"), new Field("Pass_word", Kind: FieldKind.Password), new Field("_On", "on", FieldKind.Check))),
            ("Pasted command", new ChoiceWindow(null!, "Pasted command", "You pasted this _command", "/quit", "_Run it", "_Send it as a message")),
            ("Ask", new AskWindow(null!, "Ask", "_First", "", "_Second")),
            ("Certificate", new CertificateWindow(null, "Net", "It expired", "irc.test", "AA:BB")),
        ];

        var all = group switch
        {
            "Networks" => Networks(),
            "Settings" => SettingsDialogs(),
            "Layout" => Layout(),
            "Colors" => ColorsDialogs(),
            "Scripts" => Scripts(),
            "Tools" => Tools(),
            "Other" => Other(),
            _ => throw new ArgumentOutOfRangeException(nameof(group)),
        };
        foreach (var (name, dialog) in all)
        {
            if (AutomationProperties.GetIsDialog(dialog) || dialog.ReadLocalValue(AutomationProperties.IsDialogProperty) == DependencyProperty.UnsetValue)
            {
                wrong.Add($"{name} says that it is a dialog, so screen readers read all of it when it opens");
            }

            if (dialog is ScriptEditor editor)
            {
                wrong.AddRange(LookAtEditor(editor, app));
            }

            if (dialog is ScreenWindow screen)
            {
                wrong.AddRange(LookAtScreen(screen));
            }

            // WPF tells nothing about what has no window, so it gets one that can't be shown.
            var content = (FrameworkElement)dialog.Content;
            dialog.Content = null;
            using var source = new HwndSource(new HwndSourceParameters(name, 1000, 4000) { ParentWindow = MessageOnly, WindowStyle = 0 }) { RootVisual = content };
            var pages = Under(content).OfType<Pages>().FirstOrDefault();
            if (name is "Settings" or "Edit network" or "Buffer")
            {
                var format = pages!.Fields().SingleOrDefault(f => f.Name == "Say formatting")?.Field as ComboBox;
                if (format is null || format.SelectedItem is not "Struck out only" || !format.Items.Cast<string>().SequenceEqual(["Off", "Struck out only", "All"]))
                {
                    wrong.Add($"{name}: Say formatting lacks its three choices or its usual value");
                }
            }

            if (name == "Buffer")
            {
                wrong.AddRange(LookAtFilled(pages!, name, "It is fine"));
            }

            if (dialog is ExportWindow export)
            {
                // What was chosen the last time is there again, and comes out the same.
                var (choice, problem, _) = export.Read();
                if (problem is not null || choice != app.LastExport)
                {
                    wrong.Add($"The export begins with {choice} and not {app.LastExport}: {problem}");
                }
            }

            if (name == "Settings")
            {
                wrong.AddRange(LookAtFinding(pages!));
                wrong.AddRange(LookAtFilled(pages!, name, "fine"));
                wrong.AddRange(LookAtNumberKeys(pages!));

                // A script's own page lists what the script adds, and the others list everything.
                var lists = pages!.Fields().Select(f => FormOf(f.Field)).Distinct().SelectMany(Under).OfType<TextBox>().Where(b => b.IsReadOnly && b.Text.StartsWith('$') && b.Text.Contains(": ")).Select(b => b.Text).ToList();
                if (lists.Count(l => l == "$mood: how it is") != 1 || lists.Count < 4 || lists.Any(l => l != "$mood: how it is" && !(l.Contains("$J: ") && l.Contains("$example.mood: "))))
                {
                    wrong.Add("The variables listed are not those that apply: " + string.Join(" / ", lists.Select(l => $"{l.Split('\n').Length} from {l.Split('\n')[0].Trim()} to {l.Split('\n')[^1].Trim()}")));
                }
            }

            if (pages is not null)
            {
                wrong.AddRange(pages.Names.GroupBy(n => n).Where(g => g.Count() > 1).Select(g => $"{name}: \"{g.Key}\" is the name of more than one page or tab"));
            }

            // Left alone, WPF goes through each row of a list with it. From a button at the bottom it goes round the page's tabs too.
            var before = pages?.Place;
            List<(int Page, int Tab)> seen = [];
            do
            {
                var ctrlTab = new KeyEventArgs(new Held(Key.LeftCtrl), source, 0, Key.Tab) { RoutedEvent = Keyboard.KeyDownEvent };
                content.RaiseEvent(ctrlTab);
                if (!ctrlTab.Handled)
                {
                    wrong.Add($"{name} leaves Ctrl+Tab to WPF");
                    break;
                }

                if (pages is not null)
                {
                    seen.Add(pages.Place);
                }
            }
            while (pages is not null && pages.Place != before && seen.Count < 50);
            if (pages is not null && (seen.Distinct().Count() != Math.Max(1, pages.TabCount) || seen.Exists(p => p.Page != before!.Value.Page)))
            {
                wrong.Add($"{name}: Ctrl+Tab doesn't go round the tabs of the open page");
            }

            foreach (var tabs in pages?.Tabbed ?? [])
            {
                wrong.AddRange(ArrowsMiss(tabs, source).Select(m => $"{name}: {m}"));

                // More rows are hard to follow. This is as wide as they are in Settings at first.
                tabs.Measure(new Size(570, 500));
                tabs.Arrange(new Rect(0, 0, 570, 500));
                if (tabs.Items.Cast<TabItem>().Select(i => Math.Round(i.TranslatePoint(new Point(0, i.ActualHeight / 2), tabs).Y / 10)).Distinct().Count() > 1)
                {
                    wrong.Add($"{name}: the tabs of {AutomationProperties.GetName(tabs)} don't fit in one row");
                }
            }

            for (var page = 0; page < (pages?.Count ?? 1); page++)
            {
                var where = pages is null ? name : $"{name}, {pages.Select(page)}";
                content.Measure(new Size(1000, 4000));
                content.Arrange(new Rect(content.DesiredSize));
                content.UpdateLayout();
                var told = Read(new FrameworkElementAutomationPeer(content), 0).ToList();
                dump.AppendLine(where);
                told.ForEach(t => dump.AppendLine(CultureInfo.InvariantCulture, $"{new string(' ', (t.Depth * 2) + 2)}{t.Type}: {t.Name}{(t.Keys.Length > 0 ? ", " + t.Keys : "")}"));
                wrong.AddRange(Wrong(told).Select(w => $"{where}: {w}"));
                wrong.AddRange(LinesMissed(content).Select(w => $"{where}: {w}"));
            }

            dialog.Close();
        }

        if (group == "Other")
        {
            wrong.AddRange(LookAtFilters(app, channel));
        }
    }

    /// <summary>What a filter leaves is said once, when typing has paused.</summary>
    private static IEnumerable<string> LookAtFilters(ChatApp app, Conversation channel)
    {
        foreach (var what in new[] { "naps", "naps and treats" })
        {
            channel.Add(new ChatLine(app.Wording) { Kind = LineKind.Message, Sender = "ann", Text = $"me: {what}", Time = DateTimeOffset.UtcNow, IsMention = true });
        }

        List<string> said = [];
        void Pass(Func<bool> isEnough)
        {
            for (var since = Environment.TickCount64; !isEnough() && Environment.TickCount64 - since < 4000;)
            {
                Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                Thread.Sleep(10);
            }
        }

        var making = FoundWindow.MakeAsync(null, app, channel, isLinks: false);
        Pass(() => making.IsCompleted);
        app.Announcer.Answered += said.Add;
        foreach (var (window, steps) in new (Window, (string, string)[])[]
        {
            (making.Result, [("treats", "1 mention"), ("naps", "2 mentions"), ("dogs", "0 mentions")]),
            (new ListWindow(null, SampleList(), said.Add), [("music", "1 of 2"), ("dogs", "Nothing found")]),
        })
        {
            var box = LogicalTree(window).OfType<TextBox>().First(b => !b.IsReadOnly);
            foreach (var (typed, wanted) in steps)
            {
                said.Clear();
                box.Text = typed[..2];
                box.Text = typed;
                Pass(() => said.Count > 0);
                if (!said.SequenceEqual([wanted]))
                {
                    yield return $"{window.Title} says \"{string.Join(" | ", said)}\" for {typed}, and not {wanted}";
                }
            }

            window.Close();
        }

        app.Announcer.Answered -= said.Add;
    }

    /// <summary>What a screen reader reads as the caret goes from line to line, and as it goes through the text itself.</summary>
    /// <summary>The time and the nick stand on the line of the message, also with more room between lines.</summary>
    private static List<string> LookAtLineHeight()
    {
        List<string> wrong = [];
        var app = WindowThread.Make(new NetworkConfig { Name = "Net", Host = "irc.test", Nick = "me", Channels = [new() { Name = "#cats" }] }).App;
        var cats = app.Networks[0].Find("#cats")!;
        cats.Add(new(app.Wording) { Time = new DateTimeOffset(2026, 12, 26, 12, 0, 0, TimeSpan.Zero), Kind = LineKind.Message, Level = Levels.Public, Sender = "ann", Text = "purr" });
        static IEnumerable<TextBlock> Blocks(DependencyObject from) => Enumerable.Range(0, VisualTreeHelper.GetChildrenCount(from))
            .Select(i => VisualTreeHelper.GetChild(from, i)).SelectMany(c => c is TextBlock text ? [text] : Blocks(c));
        foreach (var layout in new[] { MessageLayout.Line, MessageLayout.Columns, MessageLayout.Grouped })
        {
            foreach (var height in new[] { 100, 250 })
            {
                (app.Preferences.Layout, app.Preferences.LineHeight, app.Preferences.ShownTime) = (layout, height, TimePlace.Before);
                var list = new MessageList { Preferences = app.Preferences };
                using var source = new HwndSource(new HwndSourceParameters("Heights", 600, 400) { ParentWindow = -3, WindowStyle = 0 }) { RootVisual = list };
                list.Show(cats);
                list.Arrange(new Rect(0, 0, 600, 400));
                list.UpdateLayout();
                // The first is the date.
                var lines = Blocks(list).Where(b => b.ActualHeight > 0).Skip(1).Select(b => b.TranslatePoint(new Point(0, b.BaselineOffset), list).Y).ToList();

                var first = lines.Take(layout == MessageLayout.Line ? 2 : layout == MessageLayout.Columns ? 3 : 2).ToList();
                if (first.Count < 2 || first.Max() - first.Min() > 1)
                {
                    wrong.Add($"With {layout} and a line height of {height}%, the parts of a message stand at {string.Join(", ", lines.Select(l => l.ToString("0.0", CultureInfo.InvariantCulture)))}");
                }
            }
        }

        return wrong;
    }

    [Fact]
    public Task Blank_lines_of_a_message_are_only_that() => windows.Run(() =>
    {
        var t = WindowThread.Make();
        var line = new ChatLine(t.App.Wording) { Kind = LineKind.Message, Time = t.App.Clock.GetUtcNow(), Sender = "ann", Text = "one\n\n\u0002three\u0002\n\n\nsix" };
        var view = TextWindow.ForMessage(WindowOf(t.App), line, () => { }, null);
        try
        {
            var box = Assert.Single(LogicalTree(view).OfType<RichTextBox>());
            var content = (FrameworkElement)view.Content!;
            view.Content = null;
            using var source = Unseen(content, 640, 360);
            var text = (ITextProvider)UIElementAutomationPeer.CreatePeerForElement(box).GetPattern(PatternInterface.Text)!;
            List<string> read = [];
            for (var at = box.Document.ContentStart.GetLineStartPosition(0); at is not null;)
            {
                box.CaretPosition = at;
                var range = text.GetSelection()[0];
                range.ExpandToEnclosingUnit(TextUnit.Line);
                read.Add(range.GetText(-1).Trim('\r', '\n'));
                at = at.GetLineStartPosition(1, out var moved);
                if (moved == 0)
                {
                    break;
                }
            }

            Assert.StartsWith("one||three|||six||", string.Join('|', read), StringComparison.Ordinal);
        }
        finally
        {
            view.Close();
        }
    });

    /// <summary>Links in what /help says show other help in its place, and Back returns to where they were.</summary>
    [Fact]
    public Task Links_in_the_help_show_other_help() => windows.Run(async () =>
    {
        HelpText Of(string name, string other) => new("Help for " + name, [$"/{name}. Does it", "See also /help " + other], asked => asked == other ? Of(other, name) : null);
        List<(HelpText Text, int Before)> shown = [];
        var window = new HelpTextWindow(null, Of("join", "set timestamps"), [], _ => { }, () => { }, (next, before) => shown.Add((next, before.Count())));
        Assert.Equal(["_All commands", "Close"], LogicalTree(window).OfType<Button>().Select(b => (string)b.Content));
        var page = Assert.Single(LogicalTree(window).OfType<WebBrowser>());
        var content = (FrameworkElement)window.Content;
        window.Content = null;
        var isRead = false;
        page.LoadCompleted += (_, _) => isRead = true;
        using (var source = new HwndSource(new HwndSourceParameters("Help", 640, 1000) { ParentWindow = MessageOnly, WindowStyle = 0 }) { RootVisual = content })
        {
            for (var i = 0; i < 1000 && !isRead; i++)
            {
                await Task.Delay(10);
            }

            var link = PageView.Ask(PageView.Ask(page.Document, "getElementsByTagName", "a"), "item", 0)!;
            var asked = HelpText.AskedBy(PageView.Ask(link, "href") as string);
            Assert.Equal("set timestamps", asked);

            // On the Windows Server of GitHub, a click on a link in a page never came back.
            if (Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "InstallationType", null) is "Server")
            {
                window.Ask(asked!);
            }
            else
            {
                link.GetType().InvokeMember("click", System.Reflection.BindingFlags.InvokeMethod, null, link, null, CultureInfo.InvariantCulture);
            }

            for (var i = 0; i < 300 && shown.Count == 0; i++)
            {
                await Task.Delay(10);
            }
        }

        window.Close();
        Assert.Equal(("Help for set timestamps", 1), (Assert.Single(shown).Text.Title, shown[0].Before));

        var second = new HelpTextWindow(null, shown[0].Text, [Of("join", "part")], _ => { }, () => { }, (next, before) => shown.Add((next, before.Count())));
        var back = LogicalTree(second).OfType<Button>().First();
        Assert.Equal("_Back", back.Content);
        back.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        second.Close();
        Assert.Equal(("Help for join", 0), (shown[1].Text.Title, shown[1].Before));
    });

    private static List<string> LookAtLines()
    {
        static string Read(ITextRangeProvider range) => range.GetText(-1).Trim('\r', '\n');
        List<string> wrong = [];
        void Is(string expected, string found, string what)
        {
            if (expected != found)
            {
                wrong.Add($"{what}: {found}, not {expected}");
            }
        }

        foreach (var end in new[] { "\r\n", "\n" })
        {
            var box = new FieldText { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Text = $"one{end}{end}three{end}{end}{end}six{end}" };
            using var source = new HwndSource(new HwndSourceParameters("Lines", 400, 300) { ParentWindow = -3, WindowStyle = 0 }) { RootVisual = box };
            box.UpdateLayout();
            var text = (ITextProvider)UIElementAutomationPeer.CreatePeerForElement(box).GetPattern(PatternInterface.Text)!;
            List<string> lines = [];
            for (var i = 0; i < box.LineCount; i++)
            {
                box.CaretIndex = box.GetCharacterIndexFromLineIndex(i);
                var line = text.GetSelection()[0];
                line.ExpandToEnclosingUnit(TextUnit.Line);
                lines.Add(Read(line));
            }

            Is("one||three|||six|", string.Join('|', lines), "each line where the caret is");
            var at = text.DocumentRange.Clone();
            at.MoveEndpointByRange(TextPatternRangeEndpoint.End, at, TextPatternRangeEndpoint.Start);
            at.ExpandToEnclosingUnit(TextUnit.Line);
            List<string> gone = [Read(at)];
            for (var i = 0; i < 5; i++)
            {
                at.Move(TextUnit.Line, 1);
                gone.Add(Read(at));
            }

            Is("one||three|||six", string.Join('|', gone), "each line when going down without the caret");
            at.Move(TextUnit.Line, -3);
            Is("three", Read(at), "three lines up");
            Is(box.Text, text.DocumentRange.GetText(-1), "the whole text");
        }

        return wrong;
    }

    /// <summary>Every setting can be found by its name, and a plugin's presets fill in its text.</summary>
    private static IEnumerable<string> LookAtFinding(Pages pages)
    {
        var all = pages.Fields().ToList();
        foreach (var field in all.Where(f => f.Name.Length == 0))
        {
            yield return $"A {field.Field.GetType().Name} in {field.Place} can't be found, because it has no name";
        }

        foreach (var (text, first) in new[] { ("otr requests", "OTR requests, in Privacy and security, Encryption"), ("who typing", "In the background, speak who is typing, in Speech, In the background"), ("show who is typing", "Show who is typing, in Writing, Typing") })
        {
            if (FindSettingWindow.Matching(all, text).FirstOrDefault()?.ToString() is var found && found != first)
            {
                yield return $"\"{text}\" finds {found}";
            }
        }

        // One choice moves the settings behind it, and shows when they are no longer its own.
        T Of<T>(string name) where T : class => (T)(object)all.Single(f => f.Name == name).Field;
        var space = Of<ComboBox>("Space");
        space.SelectedIndex = (int)Density.Compact;
        var isCompact = Of<CheckBox>("Compact lists and bars").IsChecked == true && Of<ComboBox>("Spacing").SelectedIndex == (int)MessageSpacing.Tight;
        Of<ComboBox>("Spacing").SelectedIndex = (int)MessageSpacing.Relaxed;
        if (!isCompact || space.SelectedIndex != (int)Density.Custom)
        {
            yield return $"Space is {space.SelectedItem} for relaxed spacing with compact lists";
        }

        if (Of<RowList>("Keyboard shortcuts").Rows<Shortcut>() is var bound && (!bound.Any() || bound.Any(s => s.Keys.Length == 0) || bound.Any(s => s.Does.StartsWith('/'))))
        {
            yield return "The shortcuts have something in them that has no keys";
        }

        var preset = (ComboBox)all.Single(f => f.Name == "Format of what it says: preset").Field;
        var box = (TextBox)all.Single(f => f.Name == "Format of what it says").Field;
        List<string> seen = [box.Text];
        preset.SelectedIndex = 1;
        seen.Add(box.Text);
        box.Text = "mine";
        if (!seen.SequenceEqual(["$mood", "It is $mood"]) || preset.SelectedItem as string != "Custom")
        {
            yield return $"The presets gave {string.Join(" | ", seen)}, and then {preset.SelectedItem}";
        }
    }

    /// <summary>A keyboard with only these keys held down, whatever is held on the real one.</summary>
    private sealed class Held(params Key[] keys) : KeyboardDevice(InputManager.Current)
    {
        protected override KeyStates GetKeyStatesFromSystem(Key key) => keys.Contains(key) ? KeyStates.Down : KeyStates.None;
    }

    // The person at the computer may be holding Ctrl or Shift.
    private static void WaitForKeys()
    {
        for (var wait = 0; Keyboard.Modifiers != ModifierKeys.None && wait < 500; wait++)
        {
            Thread.Sleep(20);
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.Background);
        }
    }

    /// <summary>Goes through the tabs with the arrow keys, there and back.</summary>
    private static IEnumerable<string> ArrowsMiss(Tabs tabs, PresentationSource source)
    {
        foreach (var (key, step) in new[] { (Key.Right, 1), (Key.Left, -1), (Key.Down, 1), (Key.Up, -1) })
        {
            tabs.SelectedIndex = step > 0 ? 0 : tabs.Items.Count - 1;
            for (var i = 0; i < tabs.Items.Count; i++)
            {
                var expected = step > 0 ? i : tabs.Items.Count - 1 - i;
                if (tabs.SelectedIndex != expected)
                {
                    yield return $"{key} went to tab {tabs.SelectedIndex} instead of {expected}";
                }

                WaitForKeys();
                ((TabItem)tabs.SelectedItem).RaiseEvent(new KeyEventArgs(new Held(), source, 0, key) { RoutedEvent = Keyboard.KeyDownEvent });
            }
        }

        tabs.SelectedIndex = 0;
    }

    private static IEnumerable<string> Wrong(List<Told> told)
    {
        foreach (var t in told.Where(t => t.TakesFocus && t.Type is not (AutomationControlType.Pane or AutomationControlType.Custom)))
        {
            if (string.IsNullOrWhiteSpace(t.Name))
            {
                yield return $"a {t.Type} without a name";
            }

            // The names of settings, people and channels may have one.
            if (t.Name.Contains('_', StringComparison.Ordinal) && t.Type is not (AutomationControlType.ListItem or AutomationControlType.DataItem))
            {
                yield return $"\"{t.Name}\" has an underscore";
            }

            if (t.Keys.Length > 0 && t.Keys != "Ctrl+F" && !(t.Keys.Length == 5 && t.Keys.StartsWith("Alt+", StringComparison.Ordinal)))
            {
                yield return $"\"{t.Name}\" has the keys \"{t.Keys}\"";
            }
        }

        foreach (var same in told.Where(t => t.Keys.Length > 0).GroupBy(t => t.Keys).Where(g => g.Count() > 1))
        {
            yield return $"{same.Key} is for {string.Join(" and ", same.Select(t => $"\"{t.Name}\""))}";
        }

        foreach (var (first, second) in told.Zip(told.Skip(1)).Where(p => p.Second.Type == AutomationControlType.Text && p.Second.Depth > p.First.Depth && p.First.Type != AutomationControlType.Pane))
        {
            yield return $"\"{first.Name}\" has its text again: \"{second.Name}\"";
        }

        if (told.Count == 0)
        {
            yield return "nothing is told";
        }
        else if (told[^1] is not { Type: AutomationControlType.Button, Name: "OK" or "Cancel" or "Close" or "Later" or "Stay" })
        {
            yield return $"\"{told[^1].Name}\" comes after the last button";
        }
    }

    private static IEnumerable<Told> Read(AutomationPeer peer, int depth)
    {
        // Another page may have come since.
        peer.ResetChildrenCache();
        foreach (var child in peer.GetChildren() ?? [])
        {
            if (child is UIElementAutomationPeer { Owner: var owner } && owner.Visibility != Visibility.Visible)
            {
                continue;
            }

            var isTold = child.IsControlElement();
            if (isTold)
            {
                yield return new Told(depth, child.GetAutomationControlType(), child.GetName(), child.GetAccessKey() + child.GetAcceleratorKey(), child.IsKeyboardFocusable());
            }

            foreach (var more in Read(child, isTold ? depth + 1 : depth))
            {
                yield return more;
            }
        }
    }

    /// <summary>Text that can only be read has to let the arrows go through it, or a screen reader stays on its first line.</summary>
    private static IEnumerable<string> LinesMissed(DependencyObject content)
    {
        foreach (var box in Under(content).OfType<TextBox>().Where(b => b is { IsReadOnly: true, LineCount: > 1 }))
        {
            for (var line = 1; line < box.LineCount; line++)
            {
                box.CaretIndex = box.GetCharacterIndexFromLineIndex(line - 1);
                EditingCommands.MoveDownByLine.Execute(null, box);
                if (box.GetLineIndexFromCharacterIndex(box.CaretIndex) != line)
                {
                    yield return $"Down doesn't reach line {line + 1} of \"{box.Text[..Math.Min(60, box.Text.Length)]}\"";
                    break;
                }
            }
        }
    }

    private static DependencyObject FormOf(DependencyObject field) => field is Form ? field : FormOf(LogicalTreeHelper.GetParent(field));

    /// <summary>The example of a script's text has what its own variables stand for.</summary>
    private static IEnumerable<string> LookAtFilled(Pages pages, string name, string expected)
    {
        var examples = pages.Fields().Select(f => FormOf(f.Field)).Distinct().SelectMany(Under).OfType<TextBox>().Where(b => b.IsReadOnly && AutomationProperties.GetName(b) == "Example").Select(b => b.Text).ToList();
        return examples.Contains(expected) ? [] : [$"{name}: the example of a script's text isn't {expected} but {string.Join(" | ", examples)}"];
    }

    private static IEnumerable<DependencyObject> Under(DependencyObject parent) =>
        LogicalTreeHelper.GetChildren(parent).OfType<DependencyObject>().SelectMany(c => Under(c).Prepend(c));

    /// <summary>
    /// Everything that can have a picture has one, and every layout draws. With APPLECAT_DUMP set,
    /// how they look is written beside it, at the usual scale and at twice that.
    /// </summary>
    private static List<string> LookAtPictures()
    {
        List<string> wrong = [];
        var needed = Enum.GetValues<Role>().Select(Icons.Of).Concat(Enum.GetValues<ConversationKind>().Select(Icons.Of)).Append("lock");
        wrong.AddRange(needed.Except(Icons.Names).Select(n => $"there is no icon \"{n}\""));
        var file = Environment.GetEnvironmentVariable("APPLECAT_DUMP");
        foreach (var (theme, isStrong) in new[] { (ThemeChoice.Light, false), (ThemeChoice.Dark, false), (ThemeChoice.Light, true), (ThemeChoice.Dark, true) })
        {
            Theme.Use(new Preferences { Theme = theme, HasHighContrast = isStrong });
            var all = new System.Windows.Controls.StackPanel { Width = 640 };
            all.SetResourceReference(System.Windows.Controls.Panel.BackgroundProperty, Theme.Back);
            var icons = new System.Windows.Controls.WrapPanel();
            foreach (var name in Icons.Names)
            {
                var icon = Icons.Make(name, 16, Theme.Text);
                icon.Margin = new Thickness(4);
                icons.Children.Add(icon);
            }

            all.Children.Add(icons);
            var custom = new SpeechFormats();
            Preferences[] ways =
            [
                new() { MessageRoles = RoleStyle.Icons, ListFormats = custom, ShowsNickShapes = true, HasHighContrast = isStrong },
                new() { Layout = MessageLayout.Columns, ShadesRows = true, HasDividers = true, ColorsEvents = true },
                new() { Layout = MessageLayout.Grouped, MessageRoles = RoleStyle.Words, ShowsNickShapes = true, HasHighContrast = isStrong },
                new() { Layout = MessageLayout.Custom, MessageRoles = RoleStyle.Icons, Colors = new() { ["nick"] = "purple" }, ColorsNicks = false },
            ];
            foreach (var way in ways)
            {
                var list = new MessageList { Preferences = way, ItemsSource = SampleLines.For(way), Height = 230 };
                Theme.PaintPreview(list.Resources, way);
                all.Children.Add(list);
            }

            using var source = new HwndSource(new HwndSourceParameters("Pictures", 640, 1000) { ParentWindow = MessageOnly, WindowStyle = 0 }) { RootVisual = all };
            all.Measure(new Size(640, 1000));
            all.Arrange(new Rect(0, 0, 640, 1000));
            all.UpdateLayout();
            foreach (var list in all.Children.OfType<MessageList>())
            {
                if (list.ItemContainerGenerator.ContainerFromIndex(0) is not MessageRow { ActualHeight: > 10 })
                {
                    wrong.Add($"the layout {list.Preferences.Layout} draws nothing");
                }

                if (list.LettersAcross("14:05") is < 40 or > 100)
                {
                    wrong.Add($"{list.LettersAcross("14:05")} letters fit across");
                }
            }

            foreach (var scale in file is { Length: > 0 } ? new[] { 1, 2 } : [])
            {
                var picture = new System.Windows.Media.Imaging.RenderTargetBitmap(640 * scale, 1000 * scale, 96 * scale, 96 * scale, System.Windows.Media.PixelFormats.Pbgra32);
                picture.Render(all);
                var png = new System.Windows.Media.Imaging.PngBitmapEncoder { Frames = { System.Windows.Media.Imaging.BitmapFrame.Create(picture) } };
                using var to = File.Create(Path.Combine(Path.GetDirectoryName(file)!, $"{theme}{(isStrong ? "-strong" : "")}-{scale}.png"));
                png.Save(to);
            }
        }

        return wrong;
    }

    /// <summary>What the message list remembers.</summary>
    private static List<string> LookAtList()
    {
        List<string> wrong = [];
        void Is(object? wanted, object? got, string what)
        {
            if (!Equals(wanted, got))
            {
                wrong.Add($"{what}: {got ?? "nothing"}, not {wanted ?? "nothing"}");
            }
        }

        var app = WindowThread.Make(new NetworkConfig { Name = "Net", Host = "irc.test", Nick = "me", Channels = [new() { Name = "#cats" }, new() { Name = "#dogs" }] }).App;
        var (cats, dogs) = (app.Networks[0].Find("#cats")!, app.Networks[0].Find("#dogs")!);
        ChatLine Line(int i) => new(app.Wording) { Time = new DateTimeOffset(2026, 12, 26, 12, 0, i, TimeSpan.Zero), Kind = LineKind.Message, Level = Levels.Public, Sender = "ann", Text = $"line {i}" };
        for (var i = 0; i < 30; i++)
        {
            cats.Add(Line(i));
        }

        var list = new MessageList();
        using var source = new HwndSource(new HwndSourceParameters("List", 600, 400) { ParentWindow = -3, WindowStyle = 0 }) { RootVisual = list };
        list.Show(cats);
        list.Arrange(new Rect(0, 0, 600, 400));
        list.UpdateLayout();
        Is(null, list.Selected, "nothing was gone to");
        Is("line 29", list.Step(-1)?.Text, "reading starts at the newest");
        Is("line 28", list.Step(-1)?.Text, "and goes up");
        Is("line 28", cats.Place?.Text, "the place is kept");
        list.Show(dogs);
        list.Show(cats);
        Is("line 28", (list.SelectedItem as ChatLine)?.Text, "coming back selects it");
        Is("line 28", list.Selected?.Text, "and it is what commands are about");
        cats.Add(Line(30));
        Is("line 28", (list.SelectedItem as ChatLine)?.Text, "new lines leave it selected");
        list.GoToEnd();
        Is("line 28", (list.SelectedItem as ChatLine)?.Text, "sending leaves it selected");
        Is(null, list.Selected, "commands are about the newest after sending");
        Is("line 30", list.Step(-1)?.Text, "and reading starts at the newest again");

        // Twice the size leaves room for half as many letters, and the list stays as wide.
        var across = list.LettersAcross("14:05");
        list.Preferences = new() { MessageSize = 200 };
        list.Measure(new Size(600, 400));
        list.Arrange(new Rect(0, 0, 600, 400));
        list.UpdateLayout();
        Is(300, (int)Math.Round(list.ActualWidth), "the width that is left at twice the size");
        Is(true, list.LettersAcross("14:05") < across / 2, "fewer letters fit across");
        list.Preferences = new();
        list.Measure(new Size(600, 400));
        list.Arrange(new Rect(0, 0, 600, 400));
        list.UpdateLayout();
        Is(across, list.LettersAcross("14:05"), "the usual size fits as many as before");

        // Several can be selected, in any order, and come in the order of the list.
        Is(0, list.Several.Count, "one isn't several");
        list.SelectedItems.Add(cats.Lines[^3]);
        list.SelectedItems.Add(cats.Lines[^2]);
        Is("line 28, line 29, line 30", string.Join(", ", list.Several.Select(l => l.Text)), "several");
        Is("line 29", list.Step(-1)?.Text, "going on");
        Is(0, list.Several.Count, "going on selects only one");
        var said = 0;
        list.AllSelected += () => said = list.Several.Count;
        list.SelectEverything();
        Is(31, said, "all are selected");
        list.GoTo(cats.Lines.First(l => !l.IsSeparator));
        Is("line 0", list.Selected?.Text, "the first of several");
        Is(null, list.StepTo(cats, StepTo.Mention, isBack: false).Line?.Text, "nothing mentions the user");
        Is(0, list.Several.Count, "is then the only one");
        list.GoToEnd();

        // Screen readers only know from Windows' own characters where a word ends.
        app.Current = dogs;
        var box = new WriteBox(app);
        using (var window = new HwndSource(new HwndSourceParameters("Box", 300, 100) { ParentWindow = -3, WindowStyle = 0 }) { RootVisual = box })
        {
            // Mentions are gone through from where the user is reading, or from the end.
            var other = WindowThread.Make(new NetworkConfig { Name = "Net", Host = "irc.test", Nick = "me", Channels = [new() { Name = "#birds" }] }).App;
            var birds = other.Networks[0].Find("#birds")!;
            for (var i = 0; i < 5; i++)
            {
                birds.Add(new(other.Wording) { Time = new DateTimeOffset(2026, 12, 26, 13, 0, i, TimeSpan.Zero), Kind = LineKind.Message, Level = Levels.Public, Sender = "ann", Text = $"bird {i}", IsMention = i is 1 or 4 });
            }

            var mentions = new MessageList();
            mentions.Show(birds);
            Is("bird 4", mentions.StepTo(birds, StepTo.Mention, isBack: true).Line?.Text, "the newest mention, also when it is the last message");
            Is("bird 1", mentions.StepTo(birds, StepTo.Mention, isBack: true).Line?.Text, "the one before it");
            Is(null, mentions.StepTo(birds, StepTo.Mention, isBack: true).Line?.Text, "none before that");
            Is("bird 1", mentions.Selected?.Text, "which stays there");
            Is("bird 4", mentions.StepTo(birds, StepTo.Mention, isBack: false).Line?.Text, "and the next one");
            Is("bird 3", mentions.StepTo(birds, StepTo.SamePerson, isBack: true).Line?.Text, "one of the same person");
            Is("No earlier link here", mentions.StepTo(birds, StepTo.Link, isBack: true).Problem, "no links");

            List<nint> told = [];
            var arrived = 0;
            void See(ref MSG message, ref bool isHandled)
            {
                if (message.message == 0x0102)
                {
                    told.Add(message.wParam);
                }
            }

            ComponentDispatcher.ThreadFilterMessage += See;
            window.AddHook((nint _, int message, nint _, nint _, ref bool _) =>
            {
                arrived += message == 0x0102 ? 1 : 0;
                return 0;
            });
            box.Show(dogs);

            box.Text = "/echo hi";
            foreach (var key in new[] { Key.A, Key.Space, Key.Back, Key.Enter })
            {
                box.RaiseEvent(new KeyEventArgs(new Held(), window, 0, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
            }

            box.Dispatcher.Invoke(() => { }, DispatcherPriority.SystemIdle);
            ComponentDispatcher.ThreadFilterMessage -= See;
            Is("", box.Text, "Enter empties the box");
            Is("32 8 13", string.Join(' ', told), "space, backspace and Enter are told");
            Is("0", $"{arrived}", "and never become text");

            // A command never stays, whether it exists or not. A message that can't be sent does.
            foreach (var (typed, left) in new[] { ("/nothinglikethis", ""), ("/join", ""), ("hello", "hello") })
            {
                box.Text = typed;
                box.RaiseEvent(new KeyEventArgs(new Held(), window, 0, Key.Enter) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
                box.Dispatcher.Invoke(() => { }, DispatcherPriority.SystemIdle);
                Is(left, box.Text, "what is left after sending " + typed);
            }

            // The same key again ends the style, unless plain text did that before.
            box.Text = "";
            List<string> styles = [];
            void Style(string name)
            {
                box.Format('\u0002', "Bold");
                styles.Add(app.Announcer.Last);
                Is(name, app.Announcer.Last, "a style at " + box.Text.Length);
            }

            Style("Bold");
            Style("Bold off");
            Style("Bold");
            box.Format('\u000f', "Plain");
            Style("Bold");
            box.Text = "\u0002hi\u0002";
            box.SelectAll();
            Style("Bold off");
            Is("hi", box.Text, "text whose style was taken off");

            // A nick at the start has what the user chose after it.
            box.Text = "";
            app.Preferences.NickSuffix = ",";
            box.Mention("ann");
            Is("ann, ", box.Text, "a nick at the start");
            app.Preferences.NickSuffix = ":";
            box.Text = "";

            // Without any network too, and Up brings it back, but no password.
            var empty = new WriteBox(app);
            void Press(Key key)
            {
                empty.RaiseEvent(new KeyEventArgs(new Held(), window, 0, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
                empty.Dispatcher.Invoke(() => { }, DispatcherPriority.SystemIdle);
            }

            foreach (var (typed, left, back) in new[] { ("/join #cats", "", "/join #cats"), ("hello", "hello", ""), ("/msg NickServ identify hunter2", "", "") })
            {
                empty.Text = typed;
                Press(Key.Enter);
                Is(left, empty.Text, "what is left without a network after sending " + typed);
                if (left.Length == 0)
                {
                    Press(Key.Up);
                    Is(back, empty.Text, "what Up brings back without a network after sending " + typed);
                }
            }

            // A pasted command stays one while more is pasted or written after its name.
            void Paste(string text)
            {
                box.RaiseEvent(new DataObjectPastingEventArgs(new DataObject(DataFormats.UnicodeText, text), false, DataFormats.UnicodeText));
                box.Insert(text);
            }

            box.Text = "";
            Paste("/echo one");
            Is(true, box.IsPasted, "a pasted command is known");
            Paste(" ");
            box.Insert("two");
            Is(true, box.IsPasted, "also with more pasted and written after it");
            box.Select(6, 3);
            Paste("1");
            Is("/echo 1 two", box.Text, "a part of it is replaced");
            Is(true, box.IsPasted, "and it is still the pasted one");
            box.SelectAll();
            box.SelectedText = "";
            Is(false, box.IsPasted, "nothing is left of it");
            box.Undo();
            Is("True /echo 1 two", $"{box.IsPasted} {box.Text}", "Undo brings it back, as the pasted one");
            box.Show(cats);
            Is(false, box.IsPasted, "another buffer has none");
            box.Insert("/echo mine");
            box.Show(dogs);
            Is(true, box.IsPasted, "it is still known in its own buffer");
            box.SelectAll();
            Paste("hello");
            Is(false, box.IsPasted, "a message in its place is none");
            box.SelectAll();
            Paste("/ec");
            Paste("ho one");
            Is(true, box.IsPasted, "a command can be pasted in parts");
            box.SelectAll();
            box.Insert("/");
            box.Insert("echo mine");
            Is(false, box.IsPasted, "one that is written in its place isn't pasted");
            box.Text = "";
            box.Insert("/me ");
            Paste("waves");
            Is(false, box.IsPasted, "only what follows the command was pasted");
            box.Show(cats);
            box.Text = "";
            box.Show(dogs);

            box.Text = "not sent yet";
            box.KeepDraft();
            Is("not sent yet", dogs.Draft, "what was written is handed over to be saved");
            box.Text = "\u05e9\u05dc\u05d5\u05dd, 1";
            Is("RightToLeft", box.FlowDirection.ToString(), "Hebrew runs from the right");
            Is("LeftToRight", Fields.DirectionOf("1. hi \u05e9").ToString(), "the first letter says which way");
            box.Text = "";
        }

        // How to choose a suggestion is said, and Enter does what the setting says.
        using (var window = new HwndSource(new HwndSourceParameters("Box", 300, 100) { ParentWindow = -3, WindowStyle = 0 }))
        {
            var suggestions = new Suggestions(app, box);
            suggestions.Show(Completion.Suggest(dogs, "/awa", 4));
            Is("True -1", $"{suggestions.IsOpen} {suggestions.Chosen}", "none is chosen by itself");
            suggestions.Move(1);
            Is(true, app.Announcer.Last.Contains(" 1 of ", StringComparison.Ordinal) && app.Announcer.Last.EndsWith("Enter to use it", StringComparison.Ordinal), app.Announcer.Last);
            suggestions.Move(1);
            Is(false, app.Announcer.Last.Contains("Enter", StringComparison.Ordinal), "the keys are said once");
            suggestions.Hide();
        }

        // What divides messages is a row to go to, but none of those that count.
        app.Current = app.Networks[0].Server;
        app.Networks[0].Handle(new MessageEvent { Sender = AppleCat.Irc.Protocol.IrcSource.Parse("ann!u@h"), Conversation = "#cats", Kind = MessageKind.Message, Text = "new", Time = new DateTimeOffset(2026, 12, 27, 12, 0, 0, TimeSpan.Zero) });
        list.UpdateLayout();
        list.ScrollIntoView(cats.Lines[^1]);
        list.UpdateLayout();
        var peer = UIElementAutomationPeer.CreatePeerForElement(list);
        var rows = peer.GetChildren().Where(c => c.GetAutomationControlType() is AutomationControlType.ListItem or AutomationControlType.Separator).TakeLast(4).ToList();
        Is("ListItem Separator Separator ListItem", string.Join(' ', rows.Select(r => r.GetAutomationControlType())), "a day and new messages are separators");
        Is("New messages", rows[2].GetName(), "it says so");
        Is("-1 32", $"{rows[2].GetPositionInSet()} {rows[3].GetPositionInSet()}", "only messages count");
        Is("32", $"{rows[3].GetSizeOfSet()}", "and only they are the number of rows");
        Is("True", $"{rows[2].IsKeyboardFocusable()}", "the arrow keys go there");
        // The buttons to jump are only there when they lead somewhere.
        void Jumps(bool isFar, bool isUnreadAway, string what)
        {
            list.UpdateLayout();
            list.CheckPlace();
            Is((isFar, isUnreadAway), (list.IsFarBack, list.IsUnreadAway), what);
        }

        cats.ForgetFirstUnread();
        for (var i = 31; i < 59; i++)
        {
            cats.Add(Line(i));
        }

        list.ScrollIntoView(cats.Lines[^1]);
        Jumps(false, false, "at the end");
        list.ScrollIntoView(cats.Lines[^8]);
        Jumps(false, false, "a little further up");
        list.GoTo(cats.Lines[1]);
        Jumps(false, false, "with fewer below than is set");
        list.Preferences = new() { JumpsToLatestAfter = 10 };
        Jumps(true, false, "at the top");
        app.IsActive = false;
        list.ScrollIntoView(cats.Lines[^1]);
        cats.CountUnread(cats.Lines[2]);
        Jumps(false, true, "with something unread out of sight");
        list.Preferences = new() { JumpsToLatestAfter = 10, JumpsToUnread = false };
        Jumps(false, false, "when that isn't wanted");
        list.Preferences = new() { JumpsToLatestAfter = 10 };
        Jumps(false, true, "when it is again");
        list.GoTo(cats.FirstUnread!);
        Jumps(true, false, "there");
        list.ScrollIntoView(cats.Lines[^1]);
        Jumps(false, false, "and it was seen");
        cats.ForgetFirstUnread();
        cats.CountUnread(cats.Lines[3]);
        Jumps(false, true, "with something else unread");
        list.Answering();
        list.Answered();
        Jumps(false, false, "after writing");

        // A command that goes to a message leaves the list there.
        list.Answering();
        list.GoTo(cats.Lines[1]);
        list.Answered();
        Is(false, list.IsFollowing, "what a command found stays in view");
        list.Answering();
        list.Answered();
        Is(true, list.IsFollowing, "writing goes to the end");

        // Reading a few lines back doesn't stop new messages from being followed, also after another conversation.
        Is("line 58", list.Step(-1)?.Text, "the newest");
        Is("line 57", list.Step(-1)?.Text, "a line further up");
        Is(true, list.IsFollowing, "the newest is still followed");
        list.Show(dogs);
        list.Show(cats);
        Is("line 57", list.Selected?.Text, "the line is still selected");
        Is(true, list.IsFollowing, "and the newest still followed");
        list.Step(-40);
        Is(false, list.IsFollowing, "far up, nothing moves");
        list.Show(dogs);
        list.Show(cats);
        Is(false, list.IsFollowing, "also after coming back");
        list.GoToEnd();

        return wrong;
    }

    private static AppleCat.Core.Extensions.ExtensionPackage Package()
    {
        var folder = Directory.CreateTempSubdirectory("applecat-test-").FullName;
        try
        {
            var script = Path.Combine(folder, "hello.js");
            File.WriteAllText(script, "// Says hello.\n// @version 1.0.0\n// @author Ann\n// @license MIT\nfetch('https://example.org');");
            return AppleCat.Core.Extensions.ExtensionPackage.OfScript(script);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
