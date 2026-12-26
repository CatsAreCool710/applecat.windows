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
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using AppleCat.Core;

namespace AppleCat;

/// <summary>Everything the user can choose. Nothing changes until OK.</summary>
internal sealed class SettingsWindow : Dialog
{
    private readonly List<Action> _apply = [];
    private readonly Preferences _p;
    private readonly IReadOnlyList<AppAction> _actions;
    private readonly Dictionary<string, string> _keys;
    private readonly RowList _keyList = new("Keys") { Height = 320 };

    private readonly RowList _soundList = new("Sounds") { Height = 260 };
    private readonly Dictionary<SoundEvent, bool> _switches;
    private readonly Dictionary<SoundEvent, string> _files;
    private readonly Action<SoundEvent, IReadOnlyDictionary<SoundEvent, string>, int> _play;
    private readonly List<(TextBox Text, Action<Levels> Keep)> _levels = [];
    private readonly List<(TextBox Text, string Name, int Least, int Most, Action<int> Keep)> _numbers = [];
    private readonly Pages _pages = new("Settings");
    private ComboBox? _volume;

    public SettingsWindow(
        Window owner, Preferences preferences, IReadOnlyList<AppAction> actions, Action<SoundEvent, IReadOnlyDictionary<SoundEvent, string>, int> play)
        : base(owner, "Settings", canResize: true)
    {
        Size(800, 600);
        _play = play;
        _switches = new(preferences.SoundSwitches);
        _files = new(preferences.SoundFiles);
        _p = preferences;
        _actions = actions;
        _keys = new Dictionary<string, string>(preferences.Keys);
        _pages.Add("Speech", Speech());
        _pages.Add("Messages", Messages());
        _pages.Add("Times", Times());
        _pages.Add("Windows", Windows());
        _pages.Add("Appearance", Look());
        _pages.Add("Alerts", Alerts());
        _pages.Add("Do not disturb", Quiet());
        _pages.Add("Filters", Hidden());
        _pages.Add("Sounds", SoundsPage());
        _pages.Add("Sound floods", Floods());
        _pages.Add("Writing", Writing());
        _pages.Add("History", History());
        _pages.Add("Files", Files());
        _pages.Add("Keys", KeysPage());
        Fill(_pages, MakeButton("OK", Accept, isDefault: true), MakeButton("Cancel", () => { }, isCancel: true));
        Loaded += (_, _) => _pages.FocusName();
    }

    private void Check(Form form, string label, bool value, Action<bool> keep)
    {
        var box = form.AddCheck(label, value);
        _apply.Add(() => keep(box.IsChecked == true));
    }

    private ComboBox Choice(Form form, string label, string[] choices, int value, Action<int> keep)
    {
        var box = form.AddChoice(label, choices, value);
        _apply.Add(() => keep(box.SelectedIndex));
        return box;
    }

    private void LevelsField(Form form, string label, Levels value, Action<Levels> keep) =>
        _levels.Add((LevelsWindow.AddField(this, form, label, value), keep));

    private void Number(Form form, string label, int value, int least, int most, Action<int> keep) => _numbers.Add((
        form.AddText(label, value.ToString(CultureInfo.CurrentCulture)), label.Replace("_", "", StringComparison.Ordinal), least, most, keep));

