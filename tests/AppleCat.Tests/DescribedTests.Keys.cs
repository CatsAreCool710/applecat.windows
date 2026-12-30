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

using System.Windows.Controls;
using System.Windows.Input;
using AppleCat.Core;

namespace AppleCat.Tests;

public partial class DescribedTests
{
    [Fact]
    public Task The_menu_keeps_its_letters_with_thirty_buffers() => windows.Run(() =>
    {
        var app = WindowThread.Make().App;
        var network = app.Networks[0];
        for (var i = 1; i <= 30; i++)
        {
            network.Open("#room" + i, ConversationKind.Channel);
        }

        app.Current = network.Server;
        var window = WindowOf(app);
        using var source = Unseen(new Border(), 50, 50);
        foreach (var letter in new[] { Key.S, Key.D, Key.G, Key.H, Key.L })
        {
            var key = new KeyEventArgs(new Held(Key.LeftAlt), source, 0, letter) { RoutedEvent = Keyboard.KeyDownEvent };
            window.OnKeys(key, hasAlt: true);
            Assert.False(key.Handled);
            Assert.Same(network.Server, app.Current);
        }

        for (var i = 1; i <= 10; i++)
        {
            // The top row produces symbols on a German keyboard and digits with Shift on a French one.
            // Both report the same virtual keys to WPF.
            var place = KeyInterop.KeyFromVirtualKey(0x30 + (i % 10));
            var key = new KeyEventArgs(new Held(Key.LeftAlt, Key.LeftShift), source, 0, place) { RoutedEvent = Keyboard.KeyDownEvent };
            window.OnKeys(key, hasAlt: true);
            Assert.True(key.Handled);
            Assert.Same(app.Numbered.ElementAt(i + 9), app.Current);
        }
    });

    [Fact]
    public Task The_next_ten_buffers_have_a_choice_of_their_own() => windows.Run(async () =>
    {
        var app = WindowThread.Make().App;
        var window = SettingsFor(app);
        try
        {
            var next = Setting<ComboBox>(window, "Go to buffers 11 to 20");
            Assert.Equal((int)NumberKeys.AltShift, next.SelectedIndex);
            next.SelectedIndex = (int)NumberKeys.Ctrl;
            Assert.Equal((int)NumberKeys.AltShift, Setting<ComboBox>(window, "The newest messages").SelectedIndex);
            Assert.True(await window.AcceptAsync(null, _ => false, problem => Assert.Fail(problem)));
            Assert.Equal(NumberKeys.Ctrl, app.Preferences.MoreConversationKeys);
            Assert.Equal(NumberKeys.AltShift, app.Preferences.MessageKeys);
        }
        finally
        {
            window.Close();
        }
    });

    [Fact]
    public Task Terminal_keys_stay_out_of_the_window_and_keep_their_commands() => windows.Run(async () =>
    {
        var app = WindowThread.Make().App;
        var p = app.Preferences;
        p.CommandKeys["F9"] = "/say window";
        Shortcuts.SetCommands(p, ClientKind.Cli, new Dictionary<string, string> { ["F9"] = "/say terminal" });
        var window = SettingsFor(app);
        try
        {
            var list = Setting<RowList>(window, "Keyboard shortcuts");
            Assert.Equal("F9", Assert.Single(list.Rows<Shortcut>()).Keys);
            Assert.DoesNotContain(WindowOf(app).KeysByMenu().SelectMany(g => g.Entries), entry => entry.Name.StartsWith("terminal/", StringComparison.Ordinal));
            using var source = Unseen(new Border(), 50, 50);
            WaitForKeys();
            list.RaiseEvent(new KeyEventArgs(new Held(), source, 0, Key.Delete) { RoutedEvent = Keyboard.KeyDownEvent });
            Assert.Empty(list.Rows<Shortcut>());
            Assert.True(await window.AcceptAsync(null, _ => false, problem => Assert.Fail(problem)));
            Assert.Empty(Shortcuts.CommandsFor(p, ClientKind.Gui));
            Assert.Equal("/say terminal", Shortcuts.CommandsFor(p, ClientKind.Cli)["F9"]);
        }
        finally
        {
            window.Close();
        }
    });

    [Fact]
    public Task Editing_keys_are_explained_when_bound_to_commands() => windows.Run(async () =>
    {
        var t = WindowThread.Make();
        t.App.Client = WindowOf(t.App);
        Assert.True(await Commands.TypedAsync(t.App, t.Network.Server, "/bind Ctrl+Left /status"));
        Assert.Contains("word", t.App.Announcer.Last, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("/status", t.App.Preferences.CommandKeys["Ctrl+Left"]);
    });

    [Fact]
    public Task Zoom_works_on_the_number_pad() => windows.Run(() =>
    {
        var app = WindowThread.Make().App;
        var window = WindowOf(app);
        using var source = Unseen(new Border(), 50, 50);
        var before = Theme.Preferences;
        try
        {
            foreach (var (press, size) in new[] { (Key.Add, 1.1), (Key.Subtract, 1.0), (Key.OemMinus, 0.9), (Key.NumPad0, 1.0), (Key.OemPlus, 1.1) })
            {
                var key = new KeyEventArgs(new Held(Key.LeftCtrl), source, 0, press) { RoutedEvent = Keyboard.KeyDownEvent };
                window.OnKeys(key, hasAlt: false);
                Assert.True(key.Handled);
                Assert.Equal(size, app.Preferences.TextScale);
            }
        }
        finally
        {
            Theme.Use(before);
        }
    });

    [Fact]
    public Task A_longer_shortcut_can_start_with_the_number_pad() => windows.Run(() =>
    {
        var app = WindowThread.Make().App;
        app.Preferences.Keys["bold"] = "Ctrl+Numpad plus, C";
        var window = WindowOf(app);
        Assert.Null(((IClientActions)window).ActionWith("Ctrl+Numpad plus"));
        Assert.DoesNotContain(window.KeysByMenu().SelectMany(g => g.Entries), e => e.Name == "Ctrl+Numpad plus");
        Assert.Equal("bold", ((IClientActions)window).ActionWith("Ctrl+Numpad plus, C")?.Name);
    });

    [Fact]
    public Task A_command_can_keep_the_plus_on_the_number_pad() => windows.Run(() =>
    {
        var app = WindowThread.Make().App;
        app.Current = app.Networks[0].Server;
        app.Preferences.CommandKeys["Ctrl+Numpad plus"] = "/status";
        var window = WindowOf(app);
        using var source = Unseen(new Border(), 50, 50);
        var key = new KeyEventArgs(new Held(Key.LeftCtrl), source, 0, Key.Add) { RoutedEvent = Keyboard.KeyDownEvent };
        window.OnKeys(key, hasAlt: false);
        Assert.True(key.Handled);
        Assert.Equal(1, app.Preferences.TextScale);
        Assert.Equal("zoom_in", ((IClientActions)window).ActionWith("Ctrl+Plus")?.Name);
    });
}
