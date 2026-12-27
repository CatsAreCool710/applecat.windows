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
using System.Windows.Automation.Peers;
using System.Windows.Interop;
using AppleCat.Core;
using AppleCat.Core.Tests;
using AppleCat.Irc.Session;

namespace AppleCat.Tests;

/// <summary>
/// What the dialogs tell screen readers. They are only made and measured, never shown. With
/// APPLECAT_DUMP set to a file, everything they tell is written there.
/// </summary>
public class DescribedTests
{
    private static readonly nint MessageOnly = -3;

    private sealed record Told(int Depth, AutomationControlType Type, string Name, string Keys, bool TakesFocus);

    [Fact]
    public void Dialogs_name_everything_give_whole_keys_and_have_the_order_on_screen()
    {
        List<string> wrong = [];
        var dump = new StringBuilder();
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                Look(wrong, dump);
            }
#pragma warning disable CA1031 // It is thrown again below, on the test's own thread.
            catch (Exception e)
#pragma warning restore CA1031
            {
                failure = e;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (Environment.GetEnvironmentVariable("APPLECAT_DUMP") is { Length: > 0 } file)
        {
            File.WriteAllText(file, dump.ToString());
        }

        Assert.Null(failure);
        Assert.True(wrong.Count == 0, string.Join("\n", wrong));
    }

    private static void Look(List<string> wrong, StringBuilder dump)
    {
        // The thread of the windows, as in the app.
        SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext());
        wrong.AddRange(LookAtList());
        _ = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        Theme.Use(new Preferences { Theme = ThemeChoice.Light });
        var config = new NetworkConfig { Name = "Net", Host = "irc.test", Nick = "me", Bouncer = BouncerKind.Znc, Login = LoginKind.Certificate, UseProxy = true, AcceptedCertificates = ["x"] };
        var app = new TestApp(config).App;
        var network = app.Networks[0];
        var channel = network.Open("#my_cats", ConversationKind.Channel);
        var actions = new[] { new AppAction("a", "_Do it", "Ctrl+D", () => { }) };
        List<(string Name, Dialog Dialog)> all =
        [
            ("Networks", new NetworksWindow(null!, app)),
            ("Edit network", new NetworkEditor(null!, app, config, isNew: false)),
            ("Edit network with NickServ", new NetworkEditor(null!, app, new NetworkConfig { Login = LoginKind.NickServ }, isNew: true)),
            ("Edit network with a certificate", new NetworkEditor(null!, app, new NetworkConfig { Login = LoginKind.Certificate }, isNew: true)),
            ("Edit network with soju", new NetworkEditor(null!, app, new NetworkConfig { Bouncer = BouncerKind.Soju }, isNew: true)),
            ("Settings", new SettingsWindow(null!, app.Preferences, actions, (_, _, _) => { })),
            ("Speech formats", new FormatsWindow(null, app.Preferences.SpeechFormats, null)),
            ("Speech formats of a network", new FormatsWindow(null, new(), app.Preferences.SpeechFormats)),
            ("Remove network", new RemoveWindow(null!, "Libera")),
            ("Conversation", new ConversationWindow(null!, channel)),
            ("Encryption", new EncryptionWindow(null!, network.OpenChat("ann"))),
            ("Files", new FilesWindow(null!, app)),
            ("Scripts", new ScriptsWindow(null!, app)),
            ("Levels", new LevelsWindow(null!, "Levels", Levels.All, asksName: true)),
            ("Go to", new GoToWindow(null!, app)),
            ("Search", new SearchWindow(null!, app, channel, "")),
            ("Channel list", new ChannelListWindow(null!, app, network)),
            ("Ask", new AskWindow(null!, "Ask", "_First", "", "_Second")),
        ];
        foreach (var (name, dialog) in all)
        {
            // WPF tells nothing about what has no window, so it gets one that can't be shown.
            var content = (FrameworkElement)dialog.Content;
            dialog.Content = null;
            using var source = new HwndSource(new HwndSourceParameters(name, 1000, 4000) { ParentWindow = MessageOnly, WindowStyle = 0 }) { RootVisual = content };
            var pages = Under(content).OfType<Pages>().FirstOrDefault();
            for (var page = 0; page < (pages?.Count ?? 1); page++)
            {
                pages?.Select(page);
                content.Measure(new Size(1000, 4000));
                content.Arrange(new Rect(content.DesiredSize));
                content.UpdateLayout();
                var where = pages is null ? name : $"{name}, page {page + 1}";
                var told = Read(new FrameworkElementAutomationPeer(content), 0).ToList();
                dump.AppendLine(where);
                told.ForEach(t => dump.AppendLine(CultureInfo.InvariantCulture, $"{new string(' ', (t.Depth * 2) + 2)}{t.Type}: {t.Name}{(t.Keys.Length > 0 ? ", " + t.Keys : "")}"));
                wrong.AddRange(Wrong(told).Select(w => $"{where}: {w}"));
            }

            dialog.Close();
        }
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

            if (t.Keys.Length > 0 && !(t.Keys.Length == 5 && t.Keys.StartsWith("Alt+", StringComparison.Ordinal)))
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
        else if (told[^1] is not { Type: AutomationControlType.Button, Name: "OK" or "Cancel" or "Close" })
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

    private static IEnumerable<DependencyObject> Under(DependencyObject parent) =>
        LogicalTreeHelper.GetChildren(parent).OfType<DependencyObject>().SelectMany(c => Under(c).Prepend(c));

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

        var app = new TestApp(new NetworkConfig { Name = "Net", Host = "irc.test", Nick = "me", Channels = [new() { Name = "#cats" }, new() { Name = "#dogs" }] }).App;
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
        return wrong;
    }
}
