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
using AppleCat.Core;
using AppleCat.Core.Extensions;

namespace AppleCat;

/// <summary>The settings of one conversation.</summary>
internal sealed class ConversationWindow : Dialog
{
    private readonly Conversation _conversation;
    private readonly List<Action> _apply = [];
    private readonly List<(TextBox Text, Action<Levels> Keep)> _levels = [];
    private readonly List<(TextBox Field, Func<string, string?> WhyNot)> _checks = [];
    private readonly Pages _pages;

    public ConversationWindow(Window owner, Conversation conversation)
        : base(owner, $"{conversation.Title} settings", canResize: true)
    {
        Size(760, 520);
        _conversation = conversation;
        _pages = new Pages("Categories");
        _pages.Add("Speech and alerts", Alerts());
        _pages.Add(conversation.Kind == ConversationKind.Channel ? "Channel and messages" : "Messages", Lines());
        if (conversation.Kind == ConversationKind.Channel)
        {
            _pages.Add("Joins, parts and quits", Traffic());
        }

        if (conversation.IsTalk)
        {
            _pages.Add("History", History());
        }

        foreach (var extension in conversation.Network.App.Extensions.Loaded.Where(e => e.SettingsOf(conversation).Count > 0))
        {
            _pages.Add(extension.Title, Added(extension));
        }

        Fill(_pages, MakeButton("OK", Accept, isDefault: true), MakeButton("Cancel", () => { }, isCancel: true));
        Loaded += (_, _) => _pages.FocusName();
    }

    private void Check(Form form, string label, bool value, Action<bool> keep)
    {
        var box = form.AddCheck(label, value);
        _apply.Add(() =>
        {
            // What wasn't touched goes on following the network and the settings.
            if ((box.IsChecked == true) != value)
            {
                keep(!value);
            }
        });
    }

    /// <summary>On or off. One that is off for a while says until when.</summary>
    private void Muted(Form form, string label, DateTimeOffset? until, Action<DateTimeOffset?> keep) => Check(
        form, until is { } time && time != DoNotDisturb.Always ? $"{label} (off until {Wording.Until(time, DateTimeOffset.UtcNow)})" : label,
        until is null, isOn => keep(isOn ? null : DoNotDisturb.Always));

    private Form Alerts()
    {
        var (f, c) = (new Form(), _conversation);
        Check(f, "_Speech", c.Speaks, v => c.Speaks = v);
        Check(f, "Don't speak in the _background", !c.SpeaksInBackground, v => c.SpeaksInBackground = !v);
        Check(f, "Speak while _another conversation is open", c.SpeaksWhenNotOpen, v => c.SpeaksWhenNotOpen = v);
        if (c.IsTalk)
        {
            var typing = f.AddChoice("When someone _types", ["As in Settings", "Nothing", "Sound", "Speech", "Sound and speech"], (int)c.Typing);
            _apply.Add(() => c.Typing = (TypingNews)Math.Max(0, typing.SelectedIndex));
        }

        Muted(f, "S_ounds", c.SoundsMutedUntil, v => c.SoundsMutedUntil = v);
        Muted(f, "_Notifications", c.NotificationsMutedUntil, v => c.NotificationsMutedUntil = v);
        if (c.IsTalk)
        {
            Check(f, "Notifications for _every message", c.NotifiesAll, v => c.NotifiesAll = v);
        }

        Check(f, "_Mute everything, including mentions" + (c.MutedUntil is { } until && until != DoNotDisturb.Always ? $" (until {Wording.Until(until, DateTimeOffset.UtcNow)})" : ""), c.IsMuted, v => c.IsMuted = v);
        if (c.IsTalk)
        {
            var silent = f.AddText("_Don't speak messages containing (one per line, * is a wildcard, mentions are still spoken)",
                string.Join(Environment.NewLine, c.SpeechFilters), hasLines: true);
            _apply.Add(() => c.SpeechFilters = SettingsWindow.Lines(silent.Text));
        }

        if (c.Kind == ConversationKind.Channel)
        {
            var words = f.AddText("Extra _highlight words, one per line (* is a wildcard)",
                string.Join(Environment.NewLine, c.MentionWords), hasLines: true);
            _apply.Add(() => c.MentionWords = SettingsWindow.Lines(words.Text));
        }

        return f;
    }

    /// <summary>The levels that people mean most, as plain check boxes.</summary>
    private Form Traffic()
    {
        var (f, c) = (new Form(), _conversation);
        (string Show, string Speak, string Name, Levels Level)[] all =
        [
            ("Show _joins", "Speak j_oins", "Joins", Levels.Joins), ("Show _parts", "Speak p_arts", "Parts", Levels.Parts),
            ("Show _quits", "Speak q_uits", "Quits", Levels.Quits), ("Show _nick changes", "Speak nick _changes", "Nick changes", Levels.Nicks),
        ];

        // What Settings or the network hide can't be shown from here.
        var elsewhere = c.Network.App.Preferences.HiddenLevels | c.Network.Config.Hidden;
        var hidden = all.Where(t => (elsewhere & t.Level) != Levels.None).ToList();
        foreach (var (show, _, _, level) in all.Except(hidden))
        {
            Check(f, show, (c.Hidden & level) == Levels.None, v => c.Hidden = v ? c.Hidden & ~level : c.Hidden | level);
        }

        foreach (var (_, speak, _, level) in all.Except(hidden))
        {
            Check(f, speak, (c.SpokenLevels & level) != Levels.None, v => c.SpokenLevels = v ? c.SpokenLevels | level : c.SpokenLevels & ~level);
        }

        Check(f, "Hide all of these from _inactive nicks", c.HidesIdleTraffic, v => c.HidesIdleTraffic = v);
        f.AddNote("What isn't shown isn't spoken either." + (hidden.Count == 0 ? ""
            : $" Hidden levels, in Settings or this network's settings, already hide these everywhere: {string.Join(", ", hidden.Select(t => t.Name.ToLowerInvariant()))}."));
        return f;
    }

