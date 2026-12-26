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

    public SettingsWindow(Window owner, Preferences preferences, IReadOnlyList<AppAction> actions)
        : base(owner, "Settings")
    {
        _p = preferences;
        _actions = actions;
        _keys = new Dictionary<string, string>(preferences.Keys);
        var tabs = new TabControl { MinWidth = 540 };
        tabs.Items.Add(Speech().AsTab("Speech"));
        tabs.Items.Add(Messages().AsTab("Messages"));
        tabs.Items.Add(Look().AsTab("Appearance"));
        tabs.Items.Add(Alerts().AsTab("Alerts"));
        tabs.Items.Add(Writing().AsTab("Writing"));
        tabs.Items.Add(History().AsTab("History"));
        tabs.Items.Add(KeysPage().AsTab("Keys"));
        Fill(tabs, MakeButton("OK", Accept, isDefault: true), MakeButton("Cancel", () => { }, isCancel: true));
        Loaded += (_, _) => ((TabItem)tabs.Items[0]!).Focus();
    }

    private void Check(Form form, string label, bool value, Action<bool> keep)
    {
        var box = form.AddCheck(label, value);
        _apply.Add(() => keep(box.IsChecked == true));
    }

    private void Choice(Form form, string label, string[] choices, int value, Action<int> keep)
    {
        var box = form.AddChoice(label, choices, value);
        _apply.Add(() => keep(box.SelectedIndex));
    }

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
        Check(f, "People _joining and leaving", _p.SpeaksJoins, v => _p.SpeaksJoins = v);
        Check(f, "Topics and mo_des", _p.SpeaksChannelChanges, v => _p.SpeaksChannelChanges = v);
        Check(f, "Connecting and _losing the connection", _p.SpeaksConnection, v => _p.SpeaksConnection = v);
        Check(f, "F_riends coming and going", _p.SpeaksFriends, v => _p.SpeaksFriends = v);
        Check(f, "Someone starting to _type", _p.SpeaksTyping, v => _p.SpeaksTyping = v);
        return f;
    }

    private Form Messages()
    {
        var f = new Form();
        Choice(f, "_Order of a spoken message", ["Nick first", "Text first"], _p.TextComesFirst ? 1 : 0, v => _p.TextComesFirst = v == 1);
        string[] places = ["Not at all", "Before the message", "After the message"];
        Choice(f, "Speak the _time", places, (int)_p.SpokenTime, v => _p.SpokenTime = (TimePlace)v);
        Choice(f, "Sho_w the time", places, (int)_p.ShownTime, v => _p.ShownTime = (TimePlace)v);
        Check(f, "Time has _seconds", _p.TimeHasSeconds, v => _p.TimeHasSeconds = v);
        Check(f, "Show people _joining and leaving", _p.ShowsJoins, v => _p.ShowsJoins = v);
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
        Check(f, "_Sounds", _p.PlaysSounds, v => _p.PlaysSounds = v);
        int[] volumes = [10, 20, 30, 40, 50, 60, 70, 80, 90, 100];
        var volume = Math.Max(0, Array.IndexOf(volumes, volumes.MinBy(v => Math.Abs(v - _p.SoundVolume))));
        Choice(f, "_Volume", [.. volumes.Select(v => (v / 100.0).ToString("P0", CultureInfo.CurrentCulture))], volume, v => _p.SoundVolume = volumes[Math.Max(0, v)]);
        Check(f, "Sound for _mentions", _p.SoundsForMentions, v => _p.SoundsForMentions = v);
        Check(f, "Sound for _private messages", _p.SoundsForPrivateMessages, v => _p.SoundsForPrivateMessages = v);
        Check(f, "Sound for _other messages", _p.SoundsForMessages, v => _p.SoundsForMessages = v);
        Check(f, "Sound for _connecting and problems", _p.SoundsForConnection, v => _p.SoundsForConnection = v);
        Check(f, "Windows _notifications", _p.ShowsNotifications, v => _p.ShowsNotifications = v);
        Check(f, "_Flash the taskbar button", _p.FlashesTaskbar, v => _p.FlashesTaskbar = v);
        Check(f, "_Keep running in the notification area when the window is closed", _p.KeepsRunning, v => _p.KeepsRunning = v);
        return f;
    }

    private Form Writing()
    {
        var f = new Form();
        Check(f, "_Tab finishes nicks, channels and commands", _p.TabCompletes, v => _p.TabCompletes = v);
        Check(f, "Check _spelling", _p.ChecksSpelling, v => _p.ChecksSpelling = v);
        Check(f, "Tell others when you are t_yping", _p.SendsTyping, v => _p.SendsTyping = v);
        Check(f, "Tell others which _program you use, when they ask", _p.AnswersVersion, v => _p.AnswersVersion = v);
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
        Choice(f, "_For how long", ["Always", "A week", "A month", "Three months", "A year"], at, v => _p.HistoryDays = days[Math.Max(0, v)]);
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
        _apply.ForEach(a => a());
        DialogResult = true;
    }

    private static List<string> Lines(string text) =>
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