    private Form Speech()
    {
        var f = new Form();
        Check(f, "_Speak what happens", _p.Speaks, v => _p.Speaks = v);
        Check(f, "Messages in the _open conversation", _p.SpeaksOpenConversation, v => _p.SpeaksOpenConversation = v);
        Check(f, "Messages in other c_hannels", _p.SpeaksOtherChannels, v => _p.SpeaksOtherChannels = v);
        Check(f, "_Mentions", _p.SpeaksMentions, v => _p.SpeaksMentions = v);
        Check(f, "_Private messages", _p.SpeaksPrivateMessages, v => _p.SpeaksPrivateMessages = v);
        Check(f, "Speak while another program is in _front", _p.SpeaksInBackground, v => _p.SpeaksInBackground = v);
        Check(f, "_Count messages when many come at once", _p.SumsUpBusyChannels, v => _p.SumsUpBusyChannels = v);
        Check(f, "Yo_ur own messages, once sent", _p.SpeaksOwnMessages, v => _p.SpeaksOwnMessages = v);
        Check(f, "Connecting and _losing the connection", _p.SpeaksConnection, v => _p.SpeaksConnection = v);
        Check(f, "F_riends coming and going", _p.SpeaksFriends, v => _p.SpeaksFriends = v);
        Check(f, "The to_pic when you join a channel", _p.SpeaksTopicOnJoin, v => _p.SpeaksTopicOnJoin = v);
        Check(f, "Someone starting to _type", _p.SpeaksTyping, v => _p.SpeaksTyping = v);
        Check(f, "Use Windows' own _voice when no screen reader is running", _p.UsesWindowsVoice, v => _p.UsesWindowsVoice = v);
        Check(f, "Channel names as _words, without signs", _p.SpeaksPlainNames, v => _p.SpeaksPlainNames = v);
        LevelsField(f, "Lines that are spok_en in the open conversation", _p.SpokenLevels, v => _p.SpokenLevels = v);
        return f;
    }

    private Form Messages()
    {
        var f = new Form();
        Choice(f, "_Order of a spoken message", ["Nick first", "Text first"], _p.TextComesFirst ? 1 : 0, v => _p.TextComesFirst = v == 1);
        LevelsField(f, "Lines that aren't s_hown", _p.HiddenLevels, v => _p.HiddenLevels = v);
        LevelsField(f, "Lines that count as _unread", _p.ActivityLevels, v => _p.ActivityLevels = v);
        Check(f, "Show the server's _message of the day", _p.ShowsMessageOfTheDay, v => _p.ShowsMessageOfTheDay = v);
        return f;
    }

    private Form Times()
    {
        var f = new Form();
        string[] places = ["Not at all", "Before the message", "After the message"];
        Choice(f, "Time in the message _list, when read", places, (int)_p.ListTime, v => _p.ListTime = (TimePlace)v);
        Choice(f, "Time of new messages, when _spoken", places, (int)_p.SpokenTime, v => _p.SpokenTime = (TimePlace)v);
        Choice(f, "Time on sc_reen", places, (int)_p.ShownTime, v => _p.ShownTime = (TimePlace)v);
        var now = DateTimeOffset.Now;
        string Sample(TimeFormat format) => Wording.Time(now, format, false, "");
        var format = Choice(f, "_Format", ["As in Windows, " + Sample(TimeFormat.System), "24 hours, " + Sample(TimeFormat.Hours24),
            "12 hours, " + Sample(TimeFormat.Hours12), "A pattern of your own"], (int)_p.TimeFormat, v => _p.TimeFormat = (TimeFormat)Math.Max(0, v));
        var pattern = f.AddText("_Pattern, such as HH:mm:ss", _p.TimePattern);
        void ShowPattern() => Form.Show(pattern, format.SelectedIndex == (int)TimeFormat.Custom);
        format.SelectionChanged += (_, _) => ShowPattern();
        ShowPattern();
        _apply.Add(() => _p.TimePattern = pattern.Text.Trim());
        Check(f, "S_econds", _p.TimeHasSeconds, v => _p.TimeHasSeconds = v);
        Choice(f, "_Which time", ["When the server says it was sent", "When it got here, by this computer's clock"], _p.UsesOwnClock ? 1 : 0, v => _p.UsesOwnClock = v == 1);
        Check(f, "A line for each new _day", _p.ShowsDays, v => _p.ShowsDays = v);
        LevelsField(f, "Lines that _have a time", _p.TimeLevels, v => _p.TimeLevels = v);
        return f;
    }

    private Form Windows()
    {
        var f = new Form();
        string[] routes = ["The network", "The network and the open conversation", "Every conversation"];
        Choice(f, "_Errors go to", routes, (int)_p.ErrorsGo, v => _p.ErrorsGo = (RoutePlace)v);
        Choice(f, "Errors about a _channel go there, and to", ["Nowhere else", "The open conversation", "Every conversation"], (int)_p.ChannelErrorsGo, v => _p.ChannelErrorsGo = (RoutePlace)v);
        Choice(f, "_Invitations go to", routes, (int)_p.InvitesGo, v => _p.InvitesGo = (RoutePlace)v);
        Choice(f, "_Wallops go to", routes, (int)_p.WallopsGo, v => _p.WallopsGo = (RoutePlace)v);
        LevelsField(f, "_Private lines that open a chat", _p.ChatLevels, v => _p.ChatLevels = v);
        Check(f, "Windows with a line's _level go before its channel or chat", _p.ChecksLevelFirst, v => _p.ChecksLevelFirst = v);
        LevelsField(f, "Levels of channels and chats without any of their _own", _p.DefaultLevels, v => _p.DefaultLevels = v);
        return f;
    }