    private Form Lines()
    {
        var (f, c) = (new Form(), _conversation);
        if (c.Kind == ConversationKind.Channel)
        {
            Check(f, "_Join on connect", c.JoinsOnConnect, v => c.JoinsOnConnect = v);
            Check(f, "_Tell this channel when I go away with /away, and when I'm back", c.TellsAway, v => c.TellsAway = v);
            var texts = f.AddText("Message _filters, one per line (* is a wildcard, mentions still show)",
                string.Join(Environment.NewLine, c.Filters), hasLines: true);
            _apply.Add(() => c.Filters = SettingsWindow.Lines(texts.Text));
        }

        Check(f, "_Pin above other conversations", c.IsPinned, v => c.IsPinned = v);
        var number = f.AddText("N_umber (0 for the next free one)", c.Number.ToString(System.Globalization.CultureInfo.CurrentCulture));
        _checks.Add((number, t => IsNumber(t, out _) ? null : "Type a number from 0 to 999"));
        _apply.Add(() =>
        {
            if (IsNumber(number.Text.Trim(), out var chosen) && chosen != c.Number)
            {
                c.Network.App.SetNumber(c, chosen);
            }
        });
        _levels.Add((LevelsWindow.AddField(this, f, "Hidden _levels", c.Hidden), v => c.Hidden = v));
        var spoken = LevelsWindow.AddField(this, f, "_Spoken levels", c.SpokenLevels);
        var before = spoken.Text;
        _levels.Add((spoken, v =>
        {
            // The check boxes of the other page change some of them too.
            if (spoken.Text != before)
            {
                c.SpokenLevels = v;
            }
        }
        ));
        _levels.Add((LevelsWindow.AddField(this, f, "_Window levels (lines from elsewhere shown here)", c.Levels), v => c.Levels = v));
        return f;
    }

    private static bool IsNumber(string text, out int number) =>
        int.TryParse(text, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.CurrentCulture, out number) && number <= 999;

    private Form History()
    {
        var (f, c) = (new Form(), _conversation);
        Check(f, "_Save message history", c.IsKept, v => c.IsKept = v);
        Check(f, "_Log to a text file", c.IsLogged, v => c.IsLogged = v);
        var logName = f.AddText("Log file _name pattern (blank for the same as others)", c.LogName ?? "");
        _checks.Add((logName, t => t.Length == 0 ? null : LogStyle.WhyNotName(t)));
        _apply.Add(() => c.LogName = logName.Text.Trim() is { Length: > 0 } name ? name : null);
        var (app, id, key) = (c.Network.App, c.Network.Config.Id, c.Network.HistoryKey(c.Name));
        var export = MakeButton("_Export history…", () => _ = SavedHistoryWindow.ExportAsync(this, app, id, key, c.Network.Title, c.Title));
        export.Margin = new Thickness(0);
        f.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Margin = new Thickness(0, 8, 0, 0),
            Children = { export, MakeButton("_Delete history…", () => SavedHistoryWindow.Delete(this, app, id, key, c.Title)) },
        });
        return f;
    }

    /// <summary>What a script or plugin has to set for this conversation.</summary>
    private Form Added(Extension extension)
    {
        var form = new Form();
        HashSet<char> letters = [];
        foreach (var setting in extension.SettingsOf(_conversation))
        {
            SettingsWindow.AddSetting(form, extension.App, setting, letters, extension.Read(setting, _conversation), t => extension.WhyNot(setting, t), v => extension.Change(setting, _conversation, v), _apply, _checks);
        }

        return form;
    }

    private void Accept()
    {
        foreach (var (text, keep) in _levels)
        {
            var levels = Levels.None;
            if (LevelText.Change(text.Text, ref levels) is not null)
            {
                _pages.GoTo(text);
                LevelsWindow.Check(this, text, out _);
                return;
            }

            // First, so that the check boxes for some of them come after.
            _apply.Insert(0, () => keep(levels));
        }

        foreach (var (text, whyNot) in _checks)
        {
            if (whyNot(text.Text.Trim()) is { } problem)
            {
                _pages.GoTo(text);
                MessageBox.Show(this, problem + ".", Title, MessageBoxButton.OK, MessageBoxImage.Warning);
                text.Focus();
                text.SelectAll();
                return;
            }
        }

        _apply.ForEach(a => a());
        _conversation.Network.App.ApplyPreferences();
        DialogResult = true;
    }
}
