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
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AppleCat.Core;
using AppleCat.Core.Tests;

namespace AppleCat.Tests;

/// <summary>The title bar, the font of the window, the buttons on messages, the picture behind them, and pictures that move.</summary>
public partial class DescribedTests
{
    /// <summary>What Windows holds about a window that has a handle, but was never shown.</summary>
    private static IEnumerable<string> LookAtDialogFrames()
    {
        foreach (var kind in typeof(Dialog).Assembly.GetTypes().Where(t => t.IsSubclassOf(typeof(Window)) && t != typeof(ChatWindow) && t != typeof(Dialog) && !t.IsSubclassOf(typeof(Dialog))))
        {
            yield return $"{kind.Name} is no dialog, so its title bar doesn't follow the theme";
        }
    }

    private static IEnumerable<string> LookAtFrames()
    {
        static int Percent(nint handle) => WindowFrame.Native.GetLayeredWindowAttributes(handle, out _, out var alpha, out var how) && how == WindowFrame.Native.ByAlpha ? (int)Math.Round(alpha / 2.55) : 100;
        static bool IsLayered(nint handle) => (WindowFrame.Native.GetWindowLong(handle, WindowFrame.Native.ExtendedStyle) & WindowFrame.Native.Layered) != 0;
        var light = new Preferences { Theme = ThemeChoice.Light };
        Theme.Use(light);
        Assert.SkipWhen(Theme.IsContrast, Contrast);

        var window = new Window();
        WindowFrame.Follow(window, mayShowThrough: true);
        var handle = new WindowInteropHelper(window).EnsureHandle();
        if (IsLayered(handle))
        {
            yield return "A window is see-through without having been asked to be";
        }

        Theme.Use(new Preferences { Theme = ThemeChoice.Dark, WindowOpacity = 60 });
        if (!IsLayered(handle) || Percent(handle) != 60)
        {
            yield return $"A window at 60% opacity has {Percent(handle)}%";
        }

        // WPF sets the styles anew for this, and takes that one away.
        window.ResizeMode = ResizeMode.NoResize;
        window.ShowInTaskbar = false;
        if (!IsLayered(handle) || Percent(handle) != 60)
        {
            yield return "A window is solid again after something else about it changed";
        }

        if (window.AllowsTransparency)
        {
            yield return "The window is drawn without the graphics card";
        }

        Theme.Use(light);
        if (IsLayered(handle))
        {
            yield return "A window at 100% is still see-through";
        }

        if (Environment.OSVersion.Version.Build >= 22000)
        {
            foreach (var attribute in new[] { WindowFrame.Native.DarkMode, WindowFrame.Native.CaptionColor, WindowFrame.Native.TextColor, WindowFrame.Native.BorderColor })
            {
                if (WindowFrame.Native.DwmSetWindowAttribute(handle, attribute, 0, sizeof(uint)) is not 0 and var problem)
                {
                    yield return $"Windows doesn't take attribute {attribute} for the title bar: {problem:X}";
                }
            }
        }

        window.Close();
        Theme.Use(light);

        // Dialogs stay solid.
        var dialog = new FieldsWindow(null!, "Fields", null, new Field("_Name"));
        var its = new WindowInteropHelper(dialog).EnsureHandle();
        Theme.Use(new Preferences { WindowOpacity = 60 });
        if (IsLayered(its))
        {
            yield return "A dialog is see-through";
        }

        dialog.Close();
        Theme.Use(light);
    }

    /// <summary>How wide some words are in a page such as the help.</summary>
    private static int WidthInPage()
    {
        var window = new HelpWindow(null, "Help", "<p><span id=\"words\">The quick brown fox jumps over the lazy dog</span></p>", _ => { });
        var page = LogicalTree(window).OfType<WebBrowser>().Single();
        var content = (FrameworkElement)window.Content;
        window.Content = null;
        var isRead = false;
        page.LoadCompleted += (_, _) => isRead = true;
        using var source = Unseen(content, 900, 600);
        PassUntil(() => isRead);
        return PageView.Ask(PageView.Ask(page.Document, "getElementById", "words"), "offsetWidth") as int? ?? 0;
    }

