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
    private readonly RowList _keyList = new("Keyboard shortcuts") { Height = 320 };

    private readonly RowList _soundList = new("Sounds") { Height = 260 };
    private readonly Dictionary<SoundEvent, bool> _switches;
    private readonly Dictionary<SoundEvent, string> _files;
    private readonly Action<SoundEvent, IReadOnlyDictionary<SoundEvent, string>, int> _play;
    private readonly List<(TextBox Text, Action<Levels> Keep)> _levels = [];
    private readonly List<(TextBox Text, string Name, int Least, int Most, Action<int> Keep)> _numbers = [];
    private readonly Pages _pages = new("Settings");
    private readonly Preferences _floods = new();
    private ComboBox? _volume;
    private ComboBox? _logFiles;
    private TextBox? _logPattern;
    private TextBox? _logTime;

    public SettingsWindow(
        Window owner, Preferences preferences, IReadOnlyList<AppAction> actions, Action<SoundEvent, IReadOnlyDictionary<SoundEvent, string>, int> play)
        : base(owner, "Settings", canResize: true)
    {
        Size(800, 600);
        _play = play;
        _switches = new(preferences.SoundSwitches);
        _files = new(preferences.SoundFiles);
        _p = preferences;
        FloodWindow.Copy(preferences, _floods);
        _actions = actions;
        _keys = new Dictionary<string, string>(preferences.Keys);
        _pages.Add("Speech", Speech());
        _pages.Add("Messages", Messages());
        _pages.Add("Times", Times());
        _pages.Add("Windows", Windows());
        _pages.Add("Appearance", Look());
        _pages.Add("Chat layout", Layout());
        _pages.Add("Notifications", Notifications());
        _pages.Add("Sounds", SoundsPage());
        _pages.Add("Writing", Writing());
        _pages.Add("Default messages and CTCP", Replies());
        _pages.Add("History and logging", History());
        _pages.Add("Files", Files());
        _pages.Add("Keyboard shortcuts", KeysPage());
        Fill(_pages, MakeButton("OK", Accept, isDefault: true), MakeButton("Cancel", () => { }, isCancel: true));
        Loaded += (_, _) => _pages.FocusName();
        ShowPreview();
    }

    // ---- What the preview shows at once. It has preferences of its own until OK.

    private readonly List<Action<Preferences>> _looks = [];
    private readonly MessageList _preview = new() { Height = 220, IsHitTestVisible = false, Focusable = false, IsTabStop = false };

    private void ShowPreview()
    {
        var preferences = new Settings { Preferences = _p }.Copy().Preferences;
        _looks.ForEach(l => l(preferences));
        _preview.Preferences = preferences;
        _preview.ItemsSource = SampleLines.For(preferences);
    }

    private void Keep(Action<Preferences> look)
    {
        _looks.Add(look);
        _apply.Add(() => look(_p));
    }

    private ComboBox Pick(Form form, string label, string[] choices, int value, Action<Preferences, int> keep)
    {
        var box = form.AddChoice(label, choices, value);
        Keep(p => keep(p, Math.Max(0, box.SelectedIndex)));
        box.SelectionChanged += (_, _) => ShowPreview();
        return box;
    }

    private void Tick(Form form, string label, bool value, Action<Preferences, bool> keep)
    {
        var box = form.AddCheck(label, value);
        Keep(p => keep(p, box.IsChecked == true));

        // Not Click, which doesn't come when a screen reader or voice control changes the box.
        box.Checked += (_, _) => ShowPreview();
        box.Unchecked += (_, _) => ShowPreview();
    }

    private void Percent(Form form, string label, int[] choices, int value, Action<Preferences, int> keep)
    {
        var at = Array.IndexOf(choices, choices.MinBy(c => Math.Abs(c - value)));
        Pick(form, label, [.. choices.Select(c => (c / 100.0).ToString("P0", CultureInfo.CurrentCulture))], at, (p, v) =>
        {
            // One set with a command can lie between these. Leave it unless another was chosen.
            if (v != at)
            {
                keep(p, choices[v]);
            }
        });
    }

    private Form Layout()
    {
        var f = new Form();
        Pick(f, "_Layout", ["Nick and message in one line", "Nicks in a column", "Nick above the messages"], (int)_p.Layout, (p, v) => p.Layout = (MessageLayout)v);
        Pick(f, "_Space between messages", ["Tight", "Normal", "Relaxed"], (int)_p.Spacing, (p, v) => p.Spacing = (MessageSpacing)v);
        Percent(f, "Line _height", [100, 115, 125, 150, 175, 200, 250], _p.LineHeight, (p, v) => p.LineHeight = v);
        Pick(f, "_Around nicks", ["ann: hello", "<ann> hello", "[ann] hello", "ann hello"], (int)_p.NickMarks, (p, v) => p.NickMarks = (NickMarks)v);
        Tick(f, "Nick status, such as @ for _operators", _p.ShowsNickModes, (p, v) => p.ShowsNickModes = v);
        Tick(f, "Colored _nicks", _p.ColorsNicks, (p, v) => p.ColorsNicks = v);
        Tick(f, "_Bold, italics and other formatting", _p.ShowsFormatting, (p, v) => p.ShowsFormatting = v);
        Tick(f, "_Colors in messages", _p.ShowsColors, (p, v) => p.ShowsColors = v);
        Tick(f, "Colored _joins, parts and quits", _p.ColorsEvents, (p, v) => p.ColorsEvents = v);
        KeyboardNavigation.SetTabNavigation(_preview, KeyboardNavigationMode.None);
        AutomationProperties.SetName(_preview, "Preview");
        f.Children.Add(_preview);
        return f;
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

    private static void Heading(Form form, string text)
    {
        var heading = new TextBlock { Text = text, FontSize = 16, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 12, 0, 6) };
        AutomationProperties.SetHeadingLevel(heading, AutomationHeadingLevel.Level2);
        form.Children.Add(heading);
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
        Check(f, "The topic when you _join a channel", _p.SpeaksTopicOnJoin, v => _p.SpeaksTopicOnJoin = v);
        Check(f, "Someone starting to _type", _p.SpeaksTyping, v => _p.SpeaksTyping = v);
        Check(f, "Use Windows' own _voice when no screen reader is running", _p.UsesWindowsVoice, v => _p.UsesWindowsVoice = v);
        Choice(f, "Say the _network with a conversation", ["When it is on another network", "Always", "Never"], (int)_p.SpeaksNetwork, v => _p.SpeaksNetwork = (SpokenNetwork)v);
        Check(f, "Channel names as _words, without signs", _p.SpeaksPlainNames, v => _p.SpeaksPlainNames = v);
        LevelsField(f, "Lines that are spok_en in the open conversation", _p.SpokenLevels, v => _p.SpokenLevels = v);
        return f;
    }

    private Form Messages()
    {
        var f = new Form();
        Choice(f, "_Order of a spoken message", ["Nick first", "Text first"], _p.TextComesFirst ? 1 : 0, v => _p.TextComesFirst = v == 1);
        var texts = f.AddText("Hide messages with these _texts, one on each line. With a * in it, a text is what the whole message is like",
            string.Join(Environment.NewLine, _p.Filters), hasLines: true);
        _apply.Add(() => _p.Filters = Lines(texts.Text));
        LevelsField(f, "Lines that aren't s_hown", _p.HiddenLevels, v => _p.HiddenLevels = v);
        LevelsField(f, "Lines that count as _unread", _p.ActivityLevels, v => _p.ActivityLevels = v);
        Choice(f, "Coming _back to the message list goes to", ["The line you were at", "The newest line"], _p.ListStartsAtNewest ? 1 : 0, v => _p.ListStartsAtNewest = v == 1);
        Check(f, "Hide _joins, parts and quits of those who haven't said anything lately", _p.HidesIdleTraffic, v => _p.HidesIdleTraffic = v);
        Number(f, "How many m_inutes back that looks", _p.IdleMinutes, 1, 1440, v => _p.IdleMinutes = v);
        Check(f, "Show the server's _message of the day", _p.ShowsMessageOfTheDay, v => _p.ShowsMessageOfTheDay = v);
        return f;
    }

    private Form Times()
    {
        var f = new Form();
        string[] places = ["Not at all", "Before the message", "After the message"];
        Choice(f, "Time in the message _list, when read", places, (int)_p.ListTime, v => _p.ListTime = (TimePlace)v);
        Choice(f, "Time of new messages, when _spoken", places, (int)_p.SpokenTime, v => _p.SpokenTime = (TimePlace)v);
        Pick(f, "Time on sc_reen", places, (int)_p.ShownTime, (p, v) => p.ShownTime = (TimePlace)v);
        Pick(f, "_Around the time on screen", ["Nothing", "[Square brackets]", "(Round brackets)", "<Angle brackets>"], (int)_p.TimeBrackets, (p, v) => p.TimeBrackets = (Brackets)v);
        Pick(f, "_Color of the time", ["Dim", "Same as text", "Same as links"], (int)_p.TimeColor, (p, v) => p.TimeColor = (TimeColor)v);
        Tick(f, "On screen _only when it changes", _p.ShowsTimeOnce, (p, v) => p.ShowsTimeOnce = v);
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
        var fonts = Fonts.SystemFontFamilies.Select(s => s.Source).Order(StringComparer.CurrentCultureIgnoreCase).Prepend("Default").ToArray();
        Pick(f, "_Font of messages", fonts, Math.Max(0, Array.IndexOf(fonts, _p.Font)), (p, v) => p.Font = v <= 0 ? "" : fonts[v]);
        Tick(f, "_Bold text in messages", _p.HasBoldText, (p, v) => p.HasBoldText = v);
        Check(f, "_Nick list", _p.ShowsPeople, v => _p.ShowsPeople = v);
        Percent(f, "Nick list text si_ze", [50, 75, 90, 100, 110, 125, 150, 175, 200], _p.NickListSize, (p, v) => p.NickListSize = v);
        Check(f, "To_pic bar", _p.ShowsTopic, v => _p.ShowsTopic = v);
        Check(f, "Stat_us bar", _p.ShowsStatusBar, v => _p.ShowsStatusBar = v);
        return f;
    }

    private Form Notifications()
    {
        var f = new Form();
        var words = f.AddText("_Highlight words, which count as mentions, one on each line. *help* is in helpful too", string.Join(Environment.NewLine, _p.MentionWords), hasLines: true);
        _apply.Add(() => _p.MentionWords = Lines(words.Text));
        Check(f, "Windows _notifications", _p.ShowsNotifications, v => _p.ShowsNotifications = v);
        Check(f, "Notifications show what _encrypted messages say", _p.NotifiesEncrypted, v => _p.NotifiesEncrypted = v);
        Check(f, "_Flash the taskbar button", _p.FlashesTaskbar, v => _p.FlashesTaskbar = v);
        Check(f, "_Keep running in the notification area when the window is closed", _p.KeepsRunning, v => _p.KeepsRunning = v);
        Heading(f, "Do not disturb");
        Check(f, "Mark me _away while it is on", _p.QuietIsAway, v => _p.QuietIsAway = v);
        Check(f, "_Stop Windows notifications during Do not disturb", _p.QuietStopsNotifications, v => _p.QuietStopsNotifications = v);
        Check(f, "Let _private messages through", _p.QuietAllowsPrivate, v => _p.QuietAllowsPrivate = v);
        var nicks = f.AddText("Ni_cks that get through, one on each line", string.Join(Environment.NewLine, _p.QuietAllowed), hasLines: true);
        _apply.Add(() => _p.QuietAllowed = Lines(nicks.Text));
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
        Check(f, "Limit floods of so_unds", _p.LimitsSounds, v => _p.LimitsSounds = v);
        var floods = MakeButton("Flood settin_gs…", () => FloodWindow.For(this, _floods));
        floods.HorizontalAlignment = HorizontalAlignment.Left;
        floods.Margin = new Thickness(0, 0, 0, 8);
        f.Children.Add(floods);
        _apply.Add(() => FloodWindow.Copy(_floods, _p));
        f.Add("_Each sound", _soundList);
        _soundList.Chosen += _ => TurnSound();
        FillSounds(0);
        var buttons = new WrapPanel();
        var turn = MakeButton("_Turn on or off", TurnSound);
        turn.Margin = new Thickness(0);
        buttons.Children.Add(turn);
        buttons.Children.Add(MakeButton("_Hear", () => WithSound(s => _play(s, _files, volumes[Math.Max(0, _volume.SelectedIndex)]))));
        buttons.Children.Add(MakeButton("_Choose sound file…", ChooseSound));
        buttons.Children.Add(MakeButton("Reset to _default", () => WithSound(s =>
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
        Choice(f, "_Off-the-Record with others", ["Answer verified nicks, and tell me about others", "Answer everyone", "Answer no one"], (int)_p.OtrAnswer, v => _p.OtrAnswer = (OtrAnswer)v);
        return f;
    }

    private Form Replies()
    {
        var f = new Form();
        void Text(string label, string value, Action<string> keep)
        {
            var box = f.AddText(label, value);
            _apply.Add(() => keep(box.Text.Trim()));
        }

        Text("_Quit message", _p.QuitMessage, v => _p.QuitMessage = v);
        Text("_Part message", _p.PartMessage, v => _p.PartMessage = v);
        Text("_Kick message", _p.KickMessage, v => _p.KickMessage = v);
        Text("_Away message", _p.AwayMessage, v => _p.AwayMessage = v);
        Heading(f, "CTCP replies");
        string[] shown = ["VERSION", "TIME", "USERINFO", "FINGER"];
        foreach (var (name, label) in shown.Zip(["_VERSION reply, or empty for none", "_TIME reply, such as $Z, or empty for none", "_USERINFO reply, or empty for none", "_FINGER reply, or empty for none"]))
        {
            Text(label, _p.CtcpReplies.GetValueOrDefault(name) ?? "", v => _p.CtcpReplies = _p.CtcpReplies.SetItem(name, v));
        }

        var others = f.AddText("_Other CTCP replies, one on each line, such as SOURCE example.org", CtcpText.Write(_p.CtcpReplies.RemoveRange(shown)), hasLines: true);
        _apply.Add(() => _p.CtcpReplies = CtcpText.Read(others.Text).SetItems(_p.CtcpReplies.Where(r => shown.Contains(r.Key))));
        f.AddText("Va_riables for all of these", string.Join(Environment.NewLine, Variables.All.Select(v => $"${v.Name}: {v.About}")), hasLines: true).IsReadOnly = true;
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
        _logFiles = Choice(f, "_Text files", ["One for each conversation", "One for each month", "One for each day", "Names of my own"], (int)_p.LogFiles, v => _p.LogFiles = (LogFiles)Math.Max(0, v));
        _logPattern = f.AddText("File _names, with {network}, {name}, {year}, {month} and {day}", _p.LogPattern);
        void ShowPattern() => Form.Show(_logPattern, _logFiles.SelectedIndex == (int)LogFiles.Pattern);
        _logFiles.SelectionChanged += (_, _) => ShowPattern();
        ShowPattern();
        _logTime = f.AddText("T_ime before each line, or empty for none", _p.LogTime);
        LevelsField(f, "_Lines that go in the files", _p.LogLevels, v => _p.LogLevels = v);
        Check(f, "What the netwo_rk itself says too", _p.LogsNetworks, v => _p.LogsNetworks = v);
        Check(f, "Keep _colors and other formatting", _p.LogsFormatting, v => _p.LogsFormatting = v);
        Check(f, "_Mark where a log opens, closes and starts a new day", _p.LogsMarks, v => _p.LogsMarks = v);
        return f;
    }

    private Form Files()
    {
        var f = new Form();
        var folder = f.AddText("_Folder for received files, or empty for Downloads", _p.FileFolder);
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
        f.Add("_Keyboard shortcuts", _keyList);
        _keyList.Chosen += _ => ChangeKeys();
        var buttons = new StackPanel { Orientation = Orientation.Horizontal };
        var change = MakeButton("_Change shortcut…", ChangeKeys);
        change.Margin = new Thickness(0);
        buttons.Children.Add(change);
        buttons.Children.Add(MakeButton("_Remove shortcut", () => SetKeys("")));
        buttons.Children.Add(MakeButton("Reset to _default", () => SetKeys(null)));
        f.Children.Add(buttons);
        FillKeys(0);
        _apply.Add(() => _p.Keys = _keys);
        return f;
    }

    private void FillKeys(int selected)
    {
        var map = new KeyMap(_actions, _keys);
        _keyList.ItemsSource = _actions.Select(a => new KeyEntry(a, map.KeysOf(a)?.ToString() ?? "no shortcut")).ToList();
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
            if (MessageBox.Show(this, $"{keys} is the shortcut for {other.Name}. Use it for {entry.Action.Name} instead?", "Keyboard shortcuts",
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

        if (_logFiles!.SelectedIndex == (int)LogFiles.Pattern && !IsGood(_logPattern!, LogStyle.WhyNotPattern(_logPattern!.Text.Trim())))
        {
            return;
        }

        if (!IsGood(_logTime!, LogStyle.WhyNotTime(_logTime!.Text.Trim())))
        {
            return;
        }

        if (LogStyle.WhyNotPattern(_logPattern!.Text.Trim()) is null)
        {
            _p.LogPattern = _logPattern.Text.Trim();
        }

        _p.LogTime = _logTime.Text.Trim();
        _apply.ForEach(a => a());
        DialogResult = true;
    }

    /// <summary>Says what is wrong with a field, if anything is, and goes to it.</summary>
    private bool IsGood(TextBox field, string? problem)
    {
        if (problem is null)
        {
            return true;
        }

        _pages.GoTo(field);
        MessageBox.Show(this, problem + ".", "Settings", MessageBoxButton.OK, MessageBoxImage.Warning);
        field.Focus();
        field.SelectAll();
        return false;
    }

    internal static List<string> Lines(string text) =>
        [.. text.Split((char[])['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)];

    private sealed record KeyEntry(AppAction Action, string Keys)
    {
        public override string ToString() => $"{Action.Name}: {Keys}";
    }
}

/// <summary>How many sounds are too many. Changes go into the settings that are being edited.</summary>
internal sealed class FloodWindow : Dialog
{
    private readonly List<Action> _apply = [];
    private readonly List<(TextBox Text, string Name, int Least, int Most, Action<int> Keep)> _numbers = [];

    internal FloodWindow(Window owner, Preferences p)
        : base(owner, "Flood settings")
    {
        var f = new Form();
        void Check(string label, bool value, Action<bool> keep)
        {
            var box = f.AddCheck(label, value);
            _apply.Add(() => keep(box.IsChecked == true));
        }

        void Number(string label, int value, int least, int most, Action<int> keep) => _numbers.Add((
            f.AddText(label, value.ToString(CultureInfo.CurrentCulture)), label.Replace("_", "", StringComparison.Ordinal), least, most, keep));

        Number("_Milliseconds between sounds", p.SoundGap, 0, 5000, v => p.SoundGap = v);
        Number("Milliseconds between mentions and _private messages", p.AlertGap, 0, 5000, v => p.AlertGap = v);
        Check("_Always play important ones, such as being kicked or a failed login", p.AlwaysPlaysImportant, v => p.AlwaysPlaysImportant = v);
        Check("Go _quiet when many mentions and private messages come at once", p.QuietsFloods, v => p.QuietsFloods = v);
        Number("_How many before going quiet", p.FloodCount, 1, 100, v => p.FloodCount = v);
        Number("Counted within how many _seconds", p.FloodSeconds, 1, 600, v => p.FloodSeconds = v);
        Number("Seconds without any before sounds come _back", p.FloodLull, 1, 600, v => p.FloodLull = v);
        var missed = f.AddChoice("Mentions and private messages you miss_ed", ["One sound for all of them", "No sound", "A sound for each"], (int)p.CatchUpSound);
        _apply.Add(() => p.CatchUpSound = (CatchUpSound)Math.Max(0, missed.SelectedIndex));
        Number("Minutes old before one c_ounts as missed", p.MissedMinutes, 1, 60, v => p.MissedMinutes = v);
        Fill(f, MakeButton("OK", Accept, isDefault: true), MakeButton("Cancel", () => { }, isCancel: true));
        Loaded += (_, _) => _numbers[0].Text.Focus();
    }

    public static void For(Window owner, Preferences preferences) => new FloodWindow(owner, preferences).ShowDialog();

    public static void Copy(Preferences from, Preferences to)
    {
        (to.SoundGap, to.AlertGap, to.AlwaysPlaysImportant) = (from.SoundGap, from.AlertGap, from.AlwaysPlaysImportant);
        (to.QuietsFloods, to.FloodCount, to.FloodSeconds, to.FloodLull) = (from.QuietsFloods, from.FloodCount, from.FloodSeconds, from.FloodLull);
        (to.CatchUpSound, to.MissedMinutes) = (from.CatchUpSound, from.MissedMinutes);
    }

    private void Accept()
    {
        var values = new List<Action>();
        foreach (var (text, name, least, most, keep) in _numbers)
        {
            if (!int.TryParse(text.Text, NumberStyles.Integer, CultureInfo.CurrentCulture, out var number) || number < least || number > most)
            {
                MessageBox.Show(this, $"{name}: a number from {least} to {most}.", Title, MessageBoxButton.OK, MessageBoxImage.Warning);
                text.Focus();
                text.SelectAll();
                return;
            }

            values.Add(() => keep(number));
        }

        values.ForEach(v => v());
        _apply.ForEach(a => a());
        DialogResult = true;
    }
}

/// <summary>Waits for new keys to be pressed.</summary>
internal sealed class KeysWindow : Dialog
{
    private KeyChord? _keys;

    private KeysWindow(Window owner, string what)
        : base(owner, $"Shortcut for {what}")
    {
        var text = new Label { Content = "Press the new shortcut, or Escape to cancel", Focusable = true, Padding = new Thickness(16) };
        AutomationProperties.SetName(text, "Press the new shortcut, or Escape to cancel");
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