    private Form Look()
    {
        var f = new Form();
        Choice(f, "_Theme", ["Same as Windows", "Light", "Dark"], (int)_p.Theme, v => _p.Theme = (ThemeChoice)v);
        double[] sizes = [0.8, 0.9, 1, 1.1, 1.25, 1.5, 1.75, 2, 2.5, 3];
        var size = Array.IndexOf(sizes, sizes.MinBy(s => Math.Abs(s - _p.TextScale)));
        Choice(f, "Text _size", [.. sizes.Select(s => s.ToString("P0", CultureInfo.CurrentCulture))], size, v =>
        {
            // One set with the keys can lie between these. Leave it unless another was chosen.
            if (v != size)
            {
                _p.TextScale = sizes[v];
            }
        });
        var fonts = Fonts.SystemFontFamilies.Select(s => s.Source).Order(StringComparer.CurrentCultureIgnoreCase).Prepend("Usual").ToArray();
        Choice(f, "_Font of messages", fonts, Math.Max(0, Array.IndexOf(fonts, _p.Font)), v => _p.Font = v <= 0 ? "" : fonts[v]);
        Check(f, "_Compact messages", _p.IsCompact, v => _p.IsCompact = v);
        Check(f, "C_olored nicks", _p.ColorsNicks, v => _p.ColorsNicks = v);
        Check(f, "Bold, colors and other fo_rmatting", _p.ShowsFormatting, v => _p.ShowsFormatting = v);
        Check(f, "List of _people", _p.ShowsPeople, v => _p.ShowsPeople = v);
        return f;
    }

    private Form Alerts()
    {
        var f = new Form();
        var words = f.AddText("_Words that count as a mention, one on each line", string.Join(Environment.NewLine, _p.MentionWords), hasLines: true);
        _apply.Add(() => _p.MentionWords = Lines(words.Text));
        Check(f, "Windows _notifications", _p.ShowsNotifications, v => _p.ShowsNotifications = v);
        Check(f, "Notifications show what _encrypted messages say", _p.NotifiesEncrypted, v => _p.NotifiesEncrypted = v);
        Check(f, "_Flash the taskbar button", _p.FlashesTaskbar, v => _p.FlashesTaskbar = v);
        Check(f, "_Keep running in the notification area when the window is closed", _p.KeepsRunning, v => _p.KeepsRunning = v);
        return f;
    }

    private Form Quiet()
    {
        var f = new Form();
        Check(f, "Mark me _away while it is on", _p.QuietIsAway, v => _p.QuietIsAway = v);
        Check(f, "_Stop Windows notifications during Do not disturb", _p.QuietStopsNotifications, v => _p.QuietStopsNotifications = v);
        Check(f, "Let _private messages through", _p.QuietAllowsPrivate, v => _p.QuietAllowsPrivate = v);
        var nicks = f.AddText("_Nicks that get through, one on each line", string.Join(Environment.NewLine, _p.QuietAllowed), hasLines: true);
        _apply.Add(() => _p.QuietAllowed = Lines(nicks.Text));
        return f;
    }

    private Form Hidden()
    {
        var f = new Form();
        var texts = f.AddText("_Hide messages with these texts, one on each line. With a * in it, a text is what the whole message is like",
            string.Join(Environment.NewLine, _p.Filters), hasLines: true);
        _apply.Add(() => _p.Filters = Lines(texts.Text));
        return f;
    }