    /// <summary>The font reaches everything but the messages, and cuts off nothing that the usual one doesn't.</summary>
    private static IEnumerable<string> LookAtWindowFont()
    {
        var app = WindowThread.Make().App;
        var channel = app.Networks[0].Open("#cats", ConversationKind.Channel);
        HashSet<string>? usual = null;
        foreach (var (own, weight, style) in OwnFonts.All.SelectMany(own => new[] { (own, FontWeights.Normal, FontStyles.Normal), (own, FontWeights.Bold, FontStyles.Normal), (own, FontWeights.Normal, FontStyles.Italic), (own, FontWeights.Bold, FontStyles.Italic) }))
        {
            // It is AppleCat's own file, and has these letters without any that are drawn bold or slanted from others.
            if (!new Typeface(Theme.Family(own.ToUpperInvariant()), style, weight, FontStretches.Normal).TryGetGlyphTypeface(out var drawn)
                || !drawn.FontUri.ToString().Contains("/fonts/", StringComparison.OrdinalIgnoreCase) || drawn.StyleSimulations != StyleSimulations.None)
            {
                yield return $"The font {own} isn't there in {weight} and {style}";
            }
        }

        // Pages are drawn by another part of Windows, which has to find the font too.
        Theme.Use(new Preferences { Theme = ThemeChoice.Light });
        var usualWidth = WidthInPage();
        Theme.Use(new Preferences { Theme = ThemeChoice.Light, WindowFont = OwnFonts.Dyslexia });
        if (usualWidth == 0 || WidthInPage() < usualWidth * 1.15)
        {
            yield return $"Pages don't have the font {OwnFonts.Dyslexia}: {usualWidth} and {WidthInPage()}";
        }

        foreach (var font in new[] { "", OwnFonts.LowVision, OwnFonts.Dyslexia, "Verdana" })
        {
            var preferences = new Preferences { Theme = ThemeChoice.Light, WindowFont = font };
            Theme.Use(preferences);
            var name = font.Length == 0 ? "" : Theme.Family(font).Source;
            HashSet<string> cut = [];
            foreach (var dialog in new Dialog[]
            {
                new SettingsWindow(null!, app.Preferences, [], (_, _, _) => { }, app: app), new ConversationWindow(null!, channel), new NetworksWindow(null!, app), new TimersWindow(null, app, channel),
                new ChannelWindow(null!, channel), new LevelsWindow(null!, "Levels", Levels.All), new FormatsWindow(null, SpeechFormats.Speech, new(), null),
            })
            {
                var content = (FrameworkElement)dialog.Content!;
                var width = double.IsNaN(dialog.Width) ? 760 : dialog.Width;
                dialog.Content = null;
                using (Unseen(content, width, 900))
                {
                    var pages = Shown<Pages>(content).FirstOrDefault();
                    for (var page = 0; page < (pages?.Count ?? 1); page++)
                    {
                        var where = $"{dialog.Title}, {pages?.Select(page)}";
                        content.Measure(new Size(width, 900));
                        content.Arrange(new Rect(0, 0, width, 900));
                        content.UpdateLayout();
                        foreach (var text in Shown<TextBlock>(content).Where(t => t.IsVisible && t.Text.Length > 0 && !IsIn<MessageList>(t)))
                        {
                            if (name.Length > 0 && text.FontFamily.Source != name && !text.FontFamily.Source.Contains("Icons", StringComparison.Ordinal) && !text.FontFamily.Source.Contains("Emoji", StringComparison.Ordinal))
                            {
                                yield return $"{where}: \"{text.Text}\" has the font {text.FontFamily.Source}, and not {font}";
                            }

                            if (LayoutInformation.GetLayoutClip(text) is not null)
                            {
                                cut.Add($"{where}: {text.Text}");
                            }
                        }

                        foreach (var button in Shown<ButtonBase>(content).Where(b => b.IsVisible && LayoutInformation.GetLayoutClip(b) is not null))
                        {
                            cut.Add($"{where}: the button {button.Content}");
                        }
                    }
                }

                dialog.Close();
            }

            usual ??= cut;
            foreach (var text in cut.Except(usual))
            {
                yield return $"With the font {font} this is cut off: {text}";
            }

            using (Unseen(new Border(), 100, 100))
            {
                // It doesn't have the font of what it is on.
                var tip = new ToolTip { Content = "Tip" };
                tip.ApplyTemplate();
                if (name.Length > 0 && tip.FontFamily.Source != name)
                {
                    yield return $"A tooltip has the font {tip.FontFamily.Source}, and not {font}";
                }
            }

            app.Preferences.WindowFont = font;
            var chat = (FrameworkElement)ChatWindow.Unseen(app).Content;
            Theme.Size(chat);
            foreach (var part in LogicalTree(chat).OfType<FrameworkElement>().Where(p => p is StatusBar or StatusBarItem or MenuItem or ConversationTree or WriteBox or TextBlock).DistinctBy(p => p.GetType()))
            {
                if (name.Length > 0 && TextElement.GetFontFamily(part).Source != name)
                {
                    yield return $"{part.GetType().Name} in the main window has the font {TextElement.GetFontFamily(part).Source}, and not {font}";
                }
            }

            var menu = new ContextMenu { Items = { new MenuItem { Header = "Copy" } } };
            Theme.Size(menu);
            if (name.Length > 0 && ((MenuItem)menu.Items[0]!).FontFamily.Source != name)
            {
                yield return $"A menu has the font {((MenuItem)menu.Items[0]!).FontFamily.Source}, and not {font}";
            }

            // The font of the messages is another setting.
            var list = new MessageList();
            var around = new Border { Child = list };
            Theme.Size(around);
            if (list.FontFamily.Source != SystemFonts.MessageFontFamily.Source && font.Length == 0)
            {
                yield return "Messages don't have the usual font";
            }

            if (name.Length > 0 && list.FontFamily.Source == name)
            {
                yield return "Messages have the font of the window";
            }
        }

        Theme.Use(new Preferences { Theme = ThemeChoice.Light });
    }

