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
    private readonly Button _ok;
    private bool _closed;
    private TextBox? _picture;
    private Func<string?>? _changedPicture;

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
            _pages.Add("Joins, quits and away", Traffic());
        }

        if (conversation.IsTalk)
        {
            _pages.Add("History", History());
        }

        foreach (var extension in conversation.Network.App.Extensions.Loaded.Where(e => e.SettingsOf(conversation).Count > 0))
        {
            _pages.Add(extension.Title, Added(extension));
        }

        _ok = MakeButton("OK", Accept, isDefault: true);
        Fill(_pages, _ok, MakeButton("Cancel", () => { }, isCancel: true));
        Closed += (_, _) => _closed = true;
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
        var speech = f.AddChoice("_Speech", ["As in Settings and for its network", "All messages", "Only mentions", "Nothing"], (int)c.Speech);
        var speechBefore = speech.SelectedIndex;
        _apply.Add(() =>
        {
            if (speech.SelectedIndex != speechBefore)
            {
                c.Speech = (SpokenHere)Math.Max(0, speech.SelectedIndex);
            }
        });
        var formatting = f.AddChoice("Say _formatting", SettingsWindow.FormattingChoices, (int)c.SpokenFormatting);
        var before = formatting.SelectedIndex;
        _apply.Add(() =>
        {
            if (formatting.SelectedIndex >= 0 && formatting.SelectedIndex != before)
            {
                c.SpokenFormatting = (SpeechFormatting)formatting.SelectedIndex;
            }
        });
        Check(f, "Speak my o_wn messages", c.SpeaksOwn, v => c.SpeaksOwn = v);
        Check(f, "S_ummarize when many messages come at once", c.SumsUp, v => c.SumsUp = v);
        Check(f, "Don't speak in the _background", !c.SpeaksInBackground, v => c.SpeaksInBackground = !v);
        Check(f, "Speak while _another buffer is open", c.SpeaksWhenNotOpen, v => c.SpeaksWhenNotOpen = v);
        if (c.IsTalk)
        {
            var sound = f.AddChoice("_Typing sound", ["As in Settings", "Off", "Only while this buffer is open", "Always"], OfTyping(c.TypingSound));
            _apply.Add(() => c.TypingSound = TypingOf(sound.SelectedIndex));
            Check(f, "Play it when AppleCat is in the bac_kground", c.PlaysTypingInBackground, v => c.PlaysTypingInBackground = v);
            var spoken = f.AddChoice("Speak t_yping", ["As in Settings", "Off", "Only while this buffer is open", "Always"], OfTyping(c.TypingSpeech));
            _apply.Add(() => c.TypingSpeech = TypingOf(spoken.SelectedIndex));
            Check(f, "Speak it when AppleCat is in the back_ground", c.SpeaksTypingInBackground, v => c.SpeaksTypingInBackground = v);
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

    /// <summary>One conversation has no choice about private chats. One that says so counts as always.</summary>
    private static int OfTyping(TypingFrom? from) => from switch { null => 0, TypingFrom.Off => 1, TypingFrom.Current => 2, _ => 3 };

    private static TypingFrom? TypingOf(int index) => index switch { 1 => TypingFrom.Off, 2 => TypingFrom.Current, 3 => TypingFrom.All, _ => null };

    /// <summary>The levels that people mean most, as plain check boxes.</summary>
    private Form Traffic()
    {
        var (f, c) = (new Form(), _conversation);
        (string Show, string Speak, Levels Level)[] all =
        [
            ("Show _joins", "Speak j_oins", Levels.Joins), ("Show _parts", "Speak p_arts", Levels.Parts),
            ("Show _quits", "Speak q_uits", Levels.Quits), ("Show _nick changes", "Speak nick _changes", Levels.Nicks),
        ];
        foreach (var (show, _, level) in all)
        {
            Check(f, show, (c.AllHidden & level) == Levels.None, v => c.AllHidden = v ? c.AllHidden & ~level : c.AllHidden | level);
        }

        foreach (var (_, speak, level) in all)
        {
            Check(f, speak, (c.SpokenLevels & level) != Levels.None, v => c.SpokenLevels = v ? c.SpokenLevels | level : c.SpokenLevels & ~level);
        }

        Check(f, "Sho_w who goes away and comes back", c.ShowsAway, v => c.ShowsAway = v);
        Check(f, "_Speak who goes away and comes back", c.SpeaksAway, v => c.SpeaksAway = v);
        Check(f, "Speak it when AppleCat is in the _background", c.SpeaksAwayInBackground, v => c.SpeaksAwayInBackground = v);
        Check(f, "Hide all of these from _inactive nicks", c.HidesIdleTraffic, v => c.HidesIdleTraffic = v);
        f.AddNote("What isn't shown isn't spoken either. What you don't change here goes on following Settings and the network.");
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

        Check(f, "_Pin above other buffers", c.IsPinned, v => c.IsPinned = v);
        Check(f, "Prote_ct from closing", c.IsProtected, v => c.IsProtected = v);
        if (c.IsTalk)
        {
            Check(f, "Show the pictu_res of links", c.ShowsPictures, v => c.ShowsPictures = v);
        }

        if (c.IsTalk)
        {
            AddBackground(f, c);
        }

        var number = f.AddText("B_uffer number (0 for the next free one)", c.Number.ToString(System.Globalization.CultureInfo.CurrentCulture));
        _checks.Add((number, t => IsNumber(t, out _) ? null : "Type a number from 0 to 999"));
        _apply.Add(() =>
        {
            if (IsNumber(number.Text.Trim(), out var chosen) && chosen != c.Number)
            {
                c.Network.App.SetNumber(c, chosen);
            }
        });
        f.AddNote("Alt+1 to Alt+0 go to buffers 1 to 10 and Alt+Shift+1 to Alt+Shift+0 to 11 to 20, unless you chose other keys. For any buffer, type its number after a slash, such as /21.");
        void Field(string label, Levels levels, Action<Levels> keep)
        {
            // The check boxes of the other page change some of them too.
            var text = LevelsWindow.AddField(this, f, label, levels);
            var before = text.Text;
            _levels.Add((text, v =>
            {
                if (text.Text != before)
                {
                    keep(v);
                }
            }
            ));
        }

        Field("Hidden _levels", c.AllHidden, v => c.AllHidden = v);
        Field("_Spoken levels", c.SpokenLevels, v => c.SpokenLevels = v);
        Field("Buffer le_vels (lines from elsewhere shown here)", c.Levels, v => c.Levels = v);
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
        var export = MakeButton("_Export history…", () => new ExportWindow(this, app, [new SavedConversation(id, key, 0, default, default)], c.Title).ShowDialog());
        export.Margin = new Thickness(0);
        f.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Margin = new Thickness(0, 8, 0, 0),
            Children = { export, MakeButton("_Delete history…", () => _ = SavedHistoryWindow.DeleteAsync(this, app, id, key, c.Title)) },
        });
        return f;
    }

    /// <summary>What a script or plugin has to set for this conversation.</summary>
    private Form Added(Extension extension)
    {
        var form = new Form();
        var settings = extension.SettingsOf(_conversation).ToList();
        HashSet<char> letters = settings.Exists(s => s.HasVariables) ? ['R'] : [];
        foreach (var setting in settings)
        {
            SettingsWindow.AddSetting(form, extension.App, setting, letters, extension.Read(setting, _conversation), t => extension.WhyNot(setting, t), v => extension.Change(setting, _conversation, v), _apply, _checks, extension.VariableSpace);
        }

        if (settings.Exists(s => s.HasVariables))
        {
            SettingsWindow.AddVariablesOf(extension, form);
        }

        return form;
    }

    /// <summary>The picture behind the messages here, which can be another than that of the settings.</summary>
    private void AddBackground(Form form, Conversation c)
    {
        var kind = form.AddChoice("_Background picture", ["As in Settings", "None", "Its own"], !c.HasOwnBackground ? 0 : c.BackgroundPicture.Length == 0 ? 1 : 2);
        var before = c.HasOwnBackground ? c.BackgroundPicture : "";
        var file = form.AddText("Pi_cture file", before);
        SettingsWindow.AddPictureButton(this, form, file);
        var browse = form.Children[^1];
        void Show()
        {
            Form.Show(file, kind.SelectedIndex == 2);
            browse.Visibility = kind.SelectedIndex == 2 ? Visibility.Visible : Visibility.Collapsed;
        }

        kind.SelectionChanged += (_, _) => Show();
        Show();
        _checks.Add((file, t => kind.SelectedIndex == 2 && t.Length == 0 ? "Choose a picture, or none" : null));
        _picture = file;
        _changedPicture = () => kind.SelectedIndex == 2 && file.Text.Trim() != before ? file.Text.Trim() : null;
        var had = kind.SelectedIndex;
        _apply.Add(() =>
        {
            if (had != kind.SelectedIndex || _changedPicture() is not null)
            {
                c.BackgroundPicture = kind.SelectedIndex switch { 1 => "", 2 => Backdrop.PathOf(file.Text.Trim()), _ => null };
            }
        });
    }

    private async void Accept()
    {
        if (await AcceptAsync(text => MessageBox.Show(this, text, Title, MessageBoxButton.OK, MessageBoxImage.Warning)) && IsLoaded)
        {
            DialogResult = true;
        }
    }

    internal async Task<bool> AcceptAsync(Action<string> warn)
    {
        if (_closed || !_ok.IsEnabled)
        {
            return false;
        }

        List<Action> first = [];
        foreach (var (text, keep) in _levels)
        {
            var levels = Levels.None;
            if (LevelText.Change(text.Text, ref levels) is { } wrong)
            {
                _pages.GoTo(text);
                warn($"There is no level {wrong}.");
                text.Focus();
                text.SelectAll();
                return false;
            }

            // Before the check boxes for some of them. Only kept once all of it is right.
            first.Add(() => keep(levels));
        }

        foreach (var (text, whyNot) in _checks)
        {
            if (whyNot(text.Text.Trim()) is { } problem)
            {
                _pages.GoTo(text);
                warn(problem + ".");
                text.Focus();
                text.SelectAll();
                return false;
            }
        }

        if (_picture is { } field && _changedPicture?.Invoke() is { } path)
        {
            string? problem;
            _ok.IsEnabled = _pages.IsEnabled = false;
            try
            {
                problem = await Backdrops.WhyNotAsync(path);
            }
            finally
            {
                _ok.IsEnabled = _pages.IsEnabled = true;
            }

            if (_closed || _conversation.IsClosed || _changedPicture() != path)
            {
                return false;
            }

            if (problem is not null)
            {
                _pages.GoTo(field);
                warn(problem + ".");
                field.Focus();
                field.SelectAll();
                return false;
            }
        }

        first.ForEach(a => a());
        _apply.ForEach(a => a());
        _conversation.Network.App.ApplyPreferences();
        return true;
    }
}