    private Form SoundsPage()
    {
        var f = new Form();
        Check(f, "_Sounds", _p.PlaysSounds, v => _p.PlaysSounds = v);
        int[] volumes = [10, 20, 30, 40, 50, 60, 70, 80, 90, 100];
        var volume = Math.Max(0, Array.IndexOf(volumes, volumes.MinBy(v => Math.Abs(v - _p.SoundVolume))));
        _volume = Choice(f, "_Volume", [.. volumes.Select(v => (v / 100.0).ToString("P0", CultureInfo.CurrentCulture))], volume,
            v => _p.SoundVolume = volumes[Math.Max(0, v)]);
        Choice(f, "Messages and events sound _from", ["The open conversation", "The open conversation, even in the background", "Every conversation"],
            (int)_p.SoundsFrom, v => _p.SoundsFrom = (SoundPlace)v);
        Check(f, "While another program is in fr_ont", _p.PlaysSoundsInBackground, v => _p.PlaysSoundsInBackground = v);
        f.Add("_Each sound", _soundList);
        _soundList.Chosen += _ => TurnSound();
        FillSounds(0);
        var buttons = new WrapPanel();
        var turn = MakeButton("_Turn on or off", TurnSound);
        turn.Margin = new Thickness(0);
        buttons.Children.Add(turn);
        buttons.Children.Add(MakeButton("_Hear", () => WithSound(s => _play(s, _files, volumes[Math.Max(0, _volume.SelectedIndex)]))));
        buttons.Children.Add(MakeButton("Your o_wn file…", ChooseSound));
        buttons.Children.Add(MakeButton("_Usual sound", () => WithSound(s =>
        {
            _files.Remove(s);
            RefillSounds();
        })));
        buttons.Children.Add(MakeButton("All o_n", () => TurnAll(true)));
        buttons.Children.Add(MakeButton("A_ll off", () => TurnAll(false)));
        f.Children.Add(buttons);
        _apply.Add(() =>
        {
            _p.SoundSwitches = _switches;
            _p.SoundFiles = _files;
        });
        return f;
    }

    private Form Floods()
    {
        var f = new Form();
        Check(f, "_Limit floods of sounds", _p.LimitsSounds, v => _p.LimitsSounds = v);
        Number(f, "_Milliseconds between sounds", _p.SoundGap, 0, 5000, v => _p.SoundGap = v);
        Number(f, "Milliseconds between mentions and _private messages", _p.AlertGap, 0, 5000, v => _p.AlertGap = v);
        Check(f, "_Always play important ones, such as being kicked or a failed login", _p.AlwaysPlaysImportant, v => _p.AlwaysPlaysImportant = v);
        Check(f, "Go _quiet when many mentions and private messages come at once", _p.QuietsFloods, v => _p.QuietsFloods = v);
        Number(f, "_How many before going quiet", _p.FloodCount, 1, 100, v => _p.FloodCount = v);
        Number(f, "Counted within how many _seconds", _p.FloodSeconds, 1, 600, v => _p.FloodSeconds = v);
        Number(f, "Seconds without any before sounds come _back", _p.FloodLull, 1, 600, v => _p.FloodLull = v);
        Choice(f, "Mentions and private messages you miss_ed", ["One sound for all of them", "No sound", "A sound for each"],
            (int)_p.CatchUpSound, v => _p.CatchUpSound = (CatchUpSound)v);
        Number(f, "Minutes old before one c_ounts as missed", _p.MissedMinutes, 1, 60, v => _p.MissedMinutes = v);
        return f;
    }

    private void WithSound(Action<SoundEvent> act)
    {
        if (_soundList.SelectedItem is SoundEntry entry)
        {
            act(entry.Info.Event);
        }
    }

    private bool IsOn(SoundInfo info) => _switches.TryGetValue(info.Event, out var isOn) ? isOn : info.IsUsuallyOn;

    private void FillSounds(int selected)
    {
        _soundList.ItemsSource = Sounds.All.Select(i => new SoundEntry(i, IsOn(i), _files.GetValueOrDefault(i.Event))).ToList();
        _soundList.SelectedIndex = selected;
    }

    private void RefillSounds()
    {
        FillSounds(_soundList.SelectedIndex);
        _soundList.FocusRow();
    }

    private void TurnSound() => WithSound(sound =>
    {
        Sounds.Switch(_switches, sound, !IsOn(Sounds.Of(sound)));
        RefillSounds();
    });

    private void TurnAll(bool isOn)
    {
        foreach (var info in Sounds.All)
        {
            Sounds.Switch(_switches, info.Event, isOn);
        }

        RefillSounds();
    }