    private static bool IsIn<T>(DependencyObject? part) => part is not null && (part is T || IsIn<T>(VisualTreeHelper.GetParent(part)));

    /// <summary>Where the buttons go beside words.</summary>
    private static IEnumerable<string> LookAtRoom()
    {
        var row = new Rect(0, 100, 400, 60);
        var size = new Size(100, 20);
        foreach (var (what, taken, wanted) in new (string, Rect[], Point?)[]
        {
            ("a short line", [new(10, 103, 200, 18)], new(294, 100)), ("a long line and a short one", [new(10, 100, 380, 20), new(10, 120, 100, 20)], new(294, 120)),
            ("words everywhere", [new(10, 100, 380, 20), new(10, 120, 380, 20), new(10, 140, 380, 20)], null), ("words up to the buttons", [new(10, 100, 283, 60)], null), ("nothing", [], new(294, 100)),
        })
        {
            if (MessageButtonBar.Room(row, size, taken) != wanted)
            {
                yield return $"Buttons beside {what} go to {MessageButtonBar.Room(row, size, taken)}, and not to {wanted}";
            }
        }

        if (MessageButtonBar.Room(new Rect(0, 0, 400, 15), size, []) is not null)
        {
            yield return "Buttons go into a row that is too low for them";
        }
    }

    /// <summary>The buttons are where no words are, move nothing, and aren't there for screen readers.</summary>
    private static IEnumerable<string> LookAtMessageButtons()
    {
        var app = WindowThread.Make().App;
        app.Preferences.Theme = ThemeChoice.Light;
        Theme.Use(app.Preferences);
        var channel = app.Networks[0].Open("#cats", ConversationKind.Channel);
        foreach (var words in new[] { 2, 60, 61, 62, 63, 64, 65, 66, 67, 68, 300 })
        {
            channel.Add(new ChatLine(app.Wording) { Kind = LineKind.Message, Sender = "ann", Text = string.Join(' ', Enumerable.Repeat("purr", words)), Time = DateTimeOffset.UtcNow });
        }

        var list = new MessageList { Preferences = app.Preferences };
        var around = new Grid { Children = { list } };
        var bar = new MessageButtonBar(list);
        bar.Follow(around, line => MessageButtons.For(channel, line));
        List<MessageButton> pressed = [];
        bar.Pressed += (button, _) => pressed.Add(button);
        using (Unseen(around, 500, 3000))
        {
            list.Show(channel);
            PassUntil(() => Shown<MessageRow>(list).Count(r => r.Item is ChatLine { IsChat: true }) == 11);
            var before = Told(around);
            var rows = Shown<MessageRow>(list).Where(r => r.Item is ChatLine { IsChat: true }).ToList();
            var shown = 0;
            foreach (var row in rows)
            {
                var height = row.ActualHeight;
                bar.Point(row);
                around.UpdateLayout();
                if (bar.Line is null)
                {
                    continue;
                }

                shown++;
                var its = bar.TransformToAncestor(around).TransformBounds(new Rect(bar.RenderSize));
                foreach (var text in Shown<TextBlock>(row))
                {
                    for (var at = text.ContentStart; at is not null; at = at.GetNextInsertionPosition(LogicalDirection.Forward))
                    {
                        var letter = at.GetCharacterRect(LogicalDirection.Forward);
                        letter.Inflate(0, -1);
                        if (!letter.IsEmpty && its.IntersectsWith(text.TransformToAncestor(around).TransformBounds(letter)))
                        {
                            yield return $"The buttons cover words of a message with {((ChatLine)row.Item!).Text.Length} letters";
                            break;
                        }
                    }
                }

                if (row.ActualHeight != height || its.Width < its.Height || Told(around) != before)
                {
                    yield return $"The buttons move a message, have no width, or are there for screen readers: {its}";
                }

                if (Shown<UIElement>(bar).Any(p => p.Focusable))
                {
                    yield return "A button on a message takes focus";
                }
            }

            if (shown < 6)
            {
                yield return $"Only {shown} of {rows.Count} messages have buttons";
            }

            bar.Point(rows[0]);
            bar.Press(MessageButton.Copy);
            bar.Press(MessageButton.Copy);
            if (!pressed.SequenceEqual([MessageButton.Copy]) || bar.Line is not null)
            {
                yield return "A button does something twice, or stays after it was used";
            }

            // What is under them can change.
            bar.Point(rows[0]);
            list.Redraw();
            around.UpdateLayout();
            Pass();
            if (bar.Line is not null)
            {
                yield return "The buttons stay when the message is drawn again";
            }

            app.Preferences.HasMessageButtons = false;
            bar.Point(null);
            bar.Point(Shown<MessageRow>(list).First(r => r.Item is ChatLine { IsChat: true }));
            if (bar.Line is not null)
            {
                yield return "The buttons are there though they are off";
            }
        }

        static string Told(FrameworkElement of) => string.Join('\n', Read(new FrameworkElementAutomationPeer(of), 0).Select(t => $"{t.Depth} {t.Type} {t.Name}"));
        static void Pass() => System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
    }

    /// <summary>The picture is behind the messages, and no spot of it is too harsh for text.</summary>
    private static IEnumerable<string> LookAtBackdrop()
    {
        Assert.SkipWhen(Theme.IsContrast, Contrast);
        var app = WindowThread.Make().App;
        var channel = app.Networks[0].Open("#cats", ConversationKind.Channel);
        var folder = Directory.CreateDirectory(app.DataFolder).FullName;
        var file = Path.Combine(folder, "harsh.png");
        MakePicture(file);

        foreach (var preferences in new Preferences[]
        {
            new() { Theme = ThemeChoice.Light, BackgroundPicture = file, BackgroundStrength = 100 }, new() { Theme = ThemeChoice.Dark, BackgroundPicture = file },
            new() { Theme = ThemeChoice.Dark, BackgroundPicture = file, BackgroundStrength = 100, HasHighContrast = true },
        })
        {
            Theme.Use(preferences);
            var list = new MessageList { Preferences = preferences };
            using (Unseen(list, 400, 400))
            {
                Backdrops.Show(list);
                PassUntil(() => list.Background is ImageBrush);
                if (list.Background is not ImageBrush { ImageSource: BitmapSource shown })
                {
                    yield return "There is no picture behind the messages";
                    continue;
                }

                var enough = Theme.FitOf(preferences).Contrast;
                var pixels = new byte[shown.PixelWidth * shown.PixelHeight * 4];
                shown.CopyPixels(pixels, shown.PixelWidth * 4, 0);
                var colors = pixels.Chunk(4).Select(p => new Rgb(p[2], p[1], p[0])).Distinct().ToList();
                foreach (var text in ((Rgb[])[Theme.Colors.Text, Theme.Colors.Dim, .. ChatColors.All.Select(c => ChatColors.Of(preferences, c, Theme.Colors.IsDark, Theme.Colors.Selected))]).Distinct())
                {
                    if (ReadableColors.Contrast(text, Theme.Colors.Back) >= enough && colors.Min(c => ReadableColors.Contrast(text, c)) is var least && least < enough - 0.01)
                    {
                        yield return $"Text in {text} has only a contrast of {least:0.00} on the picture, and needs {enough}";
                    }
                }

                // It is seen, and not only set.
                list.UpdateLayout();
                var screen = new RenderTargetBitmap(400, 400, 96, 96, PixelFormats.Pbgra32);
                screen.Render(list);
                var seen = new byte[400 * 400 * 4];
                screen.CopyPixels(seen, 400 * 4, 0);
                var spotsSeen = seen.Chunk(4).Skip(300 * 400).Select(p => new Rgb(p[2], p[1], p[0])).Distinct().ToList();
                if (colors.Count < 2 || spotsSeen.Count < 2)
                {
                    yield return $"The picture behind the messages isn't seen: {string.Join(" ", colors)} is drawn as {string.Join(" ", spotsSeen)}";
                }

                // A conversation can have none, and gets it at once.
                list.Show(channel);
                channel.BackgroundPicture = "";
                if (list.Background is ImageBrush)
                {
                    yield return "A buffer without a picture has one";
                }

                channel.BackgroundPicture = file;
                PassUntil(() => list.Background is ImageBrush);
                if (list.Background is not ImageBrush)
                {
                    yield return "A buffer with a picture of its own has none";
                }

                channel.BackgroundPicture = null;
            }
        }

        Theme.Use(new Preferences { Theme = ThemeChoice.Light });
    }