    private void ChooseSound() => WithSound(sound =>
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Sound for " + Sounds.Of(sound).Name,
            Filter = "Sounds|*.wav;*.mp3;*.wma;*.m4a;*.flac|All files|*.*",
        };
        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            SoundPlayer.Read(dialog.FileName);
        }
#pragma warning disable CA1031 // The file can be anything, and each kind fails in its own way.
        catch (Exception e)
#pragma warning restore CA1031
        {
            MessageBox.Show(this, "That file can't be played: " + e.Message, "Sound", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        _files[sound] = dialog.FileName;
        RefillSounds();
    });

    private sealed record SoundEntry(SoundInfo Info, bool IsOn, string? File)
    {
        public override string ToString() => $"{Info.Name}, {(IsOn ? "on" : "off")}{(File is null ? "" : ", " + Path.GetFileName(File))}. {Info.Group}";
    }

    private Form Writing()
    {
        var f = new Form();
        Check(f, "_Tab finishes nicks, channels and commands", _p.TabCompletes, v => _p.TabCompletes = v);
        Check(f, "_Up and Down go through what you sent in that conversation only", _p.KeepsSentApart, v => _p.KeepsSentApart = v);
        Check(f, "Check _spelling", _p.ChecksSpelling, v => _p.ChecksSpelling = v);
        Check(f, "Tell others when you are t_yping", _p.SendsTyping, v => _p.SendsTyping = v);
        Check(f, "Tell others which _program you use, when they ask", _p.AnswersVersion, v => _p.AnswersVersion = v);
        Choice(f, "_Off-the-Record with others", ["Answer verified people, and tell me about others", "Answer everyone", "Answer no one"], (int)_p.OtrAnswer, v => _p.OtrAnswer = (OtrAnswer)v);
        var quit = f.AddText("_Message when you leave", _p.QuitMessage);
        _apply.Add(() => _p.QuitMessage = quit.Text.Trim());
        return f;
    }

    private Form History()
    {
        var f = new Form();
        Check(f, "_Keep messages on this computer", _p.KeepsHistory, v => _p.KeepsHistory = v);
        int[] days = [0, 7, 30, 90, 365];
        var at = Math.Max(0, Array.IndexOf(days, _p.HistoryDays));
        Choice(f, "For _how long", ["Always", "A week", "A month", "Three months", "A year"], at, v => _p.HistoryDays = days[Math.Max(0, v)]);
        Check(f, "Keep messages of _encrypted conversations too", _p.KeepsEncrypted, v => _p.KeepsEncrypted = v);
        Check(f, "Keep _joins, parts and the like too", _p.KeepsEvents, v => _p.KeepsEvents = v);
        Check(f, "_Write conversations to text files", _p.WritesLogs, v => _p.WritesLogs = v);
        var folder = f.AddText("_Folder for them, or empty for AppleCat logs in Documents", _p.LogFolder);
        _apply.Add(() => _p.LogFolder = Path.IsPathFullyQualified(folder.Text.Trim()) ? folder.Text.Trim() : "");
        Choice(f, "_Text files", ["One for each conversation", "One for each month", "One for each day"], (int)_p.LogFiles, v => _p.LogFiles = (LogFiles)Math.Max(0, v));
        return f;
    }

    private Form Files()
    {
        var f = new Form();
        var folder = f.AddText("_Folder for files from people, or empty for Downloads", _p.FileFolder);
        _apply.Add(() => _p.FileFolder = Path.IsPathFullyQualified(folder.Text.Trim()) ? folder.Text.Trim() : "");
        Choice(f, "When you _send a file", ["Decide by this computer's address", "They connect to this computer", "This computer connects to them"], (int)_p.FileWay, v => _p.FileWay = (FileWay)Math.Max(0, v));
        var ports = f.AddText("_Ports to listen on, such as 5000-5010, or empty for any", _p.FilePorts);
        _apply.Add(() => _p.FilePorts = FileTransfers.Ports(ports.Text) is null ? "" : ports.Text.Trim());
        var address = f.AddText("_Address to give to others, or empty for this computer's own", _p.FileAddress);
        _apply.Add(() => _p.FileAddress = System.Net.IPAddress.TryParse(address.Text.Trim(), out _) ? address.Text.Trim() : "");
        return f;
    }

    private Form KeysPage()
    {
        var f = new Form();
        f.Add("_Keys", _keyList);
        _keyList.Chosen += _ => ChangeKeys();
        var buttons = new StackPanel { Orientation = Orientation.Horizontal };
        var change = MakeButton("_Change…", ChangeKeys);
        change.Margin = new Thickness(0);
        buttons.Children.Add(change);
        buttons.Children.Add(MakeButton("_No keys", () => SetKeys("")));
        buttons.Children.Add(MakeButton("_Usual keys", () => SetKeys(null)));
        f.Children.Add(buttons);
        FillKeys(0);
        _apply.Add(() => _p.Keys = _keys);
        return f;
    }

    private void FillKeys(int selected)
    {
        var map = new KeyMap(_actions, _keys);
        _keyList.ItemsSource = _actions.Select(a => new KeyEntry(a, map.KeysOf(a)?.ToString() ?? "no keys")).ToList();
        _keyList.SelectedIndex = selected;
    }

    private void ChangeKeys()
    {
        if (_keyList.SelectedItem is not KeyEntry entry || KeysWindow.For(this, entry.Action.Name) is not { } keys)
        {
            return;
        }

        if (new KeyMap(_actions, _keys).Find(keys) is { } other && other != entry.Action)
        {
            if (MessageBox.Show(this, $"{keys} is for {other.Name}. Use it for {entry.Action.Name} instead?", "Keys",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            {
                return;
            }

            _keys[other.Id] = "";
        }

        SetKeys(keys.ToString());
    }

    private void SetKeys(string? keys)
    {
        if (_keyList.SelectedItem is not KeyEntry entry)
        {
            return;
        }

        if (keys is null)
        {
            _keys.Remove(entry.Action.Id);
        }
        else
        {
            _keys[entry.Action.Id] = keys;
        }

        FillKeys(_keyList.SelectedIndex);
        _keyList.FocusRow();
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

            _apply.Add(() => keep(levels));
        }

        foreach (var (text, name, least, most, keep) in _numbers)
        {
            if (!int.TryParse(text.Text, NumberStyles.Integer, CultureInfo.CurrentCulture, out var number) || number < least || number > most)
            {
                _pages.GoTo(text);
                MessageBox.Show(this, $"{name}: a number from {least} to {most}.", "Settings", MessageBoxButton.OK, MessageBoxImage.Warning);
                text.Focus();
                text.SelectAll();
                return;
            }

            _apply.Add(() => keep(number));
        }

        _apply.ForEach(a => a());
        DialogResult = true;
    }

    internal static List<string> Lines(string text) =>
        [.. text.Split((char[])['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)];

    private sealed record KeyEntry(AppAction Action, string Keys)
    {
        public override string ToString() => $"{Action.Name}: {Keys}";
    }
}

/// <summary>Waits for new keys to be pressed.</summary>
internal sealed class KeysWindow : Dialog
{
    private KeyChord? _keys;

    private KeysWindow(Window owner, string what)
        : base(owner, $"Keys for {what}")
    {
        var text = new Label { Content = "Press the new keys, or Escape to cancel", Focusable = true, Padding = new Thickness(16) };
        AutomationProperties.SetName(text, "Press the new keys, or Escape to cancel");
        Fill(text);
        PreviewKeyDown += (_, e) =>
        {
            e.Handled = true;
            if (KeyChord.From(e) is not { } keys)
            {
                return;
            }

            if (keys is { Key: Key.Escape, Modifiers: ModifierKeys.None })
            {
                DialogResult = false;
            }
            else if (keys.IsUsable)
            {
                _keys = keys;
                DialogResult = true;
            }
            else
            {
                text.Content = $"{keys} can't be used. Use Ctrl, Alt or an F key, but not Ctrl and Alt together";
                AutomationProperties.SetName(text, (string)text.Content);
            }
        };
        Loaded += (_, _) => text.Focus();
    }

    public static KeyChord? For(Window owner, string what)
    {
        var window = new KeysWindow(owner, what);
        return window.ShowDialog() == true ? window._keys : null;
    }
}