    private static void MakePicture(string file)
    {
        const int Wide = 400;
        var spots = new byte[Wide * Wide * 4];
        for (var i = 0; i < spots.Length; i += 4)
        {
            // Black and white in stripes, and a corner that is clear.
            var isLight = i / 4 % 40 < 20;
            (spots[i], spots[i + 1], spots[i + 2], spots[i + 3]) = isLight ? ((byte)255, (byte)255, (byte)255, (byte)255) : ((byte)0, (byte)0, (byte)0, i < 4000 ? (byte)0 : (byte)255);
        }

        using (var stream = File.Create(file))
        {
            new PngBitmapEncoder { Frames = { BitmapFrame.Create(BitmapSource.Create(Wide, Wide, 96, 96, PixelFormats.Bgra32, null, spots, Wide * 4)) } }.Save(stream);
        }
    }

    private static IEnumerable<string> LookAtPictureFiles()
    {
        var app = WindowThread.Make().App;
        var channel = app.Networks[0].Open("#cats", ConversationKind.Channel);
        var folder = Directory.CreateDirectory(app.DataFolder).FullName;
        var file = Path.Combine(folder, "harsh.png");
        MakePicture(file);
        // What isn't a picture is said, and leaves the usual background.
        var other = Path.Combine(folder, "other.png");
        File.WriteAllText(other, "meow");
        static string? CheckFile(string path)
        {
            var answer = Backdrops.WhyNotAsync(path);
            PassUntil(() => answer.IsCompleted);
            Assert.True(answer.IsCompletedSuccessfully);
            return answer.GetAwaiter().GetResult();
        }

        if (CheckFile(file) is { } problem)
        {
            yield return "A good picture is refused: " + problem;
        }

        if (CheckFile(other) is null || CheckFile(Path.Combine(folder, "none.png")) is null)
        {
            yield return "A file that is no picture is taken for one";
        }

        List<string> said = [];
        app.Announcer.Answered += said.Add;
        app.Preferences.BackgroundPicture = other;
        Theme.Use(app.Preferences);
        var last = new MessageList { Preferences = app.Preferences };
        using (Unseen(last, 400, 400))
        {
            last.Show(channel);
            PassUntil(() => said.Count > 0);
            if (said is not ["The background picture can't be shown: other.png"] || last.Background is ImageBrush)
            {
                yield return $"A file that is no picture: {string.Join(" | ", said)}";
            }
        }

        Theme.Use(new Preferences { Theme = ThemeChoice.Light });
    }

    /// <summary>Pictures move when they are to, and stop by themselves.</summary>
    private static IEnumerable<string> LookAtMotion()
    {
        static BitmapFrame Frame(Color color) =>
            BitmapFrame.Create(BitmapSource.Create(20, 10, 96, 96, PixelFormats.Bgr32, null, Enumerable.Repeat(new byte[] { color.B, color.G, color.R, 0 }, 200).SelectMany(c => c).ToArray(), 80));
        static byte[] Moving()
        {
            using var stream = new MemoryStream();
            new GifBitmapEncoder { Frames = { Frame(Colors.Maroon), Frame(Colors.Navy) } }.Save(stream);
            return stream.ToArray();
        }

        static (byte Red, byte Blue) ColorOf(ImageSource picture)
        {
            var pixel = new byte[4];
            new FormatConvertedBitmap((BitmapSource)picture, PixelFormats.Bgra32, null, 0).CopyPixels(new Int32Rect(3, 3, 1, 1), pixel, 4, 0);
            return (pixel[2], pixel[0]);
        }

        var isStill = MovingPictures.IsStill;
        try
        {
            foreach (var (choice, still, isPointedAt, isWanted) in new[]
            {
                (Motion.Never, false, true, false), (Motion.Hover, false, false, false), (Motion.Hover, false, true, true), (Motion.Always, false, false, true), (Motion.Always, true, true, false),
            })
            {
                MovingPictures.IsStill = () => still;
                Theme.Use(new Preferences { Theme = ThemeChoice.Light, Animations = choice });
                var file = Moving();
                var first = Pictures.Decode(file, 100)!;
                var image = new Image { Source = first };
                using var source = Unseen(image, 100, 100);
                var viewer = MovingPictures.Let(image, file, first, s => image.Source = s);
                viewer?.PointAt(isPointedAt);
                PassUntil(() => viewer is null || viewer.IsMoving == isWanted);
                if ((viewer?.IsMoving == true) != isWanted)
                {
                    yield return $"{choice}, Windows without animations {still}, mouse there {isPointedAt}: moving is {viewer?.IsMoving}";
                }

                if (!isWanted)
                {
                    continue;
                }

                var isSecond = false;
                PassUntil(() => isSecond |= ColorOf(image.Source) is { Blue: > 90, Red: < 40 });
                if (!isSecond)
                {
                    yield return $"The second frame of a moving picture was never shown: {ColorOf(image.Source)}";
                }

                viewer!.PointAt(false);
                for (var time = TimeSpan.Zero; time < MovingPicture.Longest; time += TimeSpan.FromMilliseconds(100))
                {
                    MovingPictures.PlayerOf(file)!.Tick();
                }

                if (viewer.IsMoving || image.Source != first || MovingPictures.PlayerOf(file)!.Picture is not null)
                {
                    yield return $"{choice}: a picture doesn't stop, or keeps its frames";
                }
            }

            // Its window has something to stop it with.
            var app = WindowThread.Make().App;
            Theme.Use(new Preferences { Theme = ThemeChoice.Light, Animations = Motion.Always });
            MovingPictures.IsStill = () => false;
            var window = PictureWindow.For(null, app, new("Cats", "Two cats", Moving(), null))!;
            if (LogicalTree(window).OfType<CheckBox>().SingleOrDefault(c => (string)c.Content == "_Play") is not { IsChecked: true })
            {
                yield return "The picture window can't stop a moving picture";
            }

            window.Close();
        }
        finally
        {
            MovingPictures.IsStill = isStill;
            Theme.Use(new Preferences { Theme = ThemeChoice.Light });
        }

        // A small file with very many frames doesn't hold up the window.
        byte[] one = [0x21, 0xF9, 4, 4, 5, 0, 0, 0, 0x2C, 0, 0, 0, 0, 1, 0, 1, 0, 0, 2, 2, 0x4C, 1, 0];
        byte[] many = [.. "GIF89a"u8, 1, 0, 1, 0, 0x80, 0, 0, 0, 0, 0, 255, 255, 255, .. Enumerable.Repeat(one, 100_000).SelectMany(o => o), 0x3B];
        var watch = System.Diagnostics.Stopwatch.StartNew();
        if (Pictures.Decode(many, 320) is null || watch.Elapsed > TimeSpan.FromSeconds(10))
        {
            yield return $"A picture with 100000 frames takes {watch.ElapsedMilliseconds} ms, or isn't read";
        }
    }
}
