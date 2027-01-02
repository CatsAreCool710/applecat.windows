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
using AppleCat.Core.Extensions;
using AppleCat.Irc.Net;

namespace AppleCat;

/// <summary>Everything the user can choose. Nothing changes until OK.</summary>
internal sealed partial class SettingsWindow : Dialog
{
    private readonly List<Action> _apply = [];
    private readonly List<Action> _applyLast = [];
    private readonly Preferences _p;
    private readonly HistoryLimits _keeping;
    private readonly Button _ok;
    private readonly Button _reset;
    private ComboBox? _history;
    private int[] _days = [];
    private TextBox? _eventDays;
    private TextBox? _megabytes;
    private TextBox? _logDays;
    private bool _closed;
    private readonly IReadOnlyList<AppAction> _actions;
    private readonly IReadOnlyList<(string Title, string[] Ids)> _menus;
    private readonly ShortcutEdits _keys;
    private readonly RowList _keyList = new("Keyboard shortcuts") { Height = 320 };

    private readonly RowList _soundList = new("Sounds") { Height = 260 };
    private readonly SoundChoice _sounds;
    private readonly Dictionary<SoundEvent, string> _files;
    private readonly Action<SoundEvent, IReadOnlyDictionary<SoundEvent, string>, int> _play;
    private readonly List<(TextBox Text, Levels Before, Action<Levels> Keep)> _levels = [];
    private readonly List<(TextBox Text, string Name, int Least, int Most, int Before, Action<int> Keep)> _numbers = [];
    private readonly Pages _pages = new("Categories");

    /// <summary>The page that is shown.</summary>
    internal string Page => _pages.Title;

    /// <summary>Every field that can be changed, on all pages.</summary>
    internal IEnumerable<FoundField> Fields => _pages.Fields();

    /// <summary>The pages after the first are there too.</summary>
    internal int Unmade => _pages.Unmade;

    internal void Need(string page, string tab) => _pages.Need(page, tab);
    private readonly Action<string> _say;
    private readonly ChatApp? _app;
    private readonly List<(TextBox Field, Func<string, string?> WhyNot)> _checks = [];
    private int[] _volumes = [];
    private ComboBox? _volume;

    public SettingsWindow(
        Window owner, Preferences preferences, IReadOnlyList<AppAction> actions, Action<SoundEvent, IReadOnlyDictionary<SoundEvent, string>, int> play,
        Action<string>? say = null, string dataFolder = "", IEnumerable<Extension>? extensions = null, ChatApp? app = null, IReadOnlyList<(string Title, string[] Ids)>? menus = null)
        : base(owner, "Settings", canResize: true)
    {
        _say = say ?? (static _ => { });
        _app = app;
        Size(800, 600);
        _play = play;
        _sounds = new(preferences);
        _files = new(preferences.SoundFiles);
        _p = preferences;
        _lineHeights = Including([100, 115, 125, 150, 175, 200, 250], _p.LineHeight);
        _keeping = HistoryLimits.Of(preferences);
        Closed += (_, _) => _closed = true;
        _folder = dataFolder;
        _theme = preferences.SoundTheme;
        _actions = actions;
        _menus = menus ?? [];
        _keys = new(actions, preferences);
        _pages.AddLater("General", ("Starting and closing", Program), ("Scrolling and mouse", Scrolling), ("Running programs", Programs), ("Updates", Updates));
        _pages.AddLater("Accessibility", ("Vision", Vision), ("Hearing", Hearing));
        _pages.AddLater("Appearance", ("Window", Look), ("Lists and bars", Arrangement), ("Nick list", NickList), ("Colors", () => WithPreview(ColorsPage)));
        _pages.AddLater("Speech", ("What is spoken", Speech), ("How it is spoken", Spoken), ("In the background", InBackground), ("Summaries", Summaries), ("Fallback voice", Voice));
        _pages.AddLater("Sounds", ("When sounds play", SoundsPage), ("Flood protection", Floods), ("Events", SoundEvents), ("People", SoundsOfPeople), ("Profiles and themes", Profiles));
        _pages.AddLater("Notifications", ("Windows notifications", Notifications), ("Friends", Friends), ("Do not disturb", Quiet));
        _pages.AddLater("Connection", ("Connecting", Connecting), ("Reconnecting", Reconnecting), ("Bouncers", Bouncers), ("Proxy", Proxy));
        _pages.AddLater("Defaults", ("Nick and modes", NickAndModes), ("Default messages", DefaultMessages));
        _pages.AddLater("Away", ("Going away", GoingAway), ("Answers", AwayAnswers));
        _pages.AddLater("Messages", ("Layout", () => WithPreview(List)), ("Text", () => WithPreview(TextPage)), ("Timestamps", Times), ("Highlights and filters", Filters), ("Reading and copying", Copies));
        _pages.AddLater("Buffers", ("Private chats", Chats), ("Where messages go", Routes), ("Opening and closing", OpeningAndClosing));
        _pages.AddLater("Channels", ("Joining", Joining), ("Who joins and leaves", Traffic), ("What channels show", Places), ("For ops", Ops));
        _pages.AddLater("Writing", ("Typing", Typing), ("Suggestions", Suggestions), ("Long pastes", Pastes), ("Spelling", Spelling));
        _pages.AddLater("File transfers", ("DCC", Files), ("Uploads", UploadPage));
        _pages.AddLater("History and logs", ("History", History), ("Text logs", Logs));
        _pages.AddLater("Privacy and security", ("Links", LinkGuarding), ("Spam and floods", Spam), ("Encryption", Encryption), ("Privacy", Private));
        _pages.AddLater("Keyboard shortcuts", ("Shortcuts", KeysPage), ("Number keys", NumberPage));
        _pages.AddLater("Aliases", ("", Aliases));
        foreach (var extension in extensions?.Where(e => e.OwnSettings.Count > 0) ?? [])
        {
            AddPage(extension);
        }

        var find = MakeButton("Find a setting…", FindSetting);
        AutomationProperties.SetAcceleratorKey(find, "Ctrl+F");
        find.ToolTip = "Ctrl+F";
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.F && e.KeyboardDevice.Modifiers == ModifierKeys.Control)
            {
                e.Handled = true;
                FindSetting();
            }
        };
        _ok = MakeButton("OK", () => Save(null), isDefault: true);
        _reset = MakeButton("Reset settings…", ResetSection);
        List<Button> buttons = _app is null ? [find] : [find, _reset];
        Fill(_pages, [.. buttons, _ok, MakeButton("Cancel", () => { }, isCancel: true)]);
        Loaded += (_, _) => _pages.FocusName();
    }

    /// <summary>What the user wanted put back. The window is closed for it, as its fields have what was there before.</summary>
    internal string? SectionToReset { get; private set; }

    /// <summary>What a section is called here, and what it is about.</summary>
    internal static string NameOf(string section)
    {
        var name = section.Replace('_', ' ');
        return char.ToUpper(name[0], CultureInfo.CurrentCulture) + name[1..] + (SettingSections.AboutOf(section) is { Length: > 0 } about ? $": {about}" : "");
    }

    private void ResetSection()
    {
        var changed = SettingSections.Changed(_app!);
        if (changed.Count == 0)
        {
            MessageBox.Show(this, "All settings are as AppleCat came.", "Reset settings", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (PickWindow.For(this, "Reset settings", "_Sections with changes", [.. changed.Select(NameOf)]) is { } picked
            && ChoiceWindow.Agrees(this, $"Put back everything in \"{NameOf(changed[picked])}\"? What you changed in other sections is saved.", "Reset settings", "_Reset section"))
        {
            Save(changed[picked]);
        }
    }

    // ---- Those of scripts and plugins, which look like all the others.

    private void FindSetting()
    {
        if (FindSettingWindow.For(this, _pages.MakeNext, () => [.. _pages.Fields()], _say) is { } found)
        {
            _pages.GoTo(found.Field);
            if (found.Field is RowList list)
            {
                list.FocusRow();
            }
            else
            {
                found.Field.Focus();
            }
        }
    }

    /// <summary>Its own are what its texts are about. Those of AppleCat work too, and are listed when it has none.</summary>
    internal static void AddVariablesOf(Extension extension, Form form) =>
        form.AddVariables(extension.Variables is { Count: > 0 } own ? own : extension.App.AllVariables, hasPlace: true);

    private void AddPage(Extension extension)
    {
        Form Make(IGrouping<string, ExtensionSetting> tab)
        {
            var form = new Form();
            HashSet<char> letters = tab.Any(s => s.HasVariables) ? ['R'] : [];
            foreach (var setting in tab)
            {
                AddSetting(form, extension, setting, letters);
            }

            if (tab.Any(s => s.HasVariables))
            {
                AddVariablesOf(extension, form);
            }

            foreach (var key in extension.Keys.Where(k => tab.Contains(k.Setting)))
            {
                // It is kept at once, whatever happens to the rest of the window.
                var enter = MakeButton($"Sign in to {key.About.Service}…", () => _ = key.SignInAsync());
                enter.HorizontalAlignment = HorizontalAlignment.Left;
                form.Children.Add(enter);
            }

            return form;
        }

        var tabs = extension.OwnSettings.GroupBy(s => s.Tab).ToList();
        _pages.AddLater(extension.Title, [.. tabs.Select(t => (tabs.Count == 1 ? "" : t.Key.Length > 0 ? t.Key : "Settings", (Func<Form>)(() => Make(t))))]);
    }

    private void AddSetting(Form form, Extension extension, ExtensionSetting setting, HashSet<char> letters) =>
        AddSetting(form, extension.App, setting, letters, extension.Read(setting), t => extension.WhyNot(setting, t), v => extension.Change(setting, v), _apply, _checks, extension.VariableSpace);

    /// <summary>The field of one setting, for the page of its extension, for those of a conversation, or to ask for it.</summary>
    /// <param name="space">Whose variables have short names in its text, such as $os for $sysinfo.os.</param>
    internal static void AddSetting(
        Form form, ChatApp app, ExtensionSetting setting, HashSet<char> letters, string value, Func<string, string?> whyNot, Action<string> change,
        List<Action> apply, List<(TextBox Field, Func<string, string?> WhyNot)> checks, string? space = null)
    {
        var presets = setting.Presets.IsEmpty ? null : form.AddChoice(WithLetter(setting.Label + ": preset", letters), setting.Presets.Select(p => p.Name).Append("Custom"), 0);
        var label = WithLetter(setting.Label, letters);

        // One that wasn't touched here stays as it is, also when a command changed it meanwhile.
        void Keep(string now)
        {
            if (now != value)
            {
                change(now);
            }
        }

        switch (setting.Kind)
        {
            case ExtensionSettingKind.Switch:
                var isOn = form.AddCheck(label, value == "on");
                apply.Add(() => Keep(isOn.IsChecked == true ? "on" : "off"));
                break;
            case ExtensionSettingKind.Choice:
                var names = setting.ChoiceLabels.Length == setting.Choices.Length ? setting.ChoiceLabels : setting.Choices;
                var choice = form.AddChoice(label, names, setting.Choices.IndexOf(value));
                apply.Add(() => Keep(choice.SelectedIndex < 0 ? value : setting.Choices[choice.SelectedIndex]));
                break;
            case ExtensionSettingKind.Secret:
                var secret = form.AddPassword(label, value);
                apply.Add(() => Keep(secret.Password));
                break;
            default:
                var box = form.AddText(label, value, setting.Kind == ExtensionSettingKind.Lines);
                checks.Add((box, whyNot));
                apply.Add(() => Keep(box.Text.Trim()));
                if (setting.HasVariables)
                {
                    AddExample(form, app, box, space);
                }

                if (presets is not null)
                {
                    LinkPresets(presets, setting, box);
                }

                break;
        }
    }

    /// <summary>
    /// Choosing a preset puts its text in the box, and the choice follows what is typed there. Custom
    /// brings back the user's own text, so that looking through the presets doesn't lose it.
    /// </summary>
    internal static void LinkPresets(ComboBox presets, ExtensionSetting setting, TextBox box)
    {
        int Now() => setting.Presets.Select(p => p.Value).ToList().IndexOf(box.Text.Trim()) is >= 0 and var at ? at : setting.Presets.Length;
        presets.SelectedIndex = Now();
        var own = presets.SelectedIndex == setting.Presets.Length ? box.Text : null;
        presets.SelectionChanged += (_, _) =>
        {
            if (presets.SelectedIndex >= 0 && presets.SelectedIndex < setting.Presets.Length)
            {
                box.Text = setting.Presets[presets.SelectedIndex].Value;
            }
            else if (presets.SelectedIndex == setting.Presets.Length && own is not null && box.Text != own)
            {
                box.Text = own;
            }
        };
        box.TextChanged += (_, _) =>
        {
            var now = Now();
            if (now == setting.Presets.Length)
            {
                own = box.Text;
            }

            presets.SelectedIndex = now;
        };
    }

    /// <summary>Shows what a text with variables comes to in the conversation that is open.</summary>
    private static void AddExample(Form form, ChatApp app, TextBox box, string? space)
    {
        var example = form.AddText("Example", "");
        example.IsReadOnly = true;
        void Fill()
        {
            if ((app.Current ?? app.Networks.FirstOrDefault()?.Server) is { } here)
            {
                var (text, isAction) = Variables.Compose(box.Text, here.Network, here, space);
                example.Text = isAction ? $"{here.Network.Nick} {text}" : text;
            }
        }

        // Not at each letter, because some variables take a moment to find out.
        var wait = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        wait.Tick += (_, _) =>
        {
            wait.Stop();
            Fill();
        };
        box.TextChanged += (_, _) =>
        {
            wait.Stop();
            wait.Start();
        };
        box.Unloaded += (_, _) => wait.Stop();
        Fill();
    }

    /// <summary>Gives a label the first letter that no other on the page has, for use with Alt.</summary>
    internal static string WithLetter(string label, HashSet<char> taken)
    {
        for (var i = 0; i < label.Length; i++)
        {
            if (char.IsAsciiLetter(label[i]) && taken.Add(char.ToUpperInvariant(label[i])))
            {
                return $"{label[..i].Replace("_", "__", StringComparison.Ordinal)}_{label[i..].Replace("_", "__", StringComparison.Ordinal)}";
            }
        }

        return label.Replace("_", "__", StringComparison.Ordinal);
    }

    // ---- What the preview shows at once. It has preferences of its own until OK.

    private readonly List<Action<Preferences>> _looks = [];
    private readonly MessageList _preview = NewPreview();

    /// <summary>The same on the tab about the text, as one can't be in two places.</summary>
    private readonly MessageList _textPreview = NewPreview();

    private static MessageList NewPreview() => new() { Height = 220, IsHitTestVisible = false, Focusable = false, IsTabStop = false };

    private static void AddPreview(Form form, MessageList preview)
    {
        KeyboardNavigation.SetTabNavigation(preview, KeyboardNavigationMode.None);
        AutomationProperties.SetName(preview, "Preview");
        form.Children.Add(preview);
    }

    /// <summary>What was chosen up to now about how things look. It isn't in use before OK.</summary>
    private Preferences ChosenLook()
    {
        var preferences = new Settings { Preferences = _p }.Copy().Preferences;
        _looks.ForEach(l => l(preferences));
        return preferences;
    }

    private Form WithPreview(Func<Form> make)
    {
        var form = make();
        ShowPreview();
        return form;
    }

    private void ShowPreview()
    {
        // Neither the message list nor the colors were looked at yet.
        var shown = new[] { _preview, _textPreview }.Where(p => p.Parent is not null).ToList();
        if (shown.Count == 0 && _shownWithPreview is null)
        {
            return;
        }

        var preferences = ChosenLook();
        _shownWithPreview?.Invoke(preferences);
        foreach (var preview in shown)
        {
            preview.Preferences = preferences;
            Theme.PaintPreview(preview.Resources, preferences);
            preview.ItemsSource = SampleLines.For(preferences);
            Backdrops.Show(preview);
        }
    }

    /// <summary>Shows the same on the page with the colors.</summary>
    private Action<Preferences>? _shownWithPreview;

    // A command can change a setting while the window is open. Save only what changed here.
    private void IfChanged<T>(Func<T> read, Action<T> keep)
    {
        var before = read();
        _apply.Add(() =>
        {
            var now = read();
            if (!EqualityComparer<T>.Default.Equals(before, now))
            {
                keep(now);
            }
        });
    }

    private void Keep<T>(Func<T> read, Action<Preferences, T> look)
    {
        _looks.Add(p => look(p, read()));
        IfChanged(read, now => look(_p, now));
    }

    private ComboBox Pick(Form form, string label, string[] choices, int value, Action<Preferences, int> keep)
    {
        var box = form.AddChoice(label, choices, value);
        Keep(() => Math.Max(0, box.SelectedIndex), keep);
        box.SelectionChanged += (_, _) => ShowPreview();
        return box;
    }

    private void Tick(Form form, string label, bool value, Action<Preferences, bool> keep)
    {
        var box = form.AddCheck(label, value);
        Keep(() => box.IsChecked == true, keep);

        // Not Click, which doesn't come when a screen reader or voice control changes the box.
        box.Checked += (_, _) => ShowPreview();
        box.Unchecked += (_, _) => ShowPreview();
    }

    private static int[] Including(int[] choices, int value) => choices.Contains(value) ? choices : [.. choices.Append(value).Order()];

    private ComboBox Percent(Form form, string label, int[] choices, int value, Action<Preferences, int> keep)
    {
        var sizes = Including(choices, value);
        return Pick(form, label, [.. sizes.Select(Percentage)], Array.IndexOf(sizes, value), (p, v) => keep(p, sizes[v]));
    }

    private CheckBox Check(Form form, string label, bool value, Action<bool> keep)
    {
        var box = form.AddCheck(label, value);
        IfChanged(() => box.IsChecked == true, keep);
        return box;
    }

    /// <summary>Turns off everything that was added to a page after a check box, while that isn't checked.</summary>
    private static void Rest(Form form, CheckBox box)
    {
        var rest = form.Children.Cast<UIElement>().Skip(form.Children.IndexOf(box) + 1).ToList();
        void Update() => rest.ForEach(r => r.IsEnabled = box.IsChecked == true);
        box.Checked += (_, _) => Update();
        box.Unchecked += (_, _) => Update();
        Update();
    }

    private ComboBox Choice(Form form, string label, string[] choices, int value, Action<int> keep)
    {
        var box = form.AddChoice(label, choices, value);
        IfChanged(() => box.SelectedIndex, keep);
        return box;
    }

    /// <summary>A number to pick. One that was set with a command and isn't in the list is put in it, so that OK leaves it alone.</summary>
    private ComboBox Amount(Form form, string label, int[] values, Func<int, string> name, int value, Action<int> keep, out int[] all)
    {
        int[] listed = values.Contains(value) ? values : [.. values.Append(value).Order()];
        all = listed;
        return Choice(form, label, [.. listed.Select(name)], Array.IndexOf(listed, value), v => keep(listed[Math.Max(0, v)]));
    }

    /// <summary>A text that isn't taken when something is wrong with it. OK then says what.</summary>
    private TextBox Text(Form form, string label, string value, Action<string> keep, Func<string, string?>? whyNot = null)
    {
        var box = form.AddText(label, value);
        if (whyNot is not null)
        {
            _checks.Add((box, whyNot));
        }

        IfChanged(() => box.Text.Trim(), keep);
        return box;
    }

    private void Folder(Form form, string label, string value, Action<string> keep)
    {
        var box = Text(form, label, value, keep, static t => t.Length > 0 && !Path.IsPathFullyQualified(t) ? "Type the whole path of a folder" : null);
        var browse = MakeButton("Browse…", () =>
        {
            var picker = new Microsoft.Win32.OpenFolderDialog { Title = label.Replace("_", "", StringComparison.Ordinal) };
            if (picker.Ask(this))
            {
                box.Text = picker.FolderName;
            }
        });
        browse.HorizontalAlignment = HorizontalAlignment.Left;
        browse.Margin = new Thickness(0, 0, 0, 8);
        AutomationProperties.SetName(browse, "Browse for " + label.Replace("_", "", StringComparison.Ordinal).Split(" (")[0].ToLowerInvariant());
        form.Children.Add(browse);
    }

    private static void Heading(Form form, string text)
    {
        var heading = new TextBlock { Text = text, FontSize = 16, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 12, 0, 6) };
        AutomationProperties.SetHeadingLevel(heading, AutomationHeadingLevel.Level2);
        form.Children.Add(heading);
    }

    private void LevelsField(Form form, string label, Levels value, Action<Levels> keep) =>
        _levels.Add((LevelsWindow.AddField(this, form, label, value), value, keep));

    private TextBox Number(Form form, string label, int value, int least, int most, Action<int> keep)
    {
        var box = form.AddText(label, value.ToString(CultureInfo.CurrentCulture));
        _numbers.Add((box, label.Replace("_", "", StringComparison.Ordinal), least, most, value, keep));
        return box;
    }

    /// <summary>Links were turned on, though Windows may still give them to another program.</summary>
    public bool WantsLinks { get; private set; }

    /// <summary>Something that Windows remembers, and not our settings. It is only touched when it was changed.</summary>
    private void InWindows(Form form, string label, bool value, Action<bool> keep)
    {
        var box = form.AddCheck(label, value);
        _apply.Add(() =>
        {
            if ((box.IsChecked == true) != value && Registration.Try(() => keep(!value)) is { } problem)
            {
                MessageBox.Show(this, problem, Title, MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        });
    }

    /// <summary>What a kind of internet address is called, in the order of <see cref="AddressKind"/>. A network's settings have them too.</summary>
    internal static readonly string[] AddressKinds = ["Automatic, whichever answers first", "IPv4 only", "IPv6 only", "Prefer IPv4", "Prefer IPv6"];

    /// <summary>The same for <see cref="RejoinKind"/>.</summary>
    internal static readonly string[] RejoinKinds = ["All that you were in", "Only those that are joined on connecting", "None"];

    private Form Connecting()
    {
        var f = new Form();
        f.AddNote("These are for all networks. A network can have its own, under Connection in its settings.");
        Check(f, "_Connect at startup to networks with auto-connect on", _p.ConnectsAtStart, v => _p.ConnectsAtStart = v);
        Choice(f, "_IP version", AddressKinds, (int)_p.AddressKind, v => _p.AddressKind = (AddressKind)v);
        Check(f, "_Go over to IPv4 when a connection over IPv6 broke, until AppleCat is closed", _p.FallsBackToIPv4, v => _p.FallsBackToIPv4 = v);
        f.AddNote("Some routers make a computer lose its IPv6 address every few minutes, and the connection with it. AppleCat then connects over IPv4 where the server has that.");
        Text(f, "_Local address to connect from (blank for any)", _p.LocalAddress, v => _p.LocalAddress = v,
            static t => t.Length > 0 && !System.Net.IPAddress.TryParse(t, out _) ? "Type one of this computer's IP addresses, or nothing for any" : null);
        Number(f, "_Seconds that a server has to take the connection", _p.ConnectTimeout, 5, 300, v => _p.ConnectTimeout = v);
        Number(f, "_Milliseconds between lines when many are sent (0 for no wait)", _p.SendDelay, 0, 60_000, v => _p.SendDelay = v);
        Number(f, "Lines sent at _once before the wait begins", _p.SendAtOnce, 1, 50, v => _p.SendAtOnce = v);
        f.AddNote("Servers disconnect who sends too fast. A bouncer paces lines itself, so nothing waits here with one. A network can have its own numbers, or another speed, under Connection, Advanced in its settings.");
        return f;
    }

    private Form Reconnecting()
    {
        var f = new Form();
        Number(f, "_Seconds before connecting again (each try after waits twice as long)", _p.ReconnectSeconds, 5, 600, v => _p.ReconnectSeconds = v);
        Number(f, "_Most seconds between two tries", _p.LongestReconnectSeconds, 5, 3600, v => _p.LongestReconnectSeconds = v);
        Number(f, "_Give up after this many failed tries (0 to keep trying)", _p.ReconnectTries, 0, 1000, v => _p.ReconnectTries = v);
        Choice(f, "_Channels to join again", RejoinKinds, (int)_p.Rejoins, v => _p.Rejoins = (RejoinKind)v);
        Number(f, "Seconds _between two checks that the server is still there", _p.PingSeconds, 10, 600, v => _p.PingSeconds = v);
        Number(f, "Seconds to wait for _an answer to a connection check", _p.PingTimeout, 5, 600, v => _p.PingTimeout = v);
        return f;
    }

    private Form Bouncers()
    {
        var f = new Form();
        Check(f, "Always _show bouncers in the buffer list", _p.ShowsBouncers, v => _p.ShowsBouncers = v);
        Check(f, "_Add networks that were added to my bouncer elsewhere, without asking", _p.AddsBouncerNetworks, v => _p.AddsBouncerNetworks = v);
        f.AddNote("Otherwise soju or ZNC itself is only in the list while you are at it, or while it can't connect. Ctrl+Shift+B opens its window from anywhere.");
        return f;
    }

    private Form Proxy()
    {
        var f = new Form();
        f.AddNote("For all networks that have none of their own, and for what AppleCat gets from the web.");
        var uses = f.AddCheck("_Use a proxy", _p.UsesProxy);
        IfChanged(() => uses.IsChecked == true, v => _p.UsesProxy = v);
        List<Control> its = [Choice(f, "Proxy _type", ["SOCKS5", "HTTP"], (int)_p.ProxyKind, v => _p.ProxyKind = (ProxyKind)v)];
        its.Add(Text(f, "Proxy a_ddress", _p.ProxyHost, v => _p.ProxyHost = v, t => uses.IsChecked == true && (t.Length == 0 || t.Any(char.IsWhiteSpace)) ? "Type the proxy's address" : null));
        its.Add(Number(f, "Proxy po_rt", _p.ProxyPort, 1, 65535, v => _p.ProxyPort = v));
        its.Add(Text(f, "Proxy user_name", _p.ProxyUser, v => _p.ProxyUser = v));
        var before = _app?.Secrets.Find(Secrets.UsualProxy) ?? "";
        var password = f.AddPassword("Proxy pa_ssword", before);
        its.Add(password);
        _apply.Add(() =>
        {
            if (password.Password != before)
            {
                _app?.KeepProxyPassword(password.Password);
            }
        });
        void Look() => its.ForEach(c => Form.Show(c, uses.IsChecked == true));
        uses.Checked += (_, _) => Look();
        uses.Unchecked += (_, _) => Look();
        Look();
        return f;
    }

    private Form Program()
    {
        var f = new Form();
        var keep = Check(f, "_Keep running in the notification area when closed", _p.KeepsRunning, v => _p.KeepsRunning = v);
        var wanted = WindowsQuiet.WantsIcon(_p);
        var icon = Check(f, "Show an icon in the _notification area", wanted, v =>
        {
            if (!_p.KeepsRunning)
            {
                _ = WindowsQuiet.Tray.Write(_p, v ? "on" : "off");
            }
        });
        keep.Checked += (_, _) =>
        {
            wanted = icon.IsChecked == true;
            icon.IsChecked = true;
            icon.IsEnabled = false;
        };
        keep.Unchecked += (_, _) =>
        {
            icon.IsChecked = wanted;
            icon.IsEnabled = true;
        };
        if (_p.KeepsRunning)
        {
            icon.IsChecked = true;
            icon.IsEnabled = false;
        }

        f.AddNote(WindowsQuiet.NeedsIcon + ".");
        Check(f, "_Ask before exiting while connected", _p.AsksBeforeExit, v => _p.AsksBeforeExit = v);
        Check(f, "Keep the co_mputer awake while connected", _p.KeepsAwake, v => _p.KeepsAwake = v);
        InWindows(f, "Start with W_indows", Registration.Own.StartsWithWindows, Registration.Own.StartWithWindows);
        InWindows(f, "Open irc: _links with AppleCat", Registration.Own.OpensLinks, v =>
        {
            Registration.Own.OpenLinks(v);
            WantsLinks = v;
        });
        InWindows(f, "Open script and plugin _packages (.applecat) with AppleCat", Registration.Own.OpensPackages, Registration.Own.OpenPackages);
        return f;
    }

    private Form Updates()
    {
        var f = new Form();
        string[] often = ["Never", "When AppleCat starts", "Every day", "Every week"];
        Choice(f, "Check for AppleCat _updates", often, (int)_p.UpdateCheck, v => _p.UpdateCheck = (UpdateCheck)v);
        Choice(f, "Update AppleCat _to", ["Stable releases", "Development builds, which may have bugs"], _p.TakesDevBuilds ? 1 : 0, v => _p.TakesDevBuilds = v == 1);
        Choice(f, "Check for script and _plugin updates", often, (int)_p.ExtensionCheck, v => _p.ExtensionCheck = (UpdateCheck)v);
        Check(f, "_Open the update window when there is a new AppleCat", _p.OpensUpdates, v => _p.OpensUpdates = v);
        Check(f, "Show _what's new after an update", _p.ShowsWhatIsNew, v => _p.ShowsWhatIsNew = v);
        f.AddNote("Nothing is downloaded or installed before you say so. Check for updates in the Help menu looks at any time.");
        return f;
    }

    private Form Programs()
    {
        var f = new Form();
        Choice(f, "Run /exec commands _with", ["The Command Prompt", "PowerShell"], (int)_p.ExecShell, v => _p.ExecShell = (ExecShell)Math.Max(0, v));
        Folder(f, "_Folder to run them in (blank for your own)", _p.ExecFolder, v => _p.ExecFolder = v);
        Choice(f, "_Say when an /exec program ends", ["Always", "Only when its code isn't 0", "Never"], (int)_p.ExecEnding, v => _p.ExecEnding = (ExecEnding)Math.Max(0, v));
        Number(f, "Most _lines to show from one /exec program (0 for all)", _p.ExecShown, 0, 100_000, v => _p.ExecShown = v);
        Number(f, "Most lin_es to send from one /exec program (0 for all)", _p.ExecSent, 0, 100_000, v => _p.ExecSent = v);
        f.AddNote("Type /exec and a command in the message box to run it, such as /exec ipconfig. It runs without a question.");
        return f;
    }

    private Form Pastes()
    {
        var f = new Form();
        Number(f, "A text is _long from this many messages on (0 for never)", _p.PasteAsksFrom, 0, 1000, v => _p.PasteAsksFrom = v);
        Choice(f, "_What to do with a long text", ["Ask", "Upload it to the server or your upload site", "Join it into one line", "Send it as it is", "Put it on the paste site"], (int)_p.LongPaste, v => _p.LongPaste = (LongPaste)Math.Max(0, v));
        string[] sites = [.. PasteSite.Known, "Another that runs PrivateBin", "Another", "None"];
        var (privateBin, another) = (sites.Length - 3, sites.Length - 2);
        var isNone = _p.PasteSite is "" or PasteSite.None;
        var at = isNone ? sites.Length - 1 : Array.FindIndex(sites, s => s.Equals(_p.PasteSite, StringComparison.OrdinalIgnoreCase)) is >= 0 and var known ? known
            : PasteSite.OwnPrivateBin(_p.PasteSite) is not null ? privateBin : another;
        var site = f.AddChoice("_Paste site", sites, at);
        var own = f.AddText("_Address of another site, which starts with https://", PasteSite.OwnPrivateBin(_p.PasteSite) ?? (at == another ? _p.PasteSite : ""));
        bool IsOwn() => site.SelectedIndex == privateBin || site.SelectedIndex == another;
        string Typed(string address) => site.SelectedIndex == privateBin ? $"{PasteSite.PrivateBinWord} {address.Trim()}" : address.Trim();
        _checks.Add((own, t => !IsOwn() ? null : t.Trim().Length == 0 ? "Type an address that starts with https://" : PasteSite.WhyNot(Typed(t))));
        IfChanged(() => IsOwn() ? Typed(own.Text) : site.SelectedIndex == sites.Length - 1 ? PasteSite.None : sites[site.SelectedIndex], v => _p.PasteSite = v);
        var field = Text(f, "What that site calls the text in its _form (blank when it takes the text as it is)", _p.PasteField, v => _p.PasteField = v);
        var keyBefore = _app?.Secrets.Find(Secrets.PasteKey) ?? "";
        var key = f.AddPassword($"Your API _key from {PasteSite.WithKey}", keyBefore);
        _apply.Add(() =>
        {
            if (key.Password.Trim() != keyBefore)
            {
                _app?.Secrets.Keep(Secrets.PasteKey, key.Password.Trim());
            }
        });
        void Changed()
        {
            own.IsEnabled = IsOwn();
            field.IsEnabled = site.SelectedIndex == another;
            Form.Show(key, sites[Math.Max(0, site.SelectedIndex)] == PasteSite.WithKey);
        }

        site.SelectionChanged += (_, _) => Changed();
        Changed();
        Number(f, "Have the site _delete it after this many days", _p.PasteDays, 1, 365, v => _p.PasteDays = v);
        Text(f, "_End of a message that goes on in the next one, such as ...", _p.SplitLineEnd, v => _p.SplitLineEnd = v, Options.WhyNotMark);
        Text(f, "Sta_rt of a message that continues the last one", _p.SplitLineStart, v => _p.SplitLineStart = v, Options.WhyNotMark);
        Check(f, "Ask before a pasted _command runs", _p.AsksAboutPastedCommands, v => _p.AsksAboutPastedCommands = v);
        f.AddNote("Anyone who has the link can read what is on a paste site. The site sees your address, or that of your proxy. Sites that run PrivateBin get the text encrypted, and the key is only in the link. Sites that have only certain times take the next longer one, and paste.rs decides itself.");
        return f;
    }

    private Form Typing()
    {
        var f = new Form();
        Choice(f, "Send _messages with", ["Enter", "Ctrl+Enter, and Enter starts a new line"], _p.SendsOnEnter ? 0 : 1, v => _p.SendsOnEnter = v <= 0);
        Text(f, "Commands begin with (the / al_ways works)", _p.CommandMarks, v => _p.CommandMarks = v.Length == 0 ? "/" : v,
            static t => Options.Find(Options.Program, "cmdchars")[0].Write(new Preferences(), t));
        Check(f, "/help and a name op_ens a window", _p.HelpOpensWindow, v => _p.HelpOpensWindow = v);
        Check(f, "Turn names such as :_heart: into emoji", _p.WritesEmoji, v => _p.WritesEmoji = v);
        Choice(f, "Emoji s_kin tone", [.. Enum.GetValues<SkinTone>().Select(t => t == SkinTone.None ? "None" : $"{SkinTones.NameOf(t)} {SkinTones.Apply("\U0001F44B", t)}")], (int)_p.SkinTone, v => _p.SkinTone = (SkinTone)Math.Max(0, v));
        Check(f, "Start _replies with the nick they are for", _p.NamesInReplies, v => _p.NamesInReplies = v);
        Check(f, "_Quote the message in replies (for older clients)", _p.QuotesReplies, v => _p.QuotesReplies = v);
        Check(f, "_Separate input history for each buffer", _p.KeepsSentApart, v => _p.KeepsSentApart = v);
        Check(f, "Show how formatted text looks, abo_ve the message box", _p.ShowsFormatPreview, v => _p.ShowsFormatPreview = v);
        Check(f, "Show buttons for formattin_g, color and emoji", _p.ShowsFormatBar, v => _p.ShowsFormatBar = v);
        Check(f, "Sh_ow who is typing", _p.ShowsTyping, v => _p.ShowsTyping = v);
        Amount(f, "How many _people who are typing are named", [1, 2, 3, 4, 5, 10, 0], static n => n == 0 ? "Everyone" : $"Up to {n}, and with more only their number", _p.MostTypingNames, v => _p.MostTypingNames = v, out _);
        Check(f, "Ask about _Caps Lock after a message in capitals", _p.ChecksCapsLock, v => _p.ChecksCapsLock = v);
        return f;
    }

    private Form Suggestions()
    {
        var f = new Form();
        Check(f, "_Tab completion", _p.TabCompletes, v => _p.TabCompletes = v);
        Text(f, "After a completed _nick, such as : or ,", _p.NickSuffix, v => _p.NickSuffix = v, static t => t.Length > 5 ? "Type up to 5 characters" : null);
        Check(f, "S_uggestions as you type (commands, @nicks, #channels and :emoji)", _p.ShowsSuggestions, v => _p.ShowsSuggestions = v);
        Check(f, "Say and show which ke_ys choose a suggestion", _p.TellsSuggestionKeys, v => _p.TellsSuggestionKeys = v);
        Check(f, "Enter uses the _first suggestion", _p.EnterTakesSuggestion, v => _p.EnterTakesSuggestion = v);
        return f;
    }

    private Form Spelling()
    {
        var f = new Form();
        Check(f, "_Check spelling", _p.ChecksSpelling, v => _p.ChecksSpelling = v);
        var language = f.AddText("_Language, such as en-US (blank for Windows language)", _p.SpellingLanguage);
        IfChanged(() => language.Text.Trim(), v => _p.SpellingLanguage = v);
        var words = f.AddText("_Dictionary, one word per line", string.Join(Environment.NewLine, _p.SpellingWords), hasLines: true);
        IfChanged(() => words.Text, v => _p.SpellingWords = Lines(v));
        return f;
    }

    /// <summary>How the messages move, by keys and with the mouse.</summary>
    private Form Scrolling()
    {
        var f = new Form();
        Check(f, "_Page up and Page down in the message box scroll the messages", _p.PagesFromBox, v => _p.PagesFromBox = v);
        Check(f, "Page up and Page down scroll _half a page, so that some lines stay in sight", _p.ScrollsHalfPages, v => _p.ScrollsHalfPages = v);
        Number(f, "Show Jump to _latest after this many newer messages (0 for never)", _p.JumpsToLatestAfter, 0, 10000, v => _p.JumpsToLatestAfter = v);
        Check(f, "Show _Jump to first unread while that message is out of sight", _p.JumpsToUnread, v => _p.JumpsToUnread = v);
        Check(f, "Ctrl with the mouse _wheel changes the zoom", _p.ZoomsWithWheel, v => _p.ZoomsWithWheel = v);
        Choice(f, "A _double click or Enter on a nick", ["Opens a private chat", "Looks them up (WHOIS)", "Writes the nick in the message box"], (int)_p.NickClick, v => _p.NickClick = (NickAction)Math.Max(0, v));
        return f;
    }

    private Form Speech()
    {
        var f = new Form();
        Check(f, "_Speech", _p.Speaks, v => _p.Speaks = v);
        Check(f, "Messages in the _current buffer", _p.SpeaksOpenConversation, v => _p.SpeaksOpenConversation = v);
        Choice(f, "Also _read messages from", ["Nowhere else", "Status windows", "All other buffers", "All other buffers except Status windows"], (int)_p.SpokenPlaces,
            v => _p.SpokenPlaces = (SpokenPlaces)Math.Max(0, v));
        Check(f, "_Mentions", _p.SpeaksMentions, v => _p.SpeaksMentions = v);
        Check(f, "_Private messages", _p.SpeaksPrivateMessages, v => _p.SpeaksPrivateMessages = v);
        Check(f, "Y_our own messages", _p.SpeaksOwnMessages, v => _p.SpeaksOwnMessages = v);
        Check(f, "Reactio_ns", _p.SpeaksReactions, v => _p.SpeaksReactions = v);
        Check(f, "Connec_tion status", _p.SpeaksConnection, v => _p.SpeaksConnection = v);
        Check(f, "_Friends going online and offline", _p.SpeaksFriends, v => _p.SpeaksFriends = v);
        Check(f, "Topic when you _join a channel", _p.SpeaksTopicOnJoin, v => _p.SpeaksTopicOnJoin = v);
        Choice(f, "T_yping in", TypingChoices, (int)_p.TypingSpeech, v => _p.TypingSpeech = (TypingFrom)Math.Max(0, v));
        Check(f, "Who goes _away and comes back, where that is shown", _p.SpeaksAway, v => _p.SpeaksAway = v);
        Check(f, "The first suggestion _when you pause while typing", _p.SpeaksSuggestions, v => _p.SpeaksSuggestions = v);
        var scripts = Check(f, "Scripts and plu_gins", _p.SpeaksScripts, v => _p.SpeaksScripts = v);
        Number(f, "Most t_hings scripts and plugins can say in 10 seconds (0 for no limit)", _p.ScriptSpeechLimit, 0, 1000, v => _p.ScriptSpeechLimit = v);
        LevelsField(f, "Spoken _levels", _p.SpokenLevels, v => _p.SpokenLevels = v);
        var silent = f.AddText("_Don't speak messages containing (one per line, * is a wildcard)", string.Join(Environment.NewLine, _p.SpeechFilters), hasLines: true);
        IfChanged(() => silent.Text, v => _p.SpeechFilters = Lines(v));
        return f;
    }

    /// <summary>What is different while another program is in front.</summary>
    private Form InBackground()
    {
        var f = new Form();
        Check(f, "Speak incoming messages when AppleCat is in the _background", _p.SpeaksInBackground, v => _p.SpeaksInBackground = v);
        Check(f, "In the background, speak _only mentions, private messages and notices to me", _p.SpeaksOnlyPersonalInBackground, v => _p.SpeaksOnlyPersonalInBackground = v);
        Check(f, "In _the background, speak who is typing", _p.SpeaksTypingInBackground, v => _p.SpeaksTypingInBackground = v);
        Check(f, "In the background, speak who goes _away and comes back, where that is shown", _p.SpeaksAwayInBackground, v => _p.SpeaksAwayInBackground = v);
        Check(f, "Speak while the computer is _locked", _p.SpeaksWhenLocked, v => _p.SpeaksWhenLocked = v);
        f.AddNote("Typing and going away have their own choice here. Otherwise it is the same as on the first tab, also for the buffers that are read.");
        return f;
    }

    /// <summary>What is told in a few words instead of read message by message.</summary>
    private Form Summaries()
    {
        var f = new Form();
        Check(f, "_Summarize busy channels", _p.SumsUpBusyChannels, v => _p.SumsUpBusyChannels = v);
        Number(f, "Read this man_y messages of a busy channel before summarizing", _p.BusyCount, 1, 100, v => _p.BusyCount = v);
        Number(f, "Secon_ds in which messages of a busy channel are counted", _p.BusySeconds, 1, 120, v => _p.BusySeconds = v);
        Number(f, "When I come back, say what I _missed after this many minutes in other programs (0 for never)", _p.CatchUpMinutes, 0, 1440, v => _p.CatchUpMinutes = v);
        Check(f, "What I missed: _who wrote", _p.MissedPeople, v => _p.MissedPeople = v);
        Check(f, "What I missed: who wrote m_ost", _p.MissedMost, v => _p.MissedMost = v);
        Check(f, "What I missed: _how many messages mention me", _p.MissedMentions, v => _p.MissedMentions = v);
        Check(f, "What I missed: how many lin_ks there are", _p.MissedLinks, v => _p.MissedLinks = v);
        Check(f, "What I missed: _from when until when", _p.MissedTimes, v => _p.MissedTimes = v);
        f.AddNote("/missed tells what you missed at any time.");
        return f;
    }

    /// <summary>How a message is worded as it comes.</summary>
    private Form Spoken()
    {
        var f = new Form();
        var formats = _p.SpeechFormats;
        FormatsWindow.AddTo(f, this, SpeechFormats.Speech, "_Messages are read as", () => formats, v => formats = v);
        IfChanged(() => formats, v => _p.SpeechFormats = v);
        Choice(f, "_Timestamps", TimePlaces, (int)_p.SpokenTime, v => _p.SpokenTime = (TimePlace)v);
        Choice(f, "Speak timestamps _when AppleCat is", ["In the foreground or background", "Only in the foreground", "Only in the background"], (int)_p.SpokenTimeWhen, v => _p.SpokenTimeWhen = (TimeWhen)Math.Max(0, v));
        Check(f, "Skip timestamps when reading command o_utput", _p.SkipsAnswerTimes, v => _p.SkipsAnswerTimes = v);
        Choice(f, "When a command _lists lines, say", ["How many there are, then the lines", "Only the lines", "Only how many there are", "Nothing"], (int)_p.SpokenList, v => _p.SpokenList = (SpokenList)Math.Max(0, v));
        Number(f, "_Don't read out lists with more lines than", _p.SpokenListLines, 1, 1000, v => _p.SpokenListLines = v);
        Choice(f, "Say _formatting", FormattingChoices, (int)_p.SpokenFormatting, v => _p.SpokenFormatting = (SpeechFormatting)Math.Max(0, v));
        Choice(f, "_Emoji", ["Read all", "Count repeats", "Skip"], (int)_p.SpokenEmoji, v => _p.SpokenEmoji = (SpokenEmoji)Math.Max(0, v));
        Choice(f, "Lin_ks", ["Whole address", "Site only", "Only \"link\""], (int)_p.SpokenLinks, v => _p.SpokenLinks = (SpokenLinks)Math.Max(0, v));
        Check(f, "_Quoted message in replies", _p.SpeaksReplies, v => _p.SpeaksReplies = v);
        Check(f, "Roles _before nicks in new messages, such as op ann", _p.SpeaksRoles, v => _p.SpeaksRoles = v);
        Check(f, "Say a ni_ck only once when the same person writes several in a row", _p.SpeaksNickOnce, v => _p.SpeaksNickOnce = v);
        Choice(f, "_Include network name", ["Always", "Never", "Only with multiple networks"], (int)_p.SpokenNetwork, v => _p.SpokenNetwork = (SpokenNetwork)v);
        Check(f, "Say when a message is encry_pted", _p.SpeaksEncrypted, v => _p.SpeaksEncrypted = v);
        Check(f, "Leave out symbols in channel n_ames", _p.SpeaksPlainNames, v => _p.SpeaksPlainNames = v);
        var reading = _p.ReadFormats;
        IfChanged(() => reading, v => _p.ReadFormats = v);
        FormatsWindow.AddTo(f, this, SpeechFormats.Reading, "Messa_ges in the list are read as", () => reading, v => reading = v);
        Choice(f, "Timestamps in the message li_st", TimePlaces, (int)_p.ListTime, v => _p.ListTime = (TimePlace)v);
        Check(f, "Read roles first in t_he nick list, such as op, ann", _p.ReadsRolesFirst, v => _p.ReadsRolesFirst = v);
        return f;
    }

    /// <summary>What a screen reader gets in the message list and nick list, whatever they look like.</summary>
    private Form Filters()
    {
        var f = new Form();
        var words = f.AddText("_Highlight words, one per line (* is a wildcard)", string.Join(Environment.NewLine, _p.MentionWords), hasLines: true);
        IfChanged(() => words.Text, v => _p.MentionWords = Lines(v));
        Check(f, "My ni_ck is a highlight word", _p.HighlightsNick, v => _p.HighlightsNick = v);
        var atStart = f.AddCheck("My _nick counts only at the start of a message", _p.IsNickAtStartOnly);
        f.AddNote("For a nick that is also a common word. Otherwise it counts anywhere, as a whole word.");
        IfChanged(() => atStart.IsChecked == true, v => _p.IsNickAtStartOnly = v);
        var texts = f.AddText("Message _filters, one per line (* is a wildcard)", string.Join(Environment.NewLine, _p.Filters), hasLines: true);
        IfChanged(() => texts.Text, v => _p.Filters = Lines(v));
        LevelsField(f, "Hidden le_vels", _p.HiddenLevels, v => _p.HiddenLevels = v);
        LevelsField(f, "_Unread levels", _p.ActivityLevels, v => _p.ActivityLevels = v);
        return f;
    }

    private Form Joining()
    {
        var f = new Form();
        Check(f, "_Go to a channel when you join it", _p.GoesToJoined, v => _p.GoesToJoined = v);
        Check(f, "Show the _topic when you join a channel", _p.ShowsTopicOnJoin, v => _p.ShowsTopicOnJoin = v);
        Check(f, "_List nicks when you join a channel", _p.ListsNicksOnJoin, v => _p.ListsNicksOnJoin = v);
        Number(f, "List nicks only in channels with up to this many _people (0 for any number)", _p.MostNicksOnJoin, 0, 100_000, v => _p.MostNicksOnJoin = v);
        Check(f, "Ask the server for addresses, accounts and more of the people in a channel you _join", _p.SyncsChannels, v => _p.SyncsChannels = v);
        Number(f, "Ask for addresses and accounts only in channels with up to this _many people", _p.MostToAskAbout, 1, 100_000, v => _p.MostToAskAbout = v);
        Number(f, "Most accounts to look up when many people join at once, where the server doesn't say them (_0 for none)", _p.MostAccountsToAsk, 0, 1000, v => _p.MostAccountsToAsk = v);
        Check(f, "On connecting, go back to every channel that I was in, not only to those I a_dded", _p.KeepsJoined, v => _p.KeepsJoined = v);
        Check(f, "Join any channel when _invited", _p.JoinsOnInvite, v => _p.JoinsOnInvite = v);
        Check(f, "Join when invited to one of my auto-join _channels", _p.JoinsKnownOnInvite, v => _p.JoinsKnownOnInvite = v);
        Check(f, "_Ask whether to join channels when invited", _p.AsksOnInvite, v => _p.AsksOnInvite = v);
        Check(f, "_Rejoin a channel after being kicked", _p.RejoinsAfterKick, v => _p.RejoinsAfterKick = v);
        Check(f, "Try again every five minutes when a channel is _unavailable for now, as after a netsplit", _p.RejoinsUnavailable, v => _p.RejoinsUnavailable = v);
        Check(f, "K_eep channels open after leaving them", _p.KeepsLeftChannels, v => _p.KeepsLeftChannels = v);
        return f;
    }

    private Form Traffic()
    {
        var f = new Form();
        Check(f, "Hide _joins, parts, quits and nick changes from inactive nicks", _p.HidesIdleTraffic, v => _p.HidesIdleTraffic = v);
        Number(f, "Inactive after (_minutes)", _p.IdleMinutes, 1, 1440, v => _p.IdleMinutes = v);
        Check(f, "_Group joins, parts and quits in a row into one line", _p.GroupsTraffic, v => _p.GroupsTraffic = v);
        Check(f, "Combine netspli_ts into one line", _p.FoldsNetsplits, v => _p.FoldsNetsplits = v);
        Number(f, "Most nicks to name when a netsplit begins (0 for all)", _p.MostSplitNicks, 0, 1000, v => _p.MostSplitNicks = v);
        Number(f, "Most nicks to name when a netsplit ends (0 for all)", _p.MostNetjoinNicks, 0, 1000, v => _p.MostNetjoinNicks = v);
        Check(f, "Show a quit in only one channel, with the names of all of them", _p.ShowsQuitOnce, v => _p.ShowsQuitOnce = v);
        Check(f, "In a buffer with several channels, tell once who joins or leaves more than one of them", _p.ShowsJoinsOnce, v => _p.ShowsJoinsOnce = v);
        Check(f, "Show hosts in joins, parts and _quits", _p.ShowsHosts, v => _p.ShowsHosts = v);
        Check(f, "Show the account and _real name of who joins", _p.ShowsExtendedJoins, v => _p.ShowsExtendedJoins = v);
        Check(f, "Show who _logs in to an account or out of it", _p.ShowsAccounts, v => _p.ShowsAccounts = v);
        Check(f, "Show in channels when people go away and come bac_k", _p.ShowsAway, v => _p.ShowsAway = v);
        Check(f, "Show who goes away or _comes back only in the current channel", _p.ShowsAwayOnce, v => _p.ShowsAwayOnce = v);
        Check(f, "_Include away messages, also my own", _p.ShowsAwayMessage, v => _p.ShowsAwayMessage = v);
        return f;
    }

    private Form Ops()
    {
        var f = new Form();
        var by = Choice(f, "_Ban by default", ChannelWindow.BanKinds, (int)_p.BanType, v => _p.BanType = (Irc.Protocol.BanKind)Math.Max(0, v));
        List<(CheckBox Box, Irc.Protocol.BanParts Part)> parts = [];
        foreach (var (label, part) in new[] { ("By _nick", Irc.Protocol.BanParts.Nick), ("By _user name", Irc.Protocol.BanParts.User), ("By _host", Irc.Protocol.BanParts.Host), ("By _domain", Irc.Protocol.BanParts.Domain) })
        {
            parts.Add((f.AddCheck(label, _p.BanParts.HasFlag(part)), part));
        }

        IfChanged(() => parts.Where(p => p.Box.IsChecked == true).Aggregate(Irc.Protocol.BanParts.None, (all, p) => all | p.Part), v => _p.BanParts = v);
        void ShowParts() => parts.ForEach(p => Form.Show(p.Box, by.SelectedIndex == (int)Irc.Protocol.BanKind.Custom));
        by.SelectionChanged += (_, _) => ShowParts();
        ShowParts();
        Check(f, "With /kickban, _kick before the ban", _p.KicksBeforeBan, v => _p.KicksBeforeBan = v);
        Number(f, "/kn_ockout lets someone in again after (minutes)", _p.KnockoutMinutes, 1, 10_080, v => _p.KnockoutMinutes = v);
        Number(f, "Most people that a _wildcard may stand for, as in /kick ann* (0 for any number)", _p.MostByWildcard, 0, 1000, v => _p.MostByWildcard = v);
        Text(f, "/wall writes to other ops _as ($0 is the channel and $1- the message)", _p.WallFormat, v => _p.WallFormat = v);
        return f;
    }

    private Form NickAndModes()
    {
        var f = new Form();
        Text(f, "Your _usual nick, for new networks", _p.UsualNick, v => _p.UsualNick = v, static t => t.Length > 0 && Field.Word(t) is { } wrong ? wrong : null);
        Text(f, "_Alternate nicks for when it is taken, separated by spaces", _p.AlternateNicks, v => _p.AlternateNicks = string.Join(' ', v.Split((char[])[' ', ','], StringSplitOptions.RemoveEmptyEntries)));
        f.AddNote("They are for networks that have none of their own.");
        Text(f, "Your own _modes after connecting, such as +i", _p.UserModes, v => _p.UserModes = v);
        Text(f, "Your own modes after becoming a _server operator, such as +s", _p.OperModes, v => _p.OperModes = v);
        return f;
    }

    private Form Places()
    {
        var f = new Form();
        Check(f, "S_how /names in columns", _p.ListsNicksInColumns, v => _p.ListsNicksInColumns = v);
        Number(f, "_Most columns for /names (0 for as many as fit)", _p.NamesColumns, 0, 100, v => _p.NamesColumns = v);
        Number(f, "Longest line of /names, in characters (0 for the _width of the list)", _p.NamesWidth, 0, 1000, v => _p.NamesWidth = v);
        Check(f, "Tell chan_ges of modes in words", _p.ShowsModesInWords, v => _p.ShowsModesInWords = v);
        Check(f, "Show _your own new nick only once", _p.ShowsOwnNickOnce, v => _p.ShowsOwnNickOnce = v);
        Check(f, "Tell once that I'm away or back on several networks, and not for each", _p.ShowsOwnAwayOnce, v => _p.ShowsOwnAwayOnce = v);
        Check(f, "Show a _notice to you about a channel, such as [#cats], in that channel", _p.PutsNoticesInChannels, v => _p.PutsNoticesInChannels = v);
        Check(f, "Look for who left when /whois _finds nobody", _p.AsksWhowas, v => _p.AsksWhowas = v);
        Check(f, "/whois shows the short names of channels such as !12345cats", _p.HidesChannelIds, v => _p.HidesChannelIds = v);
        Check(f, "Say when I write to someone who has left the channel", _p.WarnsOfAbsent, v => _p.WarnsOfAbsent = v);
        Check(f, "Show m_odes in the channel list, where the server tells them", _p.ListsChannelModes, v => _p.ListsChannelModes = v);
        return f;
    }

    private Form Chats()
    {
        var f = new Form();
        Check(f, "_Open a private chat when you use /msg", _p.OpensOwnChats, v => _p.OpensOwnChats = v);
        Check(f, "_Go to a private chat when it opens", _p.GoesToNewChats, v => _p.GoesToNewChats = v);
        Check(f, "_Keep the chat when someone writes from another nick, but the same address", _p.FollowsChats, v => _p.FollowsChats = v);
        LevelsField(f, "Levels that open a _private chat", _p.ChatLevels, v => _p.ChatLevels = v);
        Number(f, "_Close inactive private chats after (minutes, 0 for never)", _p.ChatsCloseAfter, 0, 525600, v => _p.ChatsCloseAfter = v);
        Check(f, "_Hold private messages from strangers until I accept them (message requests)", _p.HoldsStrangers, v => _p.HoldsStrangers = v);
        Check(f, "People who share a chan_nel with me aren't strangers", _p.KnowsChannels, v => _p.KnowsChannels = v);
        Check(f, "Show someone's _away message only once", _p.ShowsAwayReplyOnce, v => _p.ShowsAwayReplyOnce = v);
        return f;
    }

    private Form Routes()
    {
        var f = new Form();
        Check(f, "One St_atus window for all networks", _p.UsesStatusWindow, v => _p.UsesStatusWindow = v);
        string[] routes = ["Status window", "Status window and current buffer", "All buffers"];
        Choice(f, "Show _errors in", routes, (int)_p.ErrorsGo, v => _p.ErrorsGo = (RoutePlace)v);
        Choice(f, "Also show _channel errors in", ["None", "Current buffer", "All buffers"], (int)_p.ChannelErrorsGo, v => _p.ChannelErrorsGo = (RoutePlace)v);
        Choice(f, "Show _invites in", routes, (int)_p.InvitesGo, v => _p.InvitesGo = (RoutePlace)v);
        Choice(f, "Show _wallops in", routes, (int)_p.WallopsGo, v => _p.WallopsGo = (RoutePlace)v);
        Check(f, "Show message of the _day (MOTD)", _p.ShowsMessageOfTheDay, v => _p.ShowsMessageOfTheDay = v);
        Check(f, "Show what the server s_upports when connecting (005)", _p.ShowsServerSupport, v => _p.ShowsServerSupport = v);
        Check(f, "Show the server's _greeting, such as its version and how many people are there", _p.ShowsGreeting, v => _p.ShowsGreeting = v);
        Check(f, "Show what the server _offers and what is used of it (IRCv3 capabilities)", _p.ShowsCapabilities, v => _p.ShowsCapabilities = v);
        Check(f, "Put messages in the buffer for their _level, not in their own channel or chat", _p.ChecksLevelFirst, v => _p.ChecksLevelFirst = v);
        Check(f, "In a buffer with several channels, also _name the one you type to", _p.NamesActiveChannel, v => _p.NamesActiveChannel = v);
        LevelsField(f, "Default window level_s", _p.DefaultLevels, v => _p.DefaultLevels = v);
        return f;
    }

    internal static readonly string[] TypingChoices = ["Off", "Current buffer", "Current buffer and private chats", "All buffers"];

    internal static readonly string[] FormattingChoices = ["Off", "Struck out only", "All"];
    private static readonly string[] TimePlaces = ["None", "Before the message", "After the message"];

    private Form Times()
    {
        var f = new Form();
        Pick(f, "Show _on screen", TimePlaces, (int)_p.ShownTime, (p, v) => p.ShownTime = (TimePlace)v);
        var now = DateTimeOffset.Now;
        string Sample(TimeFormat format) => Wording.Time(now, format, false, "");
        var format = Choice(f, "_Format", ["Windows default, " + Sample(TimeFormat.System), "24-hour, " + Sample(TimeFormat.Hours24),
            "12-hour, " + Sample(TimeFormat.Hours12), "Custom"], (int)_p.TimeFormat, v => _p.TimeFormat = (TimeFormat)Math.Max(0, v));
        var pattern = Text(f, "Custom _pattern, such as HH:mm:ss", _p.TimePattern, v => _p.TimePattern = v,
            t => format.SelectedIndex == (int)TimeFormat.Custom && t.Length > 0 ? Wording.WhyNotTimePattern(t) : null);
        void ShowPattern() => Form.Show(pattern, format.SelectedIndex == (int)TimeFormat.Custom);
        format.SelectionChanged += (_, _) => ShowPattern();
        ShowPattern();
        Check(f, "Show s_econds", _p.TimeHasSeconds, v => _p.TimeHasSeconds = v);
        Check(f, "_Use this computer's clock for new messages (if the server's is wrong)", _p.UsesOwnClock, v => _p.UsesOwnClock = v);
        Pick(f, "_Brackets", ["None", "Square brackets", "Parentheses", "Angle brackets"], (int)_p.TimeBrackets, (p, v) => p.TimeBrackets = (Brackets)v);
        Tick(f, "Show on screen only when the time c_hanges", _p.ShowsTimeOnce, (p, v) => p.ShowsTimeOnce = v);
        Tick(f, "_Indent command output without a time", _p.IndentsAnswers, (p, v) => p.IndentsAnswers = v);
        Check(f, "Show _day changes", _p.ShowsDays, v => _p.ShowsDays = v);
        LevelsField(f, "_Timestamp levels", _p.TimeLevels, v => _p.TimeLevels = v);
        return f;
    }

    /// <summary>What the lines of the message list look like, and how they read.</summary>
    private Form List()
    {
        var f = new Form();
        AddPreview(f, _preview);
        string[] roles = ["None", "Signs, @ann", "Words, op ann", "Icons"];
        var layout = Pick(f, "_Layout", ["Nick and message in one line", "Nicks in a column", "Nick above the messages", "Custom"], (int)_p.Layout, (p, v) => p.Layout = (MessageLayout)v);
        var formats = _p.ListFormats;
        Keep(() => formats, (p, v) => p.ListFormats = v.Copy());
        var write = FormatsWindow.Button(this, SpeechFormats.List, () => formats, v =>
        {
            formats = v;
            ShowPreview();
        }, null);
        f.Children.Add(write);
        var nicks = Pick(f, "Nick st_yle", ["Colon, ann: hello", "Angle brackets, <ann> hello", "Square brackets, [ann] hello", "None, ann hello"], (int)_p.NickMarks, (p, v) => p.NickMarks = (NickMarks)v);
        Check(f, "Space before nicks without a status in the channel, when others have a sign", _p.ShowsEmptyMode, v => _p.ShowsEmptyMode = v);
        int[] widths = [80, 100, 130, 160, 200, 250, 300, 400];
        widths = widths.Contains(_p.NickColumnWidth) ? widths : [.. widths.Append(_p.NickColumnWidth).Order()];
        var width = Pick(f, "Nick column _width", [.. widths.Select(w => w.ToString(CultureInfo.CurrentCulture))], Array.IndexOf(widths, _p.NickColumnWidth), (p, v) => p.NickColumnWidth = widths[v]);
        void ShowLayout()
        {
            var chosen = (MessageLayout)Math.Max(0, layout.SelectedIndex);
            write.Visibility = chosen == MessageLayout.Custom ? Visibility.Visible : Visibility.Collapsed;
            Form.Show(nicks, chosen != MessageLayout.Custom);
            Form.Show(width, chosen == MessageLayout.Columns);
        }

        layout.SelectionChanged += (_, _) => ShowLayout();
        ShowLayout();
        Pick(f, "Roles (op, bot _and so on)", roles, (int)_p.MessageRoles, (p, v) => p.MessageRoles = (RoleStyle)v);
        _spacing = Pick(f, "_Spacing", ["Tight", "Normal", "Relaxed"], (int)_p.Spacing, (p, v) => p.Spacing = (MessageSpacing)v);
        _lineHeight = Percent(f, "Line _height", _lineHeights, _p.LineHeight, (p, v) => p.LineHeight = v);
        _followDensity?.Invoke();
        Number(f, "Longest line of a message, in characters (0 for the width of the list)", _p.MessageWidth, 0, 500, v => _p.MessageWidth = v is > 0 and < 20 ? 20 : v);
        Tick(f, "_Dividers between messages", _p.HasDividers, (p, v) => p.HasDividers = v);
        Tick(f, "Shade e_very other message", _p.ShadesRows, (p, v) => p.ShadesRows = v);
        Tick(f, "_Icons for events, encrypted messages and buffers", _p.ShowsIcons, (p, v) => p.ShowsIcons = v);
        Tick(f, "_Pictures of people (avatars)", _p.ShowsAvatars, (p, v) => p.ShowsAvatars = v);
        f.AddNote("The sites that have these pictures can see your IP address.");
        return f;
    }

    private Form TextPage()
    {
        var f = new Form();
        AddPreview(f, _textPreview);
        var fonts = FontsWith(_p.Font);
        Pick(f, "_Font", fonts, Math.Max(0, Array.FindIndex(fonts, n => n.Equals(_p.Font, StringComparison.OrdinalIgnoreCase))), (p, v) => p.Font = v <= 0 ? "" : fonts[v]);
        Tick(f, "Emoji in color", _p.ColorsEmoji, (p, v) => p.ColorsEmoji = v);
        Tick(f, "Larger emoji in messages of only emoji", _p.EnlargesEmoji, (p, v) => p.EnlargesEmoji = v);
        Check(f, "Mark the words that you search for", _p.MarksFound, v => _p.MarksFound = v);
        Tick(f, "Show forma_tting (bold, italics, underline)", _p.ShowsFormatting, (p, v) => p.ShowsFormatting = v);
        var emphasis = f.AddCheck("Show typed *_bold* and underscores as bold and underlined", _p.ShowsEmphasis);
        Keep(() => emphasis.IsChecked == true, (p, v) => p.ShowsEmphasis = v);
        Control[] parts = [
            Part("Also slashes as italics, as in /cat/", _p.HasEmphasisItalics, (p, v) => p.HasEmphasisItalics = v),
            Part("Also for several words together", _p.HasEmphasisOfWords, (p, v) => p.HasEmphasisOfWords = v),
            Part("Leave out the signs, also when messages are read", _p.ReplacesEmphasis, (p, v) => p.ReplacesEmphasis = v)];
        CheckBox Part(string label, bool value, Action<Preferences, bool> keep)
        {
            Tick(f, label, value, keep);
            return f.Children.OfType<CheckBox>().Last();
        }

        void ShowParts()
        {
            foreach (var part in parts)
            {
                Form.Show(part, emphasis.IsChecked == true);
            }

            ShowPreview();
        }

        emphasis.Checked += (_, _) => ShowParts();
        emphasis.Unchecked += (_, _) => ShowParts();
        ShowParts();
        Tick(f, "Fit te_xt art to the window", _p.FitsArt, (p, v) => p.FitsArt = v);
        return f;
    }

    /// <summary>The colors of everything, with an example that follows at once.</summary>
    private Form ColorsPage()
    {
        var f = new Form();
        var example = new ThemeExample();
        f.Children.Add(example);
        var words = f.AddText("What it _looks like", "");
        (words.IsReadOnly, words.TextWrapping, words.MaxWidth, words.HorizontalAlignment) = (true, TextWrapping.Wrap, 480, HorizontalAlignment.Left);
        _shownWithPreview = look =>
        {
            example.Show(look);
            words.Text = ColorThemeExample.Words(look, Theme.IsWindowsDark());
        };
        Pick(f, "_Theme", ["Same as Windows", "Light", "Dark"], (int)_p.Theme, (p, v) => p.Theme = (ThemeChoice)v);
        const string none = "None (the usual colors)";
        var isDark = Theme.IsWindowsDark();
        var (theme, day, night) = (_p.ColorTheme, _p.DayColorTheme, _p.NightColorTheme);
        var (colors, followsSystem) = (new Dictionary<string, string>(_p.Colors), _p.FollowsSystemAccent);
        var isFilling = true;
        List<ColorTheme> themes = [];
        var which = f.AddChoice("Color t_heme", [], -1);
        var both = f.AddCheck("One color theme for _day and one for night, as Windows switches between light and dark", ColorThemes.HasDayAndNight(_p));
        var ofDay = f.AddChoice("Color theme for da_y", [], -1);
        var ofNight = f.AddChoice("Color theme for ni_ght", [], -1);
        ComboBox[] boxes = [which, ofDay, ofNight];

        // One that isn't chosen yet begins with the theme in use.
        static string NameIn(ComboBox box) => box.SelectedIndex <= 0 ? ColorThemes.Usual : (string)box.SelectedItem;
        ColorTheme? In(ComboBox box) => box.SelectedIndex <= 0 || box.SelectedIndex > themes.Count ? null : themes[box.SelectedIndex - 1];
        void FillThemes()
        {
            // One that is in use stays in the list when its file is gone, or came from another computer.
            themes = [.. ColorThemes.List(_folder)];
            if (theme is not null && themes.All(t => !t.Name.Equals(theme.Name, StringComparison.OrdinalIgnoreCase)))
            {
                themes.Add(theme);
            }

            var names = themes.Select(t => t.Name).Prepend(none).ToList();
            foreach (var name in new[] { day, night })
            {
                if (name.Length > 0 && name != ColorThemes.Usual && !names.Contains(name, StringComparer.OrdinalIgnoreCase))
                {
                    names.Add(name);
                }
            }
            var now = theme?.Name ?? ColorThemes.Usual;
            isFilling = true;
            foreach (var (box, name) in new[] { (which, now), (ofDay, day.Length > 0 ? day : now), (ofNight, night.Length > 0 ? night : now) })
            {
                box.ItemsSource = names;
                box.SelectedIndex = Math.Max(0, names.FindIndex(t => t.Equals(name, StringComparison.OrdinalIgnoreCase)));
            }

            isFilling = false;
        }

        void ShowBoth()
        {
            Form.Show(which, both.IsChecked != true);
            Form.Show(ofDay, both.IsChecked == true);
            Form.Show(ofNight, both.IsChecked == true);
            if (!isFilling)
            {
                ShowPreview();
            }
        }

        FillThemes();
        Keep(() => both.IsChecked == true ? NameIn(ofDay) : "", (p, v) => p.DayColorTheme = v);
        Keep(() => both.IsChecked == true ? NameIn(ofNight) : "", (p, v) => p.NightColorTheme = v);
        Keep(() => both.IsChecked == true ? In(isDark ? ofNight : ofDay) : In(which), (p, v) => p.ColorTheme = v);
        Keep(() => colors, (p, v) => p.Colors = new(v));
        Keep(() => followsSystem, (p, v) => p.FollowsSystemAccent = v);
        isFilling = true;
        ShowBoth();
        isFilling = false;
        both.Checked += (_, _) => ShowBoth();
        both.Unchecked += (_, _) => ShowBoth();
        foreach (var box in boxes)
        {
            box.SelectionChanged += (_, _) =>
            {
                if (!isFilling && box.SelectedIndex >= 0)
                {
                    _ = box == ofDay ? day = NameIn(box) : box == ofNight ? night = NameIn(box) : "";
                    theme = both.IsChecked == true ? In(isDark ? ofNight : ofDay) : In(which);
                    ShowPreview();
                }
            };
        }

        const string other = "Another color";
        string[] accents = ["That of the color theme", "Same as Windows", .. Accents.All.Select(a => $"{char.ToUpperInvariant(a.Name[0])}{a.Name[1..]}"), other];
        string[] values = [Accents.OfTheme, Accents.OfSystem, .. Accents.All.Select(a => a.Name)];
        var accent = f.AddChoice("_Accent color", accents, 0);
        var typed = f.AddText("Accent color name _or number, such as orange or #FF8800", "");
        _checks.Add((typed, t => accent.SelectedIndex == values.Length ? Accents.Set(new Preferences(), t) : null));
        void FillAccent()
        {
            var now = Accents.Read(new Preferences { Colors = new(colors), FollowsSystemAccent = followsSystem });
            var at = Array.IndexOf(values, now);
            isFilling = true;
            accent.SelectedIndex = at < 0 ? values.Length : at;
            typed.Text = at < 0 ? now : "";
            Form.Show(typed, at < 0);
            isFilling = false;
        }

        void TakeAccent(string text)
        {
            var changed = new Preferences { Colors = new(colors) };
            if (Accents.Set(changed, text) is null)
            {
                (colors, followsSystem) = (changed.Colors, changed.FollowsSystemAccent);
                ShowPreview();
            }
        }

        FillAccent();
        accent.SelectionChanged += (_, _) =>
        {
            if (isFilling || accent.SelectedIndex < 0)
            {
                return;
            }

            var isOther = accent.SelectedIndex == values.Length;
            Form.Show(typed, isOther);
            TakeAccent(isOther ? typed.Text.Trim() is { Length: > 0 } own ? own : colors.GetValueOrDefault("accent", Accents.OfTheme) : values[accent.SelectedIndex]);
            if (isOther && typed.Text.Length == 0)
            {
                isFilling = true;
                typed.Text = colors.GetValueOrDefault("accent", "");
                isFilling = false;
            }
        };
        typed.TextChanged += (_, _) =>
        {
            if (!isFilling && typed.Text.Trim() is { Length: > 0 } text)
            {
                TakeAccent(text);
            }
        };

        void AddButton(string title, Action click)
        {
            var button = MakeButton(title, click);
            button.HorizontalAlignment = HorizontalAlignment.Left;
            button.Margin = new Thickness(0, 0, 0, 8);
            f.Children.Add(button);
        }

        void Take(ColorTheme? chosen)
        {
            theme = chosen;
            _ = both.IsChecked != true ? "" : isDark ? night = chosen?.Name ?? ColorThemes.Usual : day = chosen?.Name ?? ColorThemes.Usual;
            FillThemes();
            ShowPreview();
        }

        var author = _app?.Networks.FirstOrDefault()?.Nick ?? "";
        AddButton("_Manage color themes…", () =>
        {
            var window = new ColorThemesWindow(this, _folder, ChosenLook(), author, isDark, _say);
            window.ShowDialog();
            Take(window.Chosen);
        });
        AddButton("_Color manager…", () =>
        {
            var window = new ColorsWindow(this, ChosenLook(), _say, (owner, look) =>
            {
                if (ColorThemesWindow.SaveAs(owner, _folder, look, author, isDark, _say) is not null)
                {
                    FillThemes();
                }
            });
            if (window.ShowDialog() == true)
            {
                (colors, followsSystem) = (window.Colors, window.FollowsSystemAccent);
                FillAccent();
                ShowPreview();
            }
        });
        f.AddNote("A color theme is light or dark by itself, and goes before the theme above it. Colors that you change yourself go before both. A contrast theme of Windows is always followed.");
        Tick(f, "Color _nicks", _p.ColorsNicks, (p, v) => p.ColorsNicks = v);
        Tick(f, "Color rol_es", _p.ColorsRoles, (p, v) => p.ColorsRoles = v);
        Tick(f, "Color _joins, parts and quits", _p.ColorsEvents, (p, v) => p.ColorsEvents = v);
        Tick(f, "Show colors that others _put in messages", _p.ShowsColors, (p, v) => p.ShowsColors = v);
        Tick(f, "Color buffers with _unread messages", _p.ColorsActivity, (p, v) => p.ColorsActivity = v);
        f.AddNote("Unread messages, private messages and mentions each have a color, which the color manager has too. A nick that you gave a color yourself, with Nick color in its menu, has it even when nicks aren't colored. The color of a network is in its settings.");
        return f;
    }

    /// <summary>The user's own names for commands, those that AppleCat came with among them.</summary>
    internal Func<Window, string, string?, Field[], string[]?> AskAlias { get; set; } = FieldsWindow.For;

    private Form Aliases()
    {
        var f = new Form();
        var before = new Dictionary<string, string>(_app?.Settings.Aliases ?? [], StringComparer.OrdinalIgnoreCase);
        var aliases = new SortedDictionary<string, string>(before, StringComparer.OrdinalIgnoreCase);
        var list = new RowList("Aliases") { Empty = "No aliases", Height = 320 };
        void Refresh(string? at, int index = 0)
        {
            var rows = aliases.Select(a => new AliasRow(a.Key, a.Value, Commands.HasSecret(a.Value))).ToList();
            list.Refill(rows, r => r.Name);
            list.FocusRow(rows.Find(r => r.Name == at) ?? (rows.Count == 0 ? null : rows[Math.Clamp(index, 0, rows.Count - 1)]));
        }

        void Change(AliasRow? old)
        {
            var asked = AskAlias(this, old is null ? "Add alias" : "Change alias",
                "$* is all that you type after the name, $0 the first word of it, and $1- all from the second on. A ; goes between commands. /variables lists what else can be in it.",
                [new Field("_Name, such as hi", old?.Name ?? "") { WhyNot = t => WhyNotAlias(t.TrimStart('/'), aliases.Keys, old?.Name) },
                new Field("_Command, such as /me waves at $*", old?.Text ?? "") { WhyNot = Field.Needed }]);
            if (asked is [var name, var text])
            {
                name = name.TrimStart('/');
                if (old is not null)
                {
                    aliases.Remove(old.Name);
                }

                aliases[name] = text;
                Refresh(aliases.Keys.First(k => k.Equals(name, StringComparison.OrdinalIgnoreCase)));
            }
        }

        void Remove()
        {
            if (list.SelectedItem is AliasRow gone)
            {
                var index = list.SelectedIndex;
                aliases.Remove(gone.Name);
                Refresh(null, index);
            }
        }

        list.Refill([.. aliases.Select(a => new AliasRow(a.Key, a.Value, Commands.HasSecret(a.Value)))], r => r.Name);
        list.Chosen += row => Change(row as AliasRow);
        list.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Delete)
            {
                e.Handled = true;
                Remove();
            }
        };
        f.Add("_Aliases, names of your own for commands", list);
        var buttons = new WrapPanel { Margin = new Thickness(0, 0, 0, 12) };
        var add = MakeButton("A_dd…", () => Change(null));
        add.Margin = new Thickness(0);
        buttons.Children.Add(add);
        buttons.Children.Add(MakeButton("_Change…", () =>
        {
            if (list.SelectedItem is AliasRow row)
            {
                Change(row);
            }
            else
            {
                _say("Nothing selected");
            }
        }));
        buttons.Children.Add(MakeButton("_Remove", Remove));
        buttons.Children.Add(MakeButton("Restore de_faults", () =>
        {
            var count = DefaultAliases.Restore(aliases);
            Refresh(null);
            _say(count == 0 ? "None of the default aliases is gone" : $"{Wording.Count(count, "alias", "aliases")} back");
        }));
        f.Children.Add(buttons);
        _apply.Add(() =>
        {
            if (_app is not null)
            {
                var merged = new Dictionary<string, string>(_app.Settings.Aliases, StringComparer.OrdinalIgnoreCase);
                foreach (var name in before.Keys.Where(name => !aliases.ContainsKey(name)))
                {
                    merged.Remove(name);
                }

                foreach (var (name, text) in aliases.Where(pair => before.GetValueOrDefault(pair.Key) != pair.Value))
                {
                    merged[name] = text;
                }

                _app.Settings.Aliases = merged;
                _app.SaveSoon();
            }
        });
        return f;
    }

    /// <summary>What is wrong with the name of an alias, or null. The one of another alias is taken.</summary>
    internal static string? WhyNotAlias(string name, IEnumerable<string> taken, string? now) => Commands.AliasProblem(name)
        ?? (taken.FirstOrDefault(t => t.Equals(name, StringComparison.OrdinalIgnoreCase) && !t.Equals(now, StringComparison.OrdinalIgnoreCase)) is { } other
            ? $"There is an alias {other} already. Type another name, or change that one" : null);

    /// <summary>An alias in the list. One with a password says so instead.</summary>
    private sealed record AliasRow(string Name, string Text, bool IsSecret)
    {
        public override string ToString() => $"/{Name}: {(IsSecret ? "has a password in it" : Text)}";
    }

    private Form Copies()
    {
        var f = new Form();
        var ways = Wording.CopyFormats;
        void Way(string label, string customLabel, string format, int usual, Action<string> keep)
        {
            var now = format.Length == 0 ? ways[usual].Format : format;
            var own = ways.Select(w => w.Format).ToList().IndexOf(now);
            var copies = f.AddChoice(label, [.. ways.Select(w => $"{w.Name}, {w.Example}"), "Custom"], own < 0 ? ways.Length : own);
            var copied = f.AddText(customLabel, now);
            bool IsOwn() => copies.SelectedIndex == ways.Length;
            void ShowCopied() => Form.Show(copied, IsOwn());
            copies.SelectionChanged += (_, _) => ShowCopied();
            ShowCopied();
            _checks.Add((copied, t => IsOwn() ? SpeechFormats.WhyNot(t) : null));
            IfChanged(() => IsOwn() ? copied.Text.Trim() : copies.SelectedIndex < 0 || copies.SelectedIndex == usual ? "" : ways[copies.SelectedIndex].Format, keep);
        }

        Check(f, "Marks beside the scroll bar", _p.ShowsScrollMarks, v => _p.ShowsScrollMarks = v);
        f.AddNote("They show where mentions, bookmarks, found messages and the first unread one are. A click goes there.");
        Choice(f, "Coming _back to the message list goes to", ["Last position", "Newest message"], _p.ListStartsAtNewest ? 1 : 0, v => _p.ListStartsAtNewest = v == 1);
        Number(f, "Show only the start of messages _longer than (characters, 0 for never)", _p.FoldsMessagesAt, 0, 100000, v => _p.FoldsMessagesAt = v is > 0 and < 100 ? 100 : v);
        f.AddNote("Enter on such a message shows all of it. When it arrives, it is spoken whole.");
        Way("Copy _messages as", "Cus_tom copy format, such as {nick}: {message}", _p.CopyFormat, 0, v => _p.CopyFormat = v);
        Way("Sec_ond copy format", "Custom second _format, such as {message}", _p.OtherCopyFormat, 1, v => _p.OtherCopyFormat = v);
        f.AddNote("Ctrl+C in the message list copies the first way, and Ctrl+Shift+C copies a link. Number keys, under Keyboard shortcuts, has which keys use which format. "
                + "Other shortcuts can copy only what was said, with the time, or the nick.");
        return f;
    }

    private Form OpeningAndClosing()
    {
        var f = new Form();
        Check(f, "Open buffers at the first _unread message", _p.OpensAtUnread, v => _p.OpensAtUnread = v);
        Choice(f, "Closing a channel that you are _in", ["Leaves and closes it", "Asks first", "Leaves it but keeps it open, and closes it the next time"], (int)_p.JoinedClosing, v => _p.JoinedClosing = (JoinedClosing)Math.Max(0, v));
        Check(f, "Close my own buffers when their last channel closes", _p.ClosesEmptyWindows, v => _p.ClosesEmptyWindows = v);
        var close = f.AddChoice("Ctrl+_W closes", ["The buffer", "The window"], (int)_p.CloseKey);
        var closed = close.SelectedIndex;

        // It changes two shortcuts, so it comes after what was done in their list.
        _applyLast.Add(() =>
        {
            if (close.SelectedIndex >= 0 && close.SelectedIndex != closed)
            {
                _p.CloseKey = (CloseKey)close.SelectedIndex;
            }
        });
        Choice(f, "_Closing a buffer goes to", ["The one you used last", "The next in the list"], (int)_p.AfterClosing, v => _p.AfterClosing = (AfterClosing)Math.Max(0, v));
        Choice(f, "The _middle button on a buffer", ["Does nothing", "Closes it", "Opens it in a window of its own, or puts it back"], (int)_p.MiddleClick, v => _p.MiddleClick = (MiddleClick)Math.Max(0, v));
        return f;
    }

    private Form Look()
    {
        var f = new Form();
        _zoom = Amount(f, "_Zoom", [80, 90, 100, 110, 125, 150, 175, 200, 250, 300, 400], Percentage, (int)Math.Round(_p.TextScale * 100), v => _p.TextScale = v / 100d, out _);
        Percent(f, "Text size of _messages", _partSizes, _p.MessageSize, (p, v) => p.MessageSize = v);
        Percent(f, "Text size of the message _box", _partSizes, _p.BoxSize, (p, v) => p.BoxSize = v);
        Percent(f, "Text size of the buffer l_ist", _partSizes, _p.TreeSize, (p, v) => p.TreeSize = v);
        AddDensity(f);
        Check(f, "_Always on top of other programs", _p.StaysOnTop, v => _p.StaysOnTop = v);
        Check(f, "Pictures of netw_orks in the buffer list", _p.ShowsNetworkIcons, v => _p.ShowsNetworkIcons = v);
        f.AddNote("The sites that have these pictures can see your IP address.");
        AddFrame(f);
        AddEffects(f);
        return f;
    }

    private static readonly string[] _sides = ["Left of the messages", "Right of the messages"];

    /// <summary>What there is in the window, where it is, and how much room it takes.</summary>
    private Form Arrangement()
    {
        var f = new Form();
        Check(f, "Show _menu bar (Alt brings it out when it is hidden)", _p.ShowsMenuBar, v => _p.ShowsMenuBar = v);
        Check(f, "Sho_w topic bar", _p.ShowsTopic, v => _p.ShowsTopic = v);
        Number(f, "Lines of the topic (all of it _shows while you are in it)", _p.TopicLines, 1, 10, v => _p.TopicLines = v);
        Check(f, "Show stat_us bar", _p.ShowsStatusBar, v => _p.ShowsStatusBar = v);
        Number(f, "Show lag in the status bar only above, in hundredths of a second (0 for always)", _p.LeastLag, 0, 6000, v => _p.LeastLag = v);
        Choice(f, "Buffer _tabs", ["None", "Above the messages", "Below the messages"], (int)_p.ConversationTabs, v => _p.ConversationTabs = (TabPlace)Math.Max(0, v));
        Check(f, "Show buffe_r list", _p.ShowsConversations, v => _p.ShowsConversations = v);
        Choice(f, "Buffer _list is", _sides, (int)_p.TreeSide, v => _p.TreeSide = (Side)Math.Max(0, v));
        Number(f, "W_idth of the buffer list", _p.TreeWidth, 80, 1000, v => _p.TreeWidth = v);
        Choice(f, "_Buffers in the list", ["All", "Only unread, open and pinned ones"], (int)_p.TreeFilter, v => _p.TreeFilter = (TreeFilter)Math.Max(0, v));
        Choice(f, "_Nick list is", _sides, (int)_p.NickListSide, v => _p.NickListSide = (Side)Math.Max(0, v));
        Number(f, "Width _of the nick list", _p.NickListWidth, 60, 1000, v => _p.NickListWidth = v);
        Check(f, "_Hide lists while the window is too narrow for them", _p.HidesListsWhenNarrow, v => _p.HidesListsWhenNarrow = v);
        Number(f, "Lines of the message bo_x while it is empty", _p.BoxLinesAtLeast, 1, 30, v => _p.BoxLinesAtLeast = v);
        Number(f, "Most lines the message box _grows to", _p.BoxLines, 1, 30, v => _p.BoxLines = v);
        Check(f, "Button with _your nick beside the message box, for the mouse", _p.ShowsNickButton, v => _p.ShowsNickButton = v);
        Number(f, "Recent buffers in the menu of the tas_kbar button (0 for none)", _p.IconMenuBuffers, 0, 20, v => _p.IconMenuBuffers = v);
        if (Portable.IsPortable)
        {
            Check(f, "Have them in the menu in this _portable copy too, though Windows can remember their names on this computer", IconMenu.InPortable.Read(_p) == "on", v => IconMenu.InPortable.Write(_p, v ? "on" : "off"));
        }

        Check(f, "_Dialogs keep the size you give them", _p.KeepsDialogSizes, v => _p.KeepsDialogSizes = v);
        return f;
    }

    private readonly int[] _lineHeights;
    private ComboBox? _spacing;
    private ComboBox? _lineHeight;
    private Action? _followDensity;

    /// <summary>One choice for how much room everything has. It changes the settings behind it, and shows Custom when those are others.</summary>
    private void AddDensity(Form f)
    {
        string[] names = ["Compact", "Normal", "Relaxed", "Custom"];
        var density = f.AddChoice("S_pace", names, (int)Densities.Of(_p));
        var compact = Check(f, "Compact _lists and bars", _p.IsCompact, v => _p.IsCompact = v);
        var isApplying = false;
        density.SelectionChanged += (_, _) =>
        {
            if (isApplying || density.SelectedIndex is < 0 or (int)Density.Custom)
            {
                return;
            }

            var wanted = new Preferences();
            Densities.Apply(wanted, (Density)density.SelectedIndex);
            isApplying = true;
            _pages.Need("Messages", "Layout");
            _spacing!.SelectedIndex = (int)wanted.Spacing;
            _lineHeight!.SelectedIndex = Array.IndexOf(_lineHeights, wanted.LineHeight);
            compact.IsChecked = wanted.IsCompact;
            isApplying = false;
        };
        void Update()
        {
            if (!isApplying)
            {
                isApplying = true;
                density.SelectedIndex = (int)Densities.Of(new Preferences
                {
                    Spacing = _spacing is null ? _p.Spacing : (MessageSpacing)Math.Max(0, _spacing.SelectedIndex),
                    LineHeight = _lineHeight is null ? _p.LineHeight : _lineHeights[Math.Max(0, _lineHeight.SelectedIndex)],
                    IsCompact = compact.IsChecked == true,
                });
                isApplying = false;
            }
        }

        compact.Checked += (_, _) => Update();
        compact.Unchecked += (_, _) => Update();

        // The other fields are on a tab that can come later or have been there before.
        _followDensity = () =>
        {
            _spacing!.SelectionChanged += (_, _) => Update();
            _lineHeight!.SelectionChanged += (_, _) => Update();
            Update();
        };
        if (_spacing is not null)
        {
            _followDensity();
        }
    }

    // ---- Accessibility.

    private ComboBox? _zoom;

    private Form Vision()
    {
        var f = new Form();

        // The same setting as under Appearance, where others look for it. One follows the other.
        _pages.Need("Appearance", "Window");
        var zoom = f.AddChoice("_Zoom", _zoom!.Items.Cast<string>(), _zoom.SelectedIndex);
        zoom.SelectionChanged += (_, _) => _zoom.SelectedIndex = zoom.SelectedIndex;
        _zoom.SelectionChanged += (_, _) => zoom.SelectedIndex = _zoom.SelectedIndex;
        Tick(f, "_High contrast", _p.HasHighContrast, (p, v) => p.HasHighContrast = v);
        Tick(f, "Same _contrast for times and details as for messages", _p.HasFullContrast, (p, v) => p.HasFullContrast = v);
        Tick(f, "_Bold text for all messages", _p.HasBoldText, (p, v) => p.HasBoldText = v);
        Tick(f, "Sha_pes before nicks", _p.ShowsNickShapes, (p, v) => p.ShowsNickShapes = v);
        Check(f, "Thic_k focus outline", _p.HasThickFocus, v => _p.HasThickFocus = v);
        Check(f, "_Larger buttons and list rows", _p.HasLargeTargets, v => _p.HasLargeTargets = v);
        return f;
    }

    private Form Hearing()
    {
        var f = new Form();
        Check(f, "Sho_w sound names in the status bar", _p.ShowsSounds, v => _p.ShowsSounds = v);
        Check(f, "Show a _frame around the window for mentions and private messages", _p.FlashesWindow, v => _p.FlashesWindow = v);
        return f;
    }

    private Form Voice()
    {
        var f = new Form();
        Check(f, "_Use the fallback voice when no screen reader is running", _p.UsesWindowsVoice, v => _p.UsesWindowsVoice = v);
        _voice = WindowsVoice.Make();
        var names = _voice?.Names() ?? [];
        if (_p.Voice.Length > 0 && !names.Contains(_p.Voice, StringComparer.OrdinalIgnoreCase))
        {
            // Left as it is when the settings come from another computer.
            names = [.. names, _p.Voice];
        }

        var voices = names.Prepend("Default").ToArray();
        var which = Choice(f, "_Voice", voices, Math.Max(0, Array.FindIndex(voices, 1, n => n.Equals(_p.Voice, StringComparison.OrdinalIgnoreCase))), v => _p.Voice = v <= 0 ? "" : voices[v]);
        int[] steps = [0, 10, 20, 30, 40, 50, 60, 70, 80, 90, 100];
        var speed = Amount(f, "_Speed", steps, Percentage, _p.VoiceSpeed, v => _p.VoiceSpeed = v, out var speeds);
        var volume = Amount(f, "V_olume", steps, Percentage, _p.VoiceVolume, v => _p.VoiceVolume = v, out var volumes);
        var pitch = Amount(f, "_Pitch", steps, Percentage, _p.VoicePitch, v => _p.VoicePitch = v, out var pitches);
        var play = MakeButton("_Try the voice", () =>
        {
            // A new one, which has Windows' own choice again when that is chosen.
            _voice?.Dispose();
            _voice = WindowsVoice.Make();
            _voice?.Use(which.SelectedIndex <= 0 ? "" : voices[which.SelectedIndex], speeds[Math.Max(0, speed.SelectedIndex)], volumes[Math.Max(0, volume.SelectedIndex)],
                pitches[Math.Max(0, pitch.SelectedIndex)]);
            _voice?.Say("ann: hello, this is how messages sound", interrupts: true);
        });
        play.HorizontalAlignment = HorizontalAlignment.Left;
        f.Children.Add(play);
        Closed += (_, _) => _voice?.Dispose();
        return f;
    }

    private WindowsVoice? _voice;

    private Form NickList()
    {
        var f = new Form();
        Check(f, "Show _nick list", _p.ShowsPeople, v => _p.ShowsPeople = v);
        Percent(f, "Text _size", _partSizes, _p.NickListSize, (p, v) => p.NickListSize = v);
        Choice(f, "Ro_les (op, bot and so on)", ["None", "Signs, @ann", "Words, ann (op)", "Icons"], (int)_p.NickListRoles, v => _p.NickListRoles = (RoleStyle)v);
        var order = Choice(f, "_Order", ["By role, then by name", "By name", "Who spoke last first"], (int)_p.PeopleOrder, v => _p.PeopleOrder = (PeopleOrder)Math.Max(0, v));
        var headings = Check(f, "Name of each role _above its people", _p.HasRoleHeadings, v => _p.HasRoleHeadings = v);
        void ShowHeadings() => Form.Show(headings, order.SelectedIndex <= 0);
        order.SelectionChanged += (_, _) => ShowHeadings();
        ShowHeadings();
        Check(f, "Show how many _people there are above the list", _p.CountsPeople, v => _p.CountsPeople = v);
        Check(f, "_Dim people who are away", _p.DimsAway, v => _p.DimsAway = v);
        Check(f, "D_etails when the mouse points at a nick", _p.ShowsNickCards, v => _p.ShowsNickCards = v);
        return f;
    }

    /// <summary>How large a part of the window can be, in percent of the zoom.</summary>
    private static readonly int[] _partSizes = [50, 75, 90, 100, 110, 125, 150, 175, 200, 250, 300];

    private static string Percentage(int value) => (value / 100.0).ToString("P0", CultureInfo.CurrentCulture);

    private Form Notifications()
    {
        var f = new Form();
        var shows = _showsNotices = Check(f, "Show Windows _notifications", _p.ShowsNotifications, v => _p.ShowsNotifications = v);
        Check(f, "_Mentions and highlight words", _p.NotifiesMentions, v => _p.NotifiesMentions = v);
        Check(f, "_Private messages", _p.NotifiesPrivateMessages, v => _p.NotifiesPrivateMessages = v);
        Check(f, "When you are _kicked", _p.NotifiesKicks, v => _p.NotifiesKicks = v);
        Check(f, "When a _connection is lost", _p.NotifiesConnection, v => _p.NotifiesConnection = v);
        Check(f, "When a network is connected _again", _p.NotifiesReconnects, v => _p.NotifiesReconnects = v);
        Check(f, "Errors _from servers and connections", _p.NotifiesErrors, v => _p.NotifiesErrors = v);
        Check(f, "When a _login fails", _p.NotifiesFailedLogins, v => _p.NotifiesFailedLogins = v);
        Check(f, "When a file _transfer is over", _p.NotifiesFiles, v => _p.NotifiesFiles = v);
        Check(f, "_Reactions to your messages", _p.NotifiesReactions, v => _p.NotifiesReactions = v);
        Check(f, "Pop up even if a _screen reader has read the message", _p.PopsUpSpoken, v => _p.PopsUpSpoken = v);
        Check(f, "Notify me while AppleCat is in front too, for buffers that aren't open", _p.NotifiesInFront, v => _p.NotifiesInFront = v);
        Rest(f, shows);
        if (_app is { Networks.Count: > 0 } app)
        {
            var test = MakeButton("Sen_d a test notification", () => _ = Commands.RunOwnAsync(app, app.Current ?? app.Networks[0].Server, "notifications", "test"));
            test.HorizontalAlignment = HorizontalAlignment.Left;
            test.Margin = new Thickness(0, 0, 0, 8);
            f.Children.Add(test);
        }

        Check(f, "Flash the task_bar button", _p.FlashesTaskbar, v => _p.FlashesTaskbar = v);
        Check(f, "Show how many wait _on the taskbar button", _p.ShowsWaitingOnTaskbar, v => _p.ShowsWaitingOnTaskbar = v);
        return f;
    }

    private CheckBox? _showsNotices;

    private Form Friends()
    {
        // They are notifications too, and those can be off on their own tab.
        _pages.Need("Notifications", "Windows notifications");
        var f = new Form();
        CheckBox[] notices =
        [
            Check(f, "Notify me when fri_ends come online", _p.NotifiesFriends, v => _p.NotifiesFriends = v),
            Check(f, "Notify me when friends _go offline", _p.NotifiesFriendsGone, v => _p.NotifiesFriendsGone = v),
        ];
        void Follow() => Array.ForEach(notices, n => n.IsEnabled = _showsNotices!.IsChecked == true);
        _showsNotices!.Checked += (_, _) => Follow();
        _showsNotices.Unchecked += (_, _) => Follow();
        Follow();
        Number(f, "Check which friends are online every (minutes), on servers that don't tell", _p.FriendCheckMinutes, 1, 60, v => _p.FriendCheckMinutes = v);
        Number(f, "Check _whether friends are away every (minutes, 0 for never)", _p.FriendWhoisMinutes, 0, 1440, v => _p.FriendWhoisMinutes = v);
        return f;
    }

    private Form Quiet()
    {
        var f = new Form();
        Check(f, "Set me _away during Do not disturb", _p.QuietIsAway, v => _p.QuietIsAway = v);
        Check(f, "_Block Windows notifications during Do not disturb", _p.QuietStopsNotifications, v => _p.QuietStopsNotifications = v);
        Check(f, "Let _private messages through Do not disturb", _p.QuietAllowsPrivate, v => _p.QuietAllowsPrivate = v);
        Check(f, "Mute _sounds when Windows is set to Do not disturb", WindowsQuiet.Sounds.Read(_p) == "on", v => WindowsQuiet.Sounds.Write(_p, v ? "on" : "off"));
        Check(f, "Mute spee_ch when Windows is set to Do not disturb", WindowsQuiet.Speech.Read(_p) == "on", v => WindowsQuiet.Speech.Write(_p, v ? "on" : "off"));
        f.AddNote("Both also apply to presentations and full-screen programs. Answers to what you do are still spoken.");
        var hours = Text(f, "Turn it on every day in these hou_rs, such as 22:00-07:00 (blank for never)", _p.QuietHours, v => _p.QuietHours = v, static t => t.Length > 0 ? DoNotDisturb.WhyNotHours(t) : null);
        var nicks = f.AddText("Allowed _nicks, one per line", string.Join(Environment.NewLine, _p.QuietAllowed), hasLines: true);
        IfChanged(() => nicks.Text, v => _p.QuietAllowed = Lines(v));
        return f;
    }

    private Form SoundsPage()
    {
        var f = new Form();
        Check(f, "_Sounds", _p.PlaysSounds, v => _p.PlaysSounds = v);
        _volume = Amount(f, "_Volume", [10, 20, 30, 40, 50, 60, 70, 80, 90, 100], Percentage, _p.SoundVolume, v => _p.SoundVolume = v, out _volumes);
        Choice(f, "_Play message and event sounds for", ["Current buffer", "All buffers"], (int)_p.SoundPlace, v => _p.SoundPlace = (SoundPlace)Math.Max(0, v));
        Check(f, "Play sounds when AppleCat is in the bac_kground", _p.PlaysSoundsInBackground, v => _p.PlaysSoundsInBackground = v);
        Choice(f, "Pla_y the typing sound for", TypingChoices, (int)_p.TypingSound, v => _p.TypingSound = (TypingFrom)Math.Max(0, v));
        Check(f, "Play the typin_g sound when AppleCat is in the background", _p.PlaysTypingInBackground, v => _p.PlaysTypingInBackground = v);
        Check(f, "Play sounds of mentions and private messages in the buffer I'm _reading", _p.PlaysWhenReading, v => _p.PlaysWhenReading = v);
        Check(f, "Play sounds of _joins, parts and quits that aren't shown", _p.SoundsHiddenEvents, v => _p.SoundsHiddenEvents = v);
        var devices = SoundPlayer.Devices();
        devices = _p.SoundDevice.Length > 0 && !devices.Contains(_p.SoundDevice, StringComparer.OrdinalIgnoreCase) ? [.. devices, _p.SoundDevice] : devices;
        Choice(f, "Play sounds _on", ["Default device", .. devices], _p.SoundDevice.Length == 0 ? 0 : 1 + devices.ToList().FindIndex(d => d.Equals(_p.SoundDevice, StringComparison.OrdinalIgnoreCase)),
            v => _p.SoundDevice = v <= 0 ? "" : devices[v - 1]);
        Choice(f, "For _missed mentions and private messages, play", ["No sound", "One sound", "Every sound"], _p.PlaysEveryMissed ? 2 : _p.PlaysMissedSound ? 1 : 0, v =>
        {
            _p.PlaysEveryMissed = v == 2;
            _p.PlaysMissedSound = v != 0;
        });
        Number(f, "Messages count as missed when older _than (minutes)", _p.MissedMinutes, 0, 1440, v => _p.MissedMinutes = v);
        Number(f, "Repeat the so_und until read, every (minutes, 0 for never)", _p.RemindMinutes, 0, 1440, v => _p.RemindMinutes = v);
        Number(f, "Repeat the sound at most th_is many times (0 for until read)", _p.RemindTimes, 0, 100, v => _p.RemindTimes = v);
        return f;
    }

    private readonly RowList _people = new("People with a sound of their own") { Empty = "Nobody has a sound yet", Height = 220 };

    private Form SoundsOfPeople()
    {
        var f = new Form();
        _soundsOfPeople = [.. _p.SoundsOfPeople];
        f.Add("_People with a sound of their own", _people);
        FillPeople();
        _people.Chosen += row => ChangePerson(row as PersonSound);
        _people.Switches<PersonSound>(p => ((p with { IsPaused = false }).ToString(), !p.IsPaused), TurnPerson);
        _people.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Delete)
            {
                e.Handled = true;
                RemovePerson();
            }
        };
        var buttons = new WrapPanel { Margin = new Thickness(0, 0, 0, 12) };
        var add = MakeButton("A_dd…", () => ChangePerson(null));
        add.Margin = new Thickness(0);
        buttons.Children.Add(add);
        buttons.Children.Add(MakeButton("_Change…", () => WithPerson(ChangePerson)));
        buttons.Children.Add(MakeButton("_Remove", RemovePerson));
        buttons.Children.Add(MakeButton("Turn on or o_ff", TurnPerson));
        buttons.Children.Add(MakeButton("_Hear", () => WithPerson(p => HearSound(p.Sound))));
        buttons.Children.Add(MakeButton("Mana_ge people sounds…", ManagePeopleSounds));
        f.Children.Add(buttons);
        Check(f, "Play people's sounds from _every buffer, even when other sounds play only for the current one", _p.PersonSoundsEverywhere, v => _p.PersonSoundsEverywhere = v);
        Check(f, "Play people's sounds even where I _turned sounds off", _p.PersonSoundsWhereMuted, v => _p.PersonSoundsWhereMuted = v);
        Choice(f, "When one of them _mentions me, play", ["The mention sound", "Their sound", "Both"], (int)_p.PersonSoundsOnMention, v => _p.PersonSoundsOnMention = (MentionSound)Math.Max(0, v));
        var before = _soundsOfPeople.ToList();
        _apply.Add(() =>
        {
            if (!before.SequenceEqual(_soundsOfPeople))
            {
                _p.SoundsOfPeople = _soundsOfPeople;
            }
        });
        return f;
    }

    private List<PersonSound> _soundsOfPeople = [];

    private void FillPeople(PersonSound? at = null)
    {
        // A place is its number, so that a row that changes is told, and focus stays on it.
        _people.Refill(_soundsOfPeople, p => _soundsOfPeople.IndexOf(p));
        if (at is not null)
        {
            _people.FocusRow(at);
        }
    }

    private void WithPerson(Action<PersonSound> act)
    {
        if (_people.SelectedItem is PersonSound its)
        {
            act(its);
        }
        else
        {
            _say("Nobody is selected");
        }
    }

    private void ChangePerson(PersonSound? old)
    {
        var window = new PersonSoundWindow(this, old, "", _folder, _app?.Networks.Select(n => n.Title) ?? [], HearSound,
            its => _soundsOfPeople.Exists(p => p != old && p.IsAbout(its)) ? $"{its.Who} has a sound for that already. Change that one, or choose other places" : null);
        if (window.ShowDialog() != true || window.Its is not { } now)
        {
            return;
        }

        if (old is null)
        {
            _soundsOfPeople.Add(now);
        }
        else
        {
            _soundsOfPeople[_soundsOfPeople.IndexOf(old)] = now;
        }

        FillPeople(now);
    }

    private void RemovePerson() => WithPerson(gone =>
    {
        var at = _soundsOfPeople.IndexOf(gone);
        _soundsOfPeople.RemoveAt(at);
        _say($"{gone.Who} removed");
        FillPeople(_soundsOfPeople.Count == 0 ? null : _soundsOfPeople[Math.Min(at, _soundsOfPeople.Count - 1)]);
    });

    private void TurnPerson() => WithPerson(its =>
    {
        var now = its with { IsPaused = !its.IsPaused };
        _soundsOfPeople[_soundsOfPeople.IndexOf(its)] = now;
        FillPeople();
        if (!_people.IsKeyboardFocusWithin)
        {
            _say(now.ToString());
        }
    });

    /// <summary>As loud as is chosen here, or as before when nobody looked at that.</summary>
    private int Volume => _volume is null ? _p.SoundVolume : _volumes[Math.Max(0, _volume.SelectedIndex)];

    /// <summary>Plays one of AppleCat's sounds, or one of the user's, as loud as is chosen here.</summary>
    private void HearSound(string sound)
    {
        var volume = Volume;
        if (Sounds.All.FirstOrDefault(s => s.File.Equals(sound, StringComparison.OrdinalIgnoreCase) || s.Name.Equals(sound, StringComparison.OrdinalIgnoreCase)) is { } known)
        {
            _play(known.Event, SoundThemes.FilesOf(_folder, _theme, _files), volume);
        }
        else if (PersonSounds.FileOf(_folder, sound) is { } file)
        {
            _play(SoundEvent.Message, new Dictionary<SoundEvent, string> { [SoundEvent.Message] = file }, volume);
        }
        else
        {
            _say($"{sound} is gone");
        }
    }

    /// <summary>The sounds that people can have. What is done with them is done at once, as it is about files.</summary>
    private void ManagePeopleSounds()
    {
        new PeopleSoundsWindow(this, _folder, HearSound, _say,
            sound => _soundsOfPeople.Concat(_p.SoundsOfPeople).Where(p => Has(p, sound)).Select(p => p.Who),
            (sound, name) =>
            {
                // The file has its new name even when Settings is canceled, so what is saved gets it at once.
                OwnSounds.Rename(_folder, _p, sound, name);
                _soundsOfPeople = [.. _soundsOfPeople.Select(p => Has(p, sound) ? p with { Sound = name } : p)];
                _app?.SaveSoon();
                FillPeople();
            }).ShowDialog();

        static bool Has(PersonSound person, OwnSound sound) => person.Sound.Equals(sound.Name, StringComparison.OrdinalIgnoreCase);
    }

    private Form Floods()
    {
        var f = new Form();
        var limits = Check(f, "_Flood protection", _p.LimitsSounds, v => _p.LimitsSounds = v);
        Number(f, "Shortest time _between two of the same sound (milliseconds)", _p.SoundGap, 0, 5000, v => _p.SoundGap = v);
        Number(f, "Different sounds that may play _together", _p.SoundsTogether, 1, 20, v => _p.SoundsTogether = v);
        Number(f, "Shortest time between sounds of _mentions and private messages (milliseconds)", _p.AlertGap, 0, 5000, v => _p.AlertGap = v);
        Check(f, "_Always play important sounds", _p.AlwaysPlaysImportant, v => _p.AlwaysPlaysImportant = v);
        Check(f, "Mute mentions and private messages _during a flood of them", _p.QuietsFloods, v => _p.QuietsFloods = v);
        Number(f, "It is a flood aft_er this many mentions and private messages", _p.FloodCount, 1, 100, v => _p.FloodCount = v);
        Number(f, "_Seconds in which that many make a flood of mentions", _p.FloodSeconds, 1, 600, v => _p.FloodSeconds = v);
        Number(f, "_Quiet seconds that end a flood of mentions", _p.FloodLull, 1, 600, v => _p.FloodLull = v);
        Rest(f, limits);
        return f;
    }

    private readonly RowList _profiles = new("Sound profiles") { Height = 220 };
    private readonly TextBlock _profileName = new() { Margin = new Thickness(0, 0, 0, 8) };
    private bool _isFillingProfiles;

    /// <summary>Which sounds are on. The one that is selected is in use after OK.</summary>
    private Form Profiles()
    {
        // The events keep what is chosen here too, so they have to know what it was before.
        _pages.Need("Sounds", "Events");
        var f = new Form();
        f.Add("Sound _profile", _profiles);
        FillProfiles();
        _profiles.SelectionChanged += (_, _) =>
        {
            if (!_isFillingProfiles && _profiles.SelectedItem is SoundProfile profile)
            {
                SoundProfiles.Use(_sounds, profile.Name);
                FillSounds();
            }
        };
        var buttons = new WrapPanel();
        var save = MakeButton("_Save profile as…", SaveProfile);
        save.Margin = new Thickness(0);
        buttons.Children.Add(save);
        buttons.Children.Add(MakeButton("Re_name profile…", RenameProfile));
        buttons.Children.Add(MakeButton("_Remove profile", RemoveProfile));
        f.Children.Add(buttons);
        f.AddNote("The Events tab has every sound of this profile. Changing one of AppleCat's profiles there makes it Custom, and changing your own changes that.");
        f.Add("Sound _theme", _themes);
        FillThemes();
        _themes.SelectionChanged += (_, _) => _theme = (_themes.SelectedItem as ThemeEntry)?.Theme?.Id ?? "";
        var more = new WrapPanel();
        var add = MakeButton("_Add theme…", AddTheme);
        add.Margin = new Thickness(0);
        more.Children.Add(add);
        more.Children.Add(MakeButton("_Hear theme", HearTheme));
        more.Children.Add(MakeButton("Chec_k theme…", CheckTheme));
        more.Children.Add(MakeButton("Remo_ve theme", RemoveTheme));
        more.Children.Add(MakeButton("Save _your sounds as a theme…", SaveTheme));
        f.Children.Add(more);
        IfChanged(() => _theme, v => _p.SoundTheme = v);
        return f;
    }

    private void FillProfiles()
    {
        _isFillingProfiles = true;
        _profiles.Refill(SoundProfiles.List(_sounds), p => p.Name);
        var now = SoundProfiles.Current(_sounds).Name;
        _profiles.SelectedItem = _profiles.Rows<SoundProfile>().FirstOrDefault(p => p.Name == now);
        _isFillingProfiles = false;
    }

    private void SaveProfile()
    {
        if (AskWindow.For(this, "Save sound profile", "_Name", "", t => SoundProfiles.WhyNot(_sounds, t, now: "")) is { } name)
        {
            SoundProfiles.Save(_sounds, name.Trim());
            ShowProfile($"{name.Trim()} saved");
        }
    }

    private void RenameProfile() => WithOwnProfile("renamed", old =>
    {
        if (AskWindow.For(this, "Rename sound profile", "_Name", old, t => SoundProfiles.WhyNot(_sounds, t, old)) is { } name && name.Trim() != old)
        {
            SoundProfiles.Rename(_sounds, old, name.Trim());
            ShowProfile($"Renamed to {name.Trim()}");
        }
    });

    private void RemoveProfile() => WithOwnProfile("removed", old =>
    {
        if (AgreesToRemove($"Remove the sound profile {old}?"))
        {
            SoundProfiles.Rename(_sounds, old, null);
            ShowProfile($"{old} removed. {SoundProfiles.Current(_sounds).Name} is selected");
        }
    });

    private void WithOwnProfile(string what, Action<string> act)
    {
        if (_profiles.SelectedItem is SoundProfile { IsOwn: true } own)
        {
            act(own.Name);
        }
        else
        {
            _say($"Only your own profiles can be {what}");
        }
    }

    private void ShowProfile(string done)
    {
        FillProfiles();
        FillSounds();
        _say(done);
    }

    private Form SoundEvents()
    {
        var f = new Form();
        f.Add("Sound _events", _soundList);
        _soundList.Chosen += _ => TurnSound();
        _soundList.Switches<SoundEntry>(e => (e.Name, e.IsOn), TurnSound);
        FillSounds();
        _profileName.SetResourceReference(TextBlock.ForegroundProperty, Theme.Dim);
        f.Children.Add(_profileName);
        var buttons = new WrapPanel();
        var turn = MakeButton("_Turn on or off", TurnSound);
        turn.Margin = new Thickness(0);
        buttons.Children.Add(turn);
        buttons.Children.Add(MakeButton("_Hear", () => WithSound(s => _play(s, SoundThemes.FilesOf(_folder, _theme, _files), Volume))));
        buttons.Children.Add(MakeButton("_Choose file…", ChooseSound));
        buttons.Children.Add(MakeButton("Reset to _default", () => WithSound(s =>
        {
            _files.Remove(s);
            RefillSounds("Default sound for " + Sounds.Of(s).Name);
        })));
        buttons.Children.Add(MakeButton("_All on", () => TurnAll(true)));
        buttons.Children.Add(MakeButton("All _off", () => TurnAll(false)));
        f.Children.Add(buttons);
        var before = new SoundChoice(_sounds);
        var files = _files.ToList();
        _apply.Add(() =>
        {
            if (before.SoundProfile != _sounds.SoundProfile || !before.SoundSwitches.SequenceEqual(_sounds.SoundSwitches)
                || before.OwnSoundProfiles.Count != _sounds.OwnSoundProfiles.Count
                || before.OwnSoundProfiles.Any(p => !_sounds.OwnSoundProfiles.TryGetValue(p.Key, out var sounds) || !sounds.SequenceEqual(p.Value)))
            {
                _sounds.ApplyTo(_p);
            }

            if (!files.SequenceEqual(_files))
            {
                _p.SoundFiles = _files;
            }
        });
        return f;
    }

    private readonly string _folder;
    private readonly RowList _themes = new("Sound themes") { Height = 160 };
    private string _theme;

    /// <summary>The themes. Adding and removing one is done at once, choosing one with OK.</summary>
    private void FillThemes()
    {
        var all = SoundThemes.List(_folder).Select(t => new ThemeEntry(t)).Prepend(new ThemeEntry(null)).ToList();
        var wanted = _theme;
        _themes.Refill(all, t => t.Theme?.Id ?? "");
        _themes.SelectedIndex = Math.Max(0, all.FindIndex(t => t.Theme?.Id == wanted));
    }

    private void AddTheme()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog { Title = "Add a sound theme", Filter = "Sound themes|*.zip" };
        if (!dialog.Ask(this))
        {
            return;
        }

        try
        {
            var added = SoundThemes.Add(_folder, dialog.FileName);
            _theme = added.Id;
            FillThemes();
            _themes.FocusRow();
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException)
        {
            MessageBox.Show(this, SoundPicker.Reason(e.Message), "Sound theme", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    /// <summary>For whoever makes one: what is missing, misnamed or too loud.</summary>
    private void CheckTheme()
    {
        if ((_themes.SelectedItem as ThemeEntry)?.Theme is not { } theme)
        {
            MessageBox.Show(this, "These are AppleCat's own sounds. Choose a theme that you added.", "Sound theme", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        new TextWindow(this, $"Check of {theme.Name}", string.Join(Environment.NewLine, SoundThemeCheck.Of(SoundThemes.FolderOf(_folder, theme)).Select(l => l + ".")), false).ShowDialog();
    }

    /// <summary>Plays a sound that the theme has, and most of them have a mention.</summary>
    private void HearTheme()
    {
        var files = (_themes.SelectedItem as ThemeEntry)?.Theme?.Files;
        var sound = files is null || files.ContainsKey(SoundEvent.Mention) ? SoundEvent.Mention : files.Keys.Min();
        _play(sound, files ?? System.Collections.Immutable.ImmutableDictionary<SoundEvent, string>.Empty, Volume);
    }

    private void RemoveTheme()
    {
        if ((_themes.SelectedItem as ThemeEntry)?.Theme is not { } theme)
        {
            _say("AppleCat's own sounds can't be removed");
            return;
        }

        if (!ChoiceWindow.Agrees(this, $"Remove {theme.Title}?", "Sound theme", "_Remove theme"))
        {
            return;
        }

        try
        {
            SoundThemes.Remove(_folder, theme);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, e.Message, "Sound theme", MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        _theme = "";
        FillThemes();
        _themes.FocusRow();
    }

    private void SaveTheme()
    {
        var files = SoundThemes.FilesOf(_folder, _theme, _files);
        if (files.Count == 0)
        {
            MessageBox.Show(this, "Choose your own files on the Events tab first.", "Sound theme", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (AskWindow.For(this, "Save sound theme", "_Name", "", "_Author", static n => n.Length is 0 or > SoundThemes.LongestName ? $"Type a name of up to {SoundThemes.LongestName} characters" : null) is not var (name, author))
        {
            return;
        }

        var dialog = new Microsoft.Win32.SaveFileDialog { Title = "Save sound theme", Filter = "Sound themes|*.zip", FileName = string.Concat(name.Split(Path.GetInvalidFileNameChars())) + ".zip" };
        if (!dialog.Ask(this))
        {
            return;
        }

        try
        {
            SoundThemes.Make(dialog.FileName, name, author, "", files);
            _say($"Theme saved with {files.Count} sounds");
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, e.Message, "Sound theme", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private sealed record ThemeEntry(SoundTheme? Theme)
    {
        public override string ToString() => Theme is null ? "AppleCat"
            : $"{Theme.Title}, {Theme.Files.Count} sounds{(Theme.Description.Length > 0 ? ". " + Theme.Description : "")}";
    }

    private void WithSound(Action<SoundEvent> act)
    {
        if (_soundList.SelectedItem is SoundEntry entry)
        {
            act(entry.Info.Event);
        }
    }

    private bool IsOn(SoundInfo info) => SoundProfiles.IsOn(_sounds, info.Event);

    private void FillSounds()
    {
        _soundList.Refill([.. Sounds.All.Select(i => new SoundEntry(i, IsOn(i), _files.GetValueOrDefault(i.Event)))], e => e.Info.Event);
        _profileName.Text = $"Profile: {SoundProfiles.Current(_sounds).Name}";
    }

    /// <summary>Shows what changed. The list tells a changed row by itself, and a button needs words.</summary>
    private void RefillSounds(string done)
    {
        var before = _profileName.Text;
        FillSounds();
        FillProfiles();
        var profile = _profileName.Text == before ? "" : _profileName.Text;
        if (!_soundList.IsKeyboardFocusWithin)
        {
            _say(profile.Length > 0 ? $"{done}. {profile}" : done);
        }
        else if (profile.Length > 0)
        {
            _say(profile);
        }
    }

    private void TurnSound() => WithSound(sound =>
    {
        var info = Sounds.Of(sound);
        SoundProfiles.Turn(_sounds, sound, !IsOn(info));
        RefillSounds($"{info.Name} {(IsOn(info) ? "on" : "off")}");
    });

    private void TurnAll(bool isOn)
    {
        SoundProfiles.TurnAll(_sounds, isOn);
        RefillSounds("All sounds " + (isOn ? "on" : "off"));
    }

    private void ChooseSound() => WithSound(sound =>
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Sound for " + Sounds.Of(sound).Name,
            Filter = $"Sounds|{string.Join(';', OwnSounds.Kinds.Select(k => "*." + k))}|All files|*.*",
        };
        if (!dialog.Ask(this))
        {
            return;
        }

        if (!OwnSounds.IsSound(dialog.FileName))
        {
            MessageBox.Show(this, $"Sounds can be {Phrases.Join(OwnSounds.Kinds)} files, which play on every system.", "Sound", MessageBoxButton.OK, MessageBoxImage.Warning);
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
        RefillSounds($"{Path.GetFileName(dialog.FileName)} for {Sounds.Of(sound).Name}");
    });

    private sealed record SoundEntry(SoundInfo Info, bool IsOn, string? File)
    {
        public string Name => Describe("");

        public override string ToString() => Describe(IsOn ? ", on" : ", off");

        private string Describe(string state) => $"{Info.Name}{state}{(File is null ? "" : ", " + Path.GetFileName(File))}. {Info.Group}";
    }

    private Form DefaultMessages()
    {
        var f = new Form();
        Text(f, "_Quit message", _p.QuitMessage, v => _p.QuitMessage = v);
        Text(f, "_Part message", _p.PartMessage, v => _p.PartMessage = v);
        Text(f, "_Kick message", _p.KickMessage, v => _p.KickMessage = v);
        AddVariables(f);
        string[] shown = ["VERSION", "TIME", "USERINFO", "FINGER"];
        foreach (var (name, label) in shown.Zip(["_VERSION reply (blank for none)", "_TIME reply, such as $Z (blank for none)", "_USERINFO reply (blank for none)", "_FINGER reply (blank for none)"]))
        {
            Text(f, label, _p.CtcpReplies.GetValueOrDefault(name) ?? "", v => _p.CtcpReplies = _p.CtcpReplies.SetItem(name, v));
        }

        var others = f.AddText("_Other CTCP replies, one per line, such as SOURCE example.org", CtcpText.Write(_p.CtcpReplies.RemoveRange(shown)), hasLines: true);
        IfChanged(() => others.Text, v => _p.CtcpReplies = CtcpText.Read(v).SetItems(_p.CtcpReplies.Where(r => shown.Contains(r.Key))));
        return f;
    }

    private Form GoingAway()
    {
        var f = new Form();
        Text(f, "_Away message", _p.AwayMessage, v => _p.AwayMessage = v);
        Text(f, "Away m_essage when AppleCat marks me away (blank for the same)", _p.AutoAwayMessage, v => _p.AutoAwayMessage = v);
        Text(f, "_Nick while I'm away, such as $N|away (blank to keep mine)", _p.AwayNick, v => _p.AwayNick = string.Concat(v.Where(c => !char.IsWhiteSpace(c))));
        Number(f, "Mark me away after (_minutes without keyboard or mouse, 0 for never)", _p.AutoAwayMinutes, 0, 1440, v => _p.AutoAwayMinutes = v);
        Check(f, "Mark me away while the computer is _locked", _p.IsAwayWhenLocked, v => _p.IsAwayWhenLocked = v);
        Check(f, "Mark me away automatically on _bouncers too", _p.AutoAwayOnBouncers, v => _p.AutoAwayOnBouncers = v);
        Check(f, "Mark me back when I _send a message", _p.ReturnsOnWriting, v => _p.ReturnsOnWriting = v);
        Text(f, "What chosen channels are told when I _go away", _p.AwayNews, v => _p.AwayNews = v);
        Text(f, "What chosen channels are told when I come bac_k", _p.BackNews, v => _p.BackNews = v);
        Number(f, "Tell a channel again that I'm away after (minutes, 0 for every time)", _p.AwayNewsGapMinutes, 0, 1440, v => _p.AwayNewsGapMinutes = v);
        f.AddNote("No channel is told until you choose it: in its settings (Alt+Enter), or with /awaytell there.");
        AddVariables(f);
        return f;
    }

    private Form AwayAnswers()
    {
        var f = new Form();
        Check(f, "Answer _private messages while I'm away, once for each person", _p.AnswersWhenAway, v => _p.AnswersWhenAway = v);
        Text(f, "Ans_wer", _p.AwayAnswer, v => _p.AwayAnswer = v);
        Number(f, "Answer the same person _again after (minutes, 0 for once until I'm back)", _p.AwayAnswerAgainMinutes, 0, 1440, v => _p.AwayAnswerAgainMinutes = v);
        Number(f, "_Most people to answer in a short time", _p.AwayAnswersAtMost, 1, 100, v => _p.AwayAnswersAtMost = v);
        Number(f, "_Seconds that count as a short time for answers", _p.AwayAnswerSpanSeconds, 1, 3600, v => _p.AwayAnswerSpanSeconds = v);
        Number(f, "Answer only messages _newer than (minutes)", _p.AwayAnswerNewerThanMinutes, 1, 1440, v => _p.AwayAnswerNewerThanMinutes = v);
        f.AddNote("Someone who isn't answered because of these limits is when they write again.");
        AddVariables(f);
        return f;
    }

    private void AddVariables(Form form, bool hasPlace = true) => form.AddVariables(_app?.AllVariables ?? Variables.All, hasPlace);

    /// <summary>Opens at a page.</summary>
    internal void Show(string? page) => _pages.Open(page ?? "");

    private Form Encryption()
    {
        var f = new Form();
        Choice(f, "_OTR requests", ["Accept from verified nicks, ask about others", "Accept all", "Ignore all"], (int)_p.OtrAnswer, v => _p.OtrAnswer = (OtrAnswer)v);
        Check(f, "_Save encrypted messages, as text that anyone with your files can read", _p.KeepsEncrypted, v => _p.KeepsEncrypted = v);
        Check(f, "Show the text of encrypted messages in _notifications", _p.NotifiesEncrypted, v => _p.NotifiesEncrypted = v);
        Check(f, "Let scripts and _plugins read encrypted buffers", _p.ScriptsReadEncrypted, v => _p.ScriptsReadEncrypted = v);
        Check(f, "Read FiSH messages in the older, weaker _ECB form", _p.ReadsFishEcb, v => _p.ReadsFishEcb = v);
        var keys = _app?.Networks.Where(n => n.Otr.Fingerprint.Length > 0).Select(n => $"{n.Title}: {n.Otr.Fingerprint}").ToList() ?? [];
        var own = f.AddText("Your OTR _fingerprints", keys.Count > 0 ? string.Join(Environment.NewLine, keys) : "None yet. A key is made with your first OTR chat", hasLines: true);
        own.IsReadOnly = true;
        if (_app?.PasswordChoice is { } secrets)
        {
            // This isn't among the settings, and a new password for it is asked for when this window has closed.
            Choice(f, "Secret _storage", [.. secrets.Choices.Select(c => c.Label)], (int)secrets.Storage, v => _ = _app.ChoosePasswordsAsync(v));
        }

        return f;
    }

    private Form History()
    {
        var f = new Form();
        Check(f, "_Save message history", _p.KeepsHistory, v => _p.KeepsHistory = v);
        _history = Amount(f, "Keep _history for", [0, 7, 14, 30, 90, 365, 730], static d => d switch
        {
            0 => "Forever",
            7 => "1 week",
            14 => "2 weeks",
            30 => "1 month",
            90 => "3 months",
            365 => "1 year",
            730 => "2 years",
            _ => $"{d} days",
        }, _p.HistoryDays, _ => { }, out _days);
        Check(f, "Save _joins, parts, quits and other events", _p.KeepsEvents, v => _p.KeepsEvents = v);
        _eventDays = Number(f, "Keep joins, parts and other _events for (days, 0 for as long as messages)", _p.EventDays, 0, 36500, _ => { });
        _megabytes = Number(f, "Largest history (_megabytes, 0 for no limit)", _p.HistoryMegabytes, 0, 1000000, _ => { });
        Choice(f, "_When a chat or channel is closed", ["Keep its history", "Delete its history", "Ask"], (int)_p.ClosedHistory, v => _p.ClosedHistory = (ClosedHistory)Math.Max(0, v));
        Check(f, "Load only messages when going bac_k, without joins, parts and quits", _p.LoadsOnlyMessages, v => _p.LoadsOnlyMessages = v);
        Number(f, "Messages to _get from the server after being away (for each buffer, 0 for none)", _p.HistoryFetch, 0, 10000, v => _p.HistoryFetch = v);
        Number(f, "_Lines to keep in each open buffer", _p.ScrollbackLines, 200, 100000, v => _p.ScrollbackLines = v);
        return f;
    }

    private Form Logs()
    {
        var f = new Form();
        Check(f, "_Log to text files", _p.WritesLogs, v => _p.WritesLogs = v);
        Folder(f, @"Log _folder (blank for Documents\AppleCat logs)", _p.LogFolder, v => _p.LogFolder = v);
        LogNames(f);
        Number(f, "Start a new file after (M_B, 0 for no limit)", _p.LogMegabytes, 0, 10000, v => _p.LogMegabytes = v);
        _logDays = Number(f, "Delete log files not written to for (d_ays, 0 for never)", _p.LogDays, 0, 36500, _ => { });
        Text(f, "_Timestamp format (blank for none)", _p.LogTime, v => _p.LogTime = v, LogStyle.WhyNotTime);
        LevelsField(f, "Logged le_vels", _p.LogLevels, v => _p.LogLevels = v);
        Check(f, "Log se_rver messages", _p.LogsNetworks, v => _p.LogsNetworks = v);
        Check(f, "Log _color and formatting codes", _p.LogsFormatting, v => _p.LogsFormatting = v);
        Check(f, "Log _markers for open, close and day changes", _p.LogsMarks, v => _p.LogsMarks = v);
        var extra = f.AddText("More logs, _one per line, such as mentions.log HILIGHT", string.Join(Environment.NewLine, _p.ExtraLogs), hasLines: true);
        _checks.Add((extra, t => Lines(t).Select(l => ExtraLog.Read(l, out var problem) is null ? $"{l}: {problem}" : null).FirstOrDefault(p => p is not null)));
        IfChanged(() => extra.Text, v => _p.ExtraLogs = Lines(v));
        return f;
    }

    /// <summary>How the text logs are split up. The common ways are lists, and any other is a name with words in braces.</summary>
    private void LogNames(Form f)
    {
        var way = LogStyle.WayOf(_p.LogName);
        var split = f.AddChoice("Separate log f_iles for each", ["Buffer", "Network", "None (everything in one file)", "Custom"], way is null ? 3 : (int)way.Value.Split);
        var period = f.AddChoice("Start a _new file", ["Never", "Yearly", "Monthly", "Weekly", "Daily", "Hourly"], (int)(way?.Period ?? LogPeriod.Never));
        var folders = f.AddChoice("Fol_ders", ["One per network", "One per network and buffer", "None"], (int)(way?.Folders ?? LogFolders.Network));
        var name = f.AddText($"File name _pattern, with {LogStyle.AllWords}", _p.LogName);
        var example = f.AddText("E_xample", "");
        example.IsReadOnly = true;
        bool IsOwn() => split.SelectedIndex == 3;
        string Name() => IsOwn() ? name.Text.Trim() : LogStyle.NameFor((LogSplit)split.SelectedIndex, (LogPeriod)period.SelectedIndex, (LogFolders)folders.SelectedIndex);
        void Changed()
        {
            Form.Show(period, !IsOwn());
            Form.Show(folders, !IsOwn() && split.SelectedIndex != (int)LogSplit.None);
            Form.Show(name, IsOwn());
            example.Text = LogStyle.WhyNotName(Name()) ?? new LogStyle("", Name()).PathOf("Libera", "#cats", DateTimeOffset.Now);
        }

        var previous = way?.Split ?? LogSplit.Conversation;
        split.SelectionChanged += (_, _) =>
        {
            // One's own starts from what was chosen before it.
            if (!IsOwn())
            {
                previous = (LogSplit)split.SelectedIndex;
            }
            else if (LogStyle.WayOf(name.Text.Trim()) is not null)
            {
                name.Text = LogStyle.NameFor(previous, (LogPeriod)period.SelectedIndex, (LogFolders)folders.SelectedIndex);
            }

            Changed();
        };
        period.SelectionChanged += (_, _) => Changed();
        folders.SelectionChanged += (_, _) => Changed();
        name.TextChanged += (_, _) => Changed();
        Changed();
        _checks.Add((name, t => IsOwn() ? LogStyle.WhyNotName(t.Trim()) : null));
        IfChanged(Name, v => _p.LogName = v);
    }

    private Form Files()
    {
        var f = new Form();
        Folder(f, "Download _folder (blank for Downloads)", _p.FileFolder, v => _p.FileFolder = v);
        Check(f, "_Let others offer me files", _p.TakesFileOffers, v => _p.TakesFileOffers = v);
        Check(f, "_Encrypt DCC files and chats you start", _p.EncryptsDcc, v => _p.EncryptsDcc = v);
        Choice(f, "DCC _send mode", ["Automatic", "Active (they connect to you)", "Passive (you connect to them)"], (int)_p.FileWay, v => _p.FileWay = (FileWay)Math.Max(0, v));
        Text(f, "DCC _ports, such as 5000-5010 (blank for any)", _p.FilePorts, v => _p.FilePorts = v,
            static t => t.Length > 0 && FileTransfers.Ports(t) is null ? "Type ports from 1024 to 65535, such as 5000-5010" : null);
        Text(f, "DCC IP _address (blank for automatic)", _p.FileAddress, v => _p.FileAddress = v,
            static t => t.Length > 0 && !System.Net.IPAddress.TryParse(t, out _) ? "Type an address in numbers, such as 203.0.113.5" : null);
        return f;
    }

    private Form UploadPage()
    {
        var f = new Form();
        string[] words = [.. UploadSite.Known, .. UploadSite.Programs, "", UploadSite.None];
        var another = words.Length - 2;
        var (program, address) = UploadSite.Split(_p.UploadSite);
        var at = address is "" or UploadSite.None ? words.Length - 1 : Array.FindIndex(words, w => w.Equals(program ?? address, StringComparison.OrdinalIgnoreCase)) is >= 0 and var known ? known : another;
        var site = f.AddChoice("_Upload site, for networks that take no files", UploadSite.Choices, at);
        bool IsOwn() => site.SelectedIndex >= UploadSite.Known.Count && site.SelectedIndex <= another;
        var own = f.AddText("_Address of the site, which starts with https://", IsOwn() ? address : "");
        string Typed(string typed) => !IsOwn() ? words[Math.Max(0, site.SelectedIndex)] : $"{words[site.SelectedIndex]} {typed.Trim()}".Trim();
        _checks.Add((own, t => !IsOwn() ? null : t.Trim().Length == 0 ? "Type an address that starts with https://" : UploadSite.WhyNot(Typed(t))));
        IfChanged(() => Typed(own.Text) is var typed && typed == UploadSite.None ? "" : typed, v => _p.UploadSite = v);
        var kept = _app?.Secrets.Find(Secrets.UploadKey);
        var shown = UploadSite.KeyFor(_p.UploadSite, kept) ?? "";
        var key = f.AddPassword("Your _key for the site (blank for none)", shown);
        _apply.Add(() =>
        {
            if (key.Password.Trim() != shown)
            {
                _app?.Secrets.Keep(Secrets.UploadKey, UploadSite.ToKeep(Typed(own.Text), key.Password));
            }
        });
        var field = Text(f, "What the site calls the _file in its form", _p.UploadField, v => _p.UploadField = v);
        var headers = Text(f, "_Headers, such as Authorization: Bearer {key}", _p.UploadHeaders, v => _p.UploadHeaders = v, t => site.SelectedIndex == another ? UploadSite.WhyNotHeaders(t) : null);
        var fields = Text(f, "More f_ields of the form, such as expires=24", _p.UploadFields, v => _p.UploadFields = v, t => site.SelectedIndex == another ? UploadSite.WhyNotFields(t) : null);
        var link = Text(f, "Where the _link is in the answer, such as data.url (blank for the first link in it)", _p.UploadLink, v => _p.UploadLink = v, t => site.SelectedIndex == another ? UploadSite.WhyNotLink(t) : null);
        void Changed()
        {
            Form.Show(own, IsOwn());
            Form.Show(key, site.SelectedIndex != words.Length - 1 && !words[Math.Max(0, site.SelectedIndex)].Equals("0x0", StringComparison.Ordinal));
            foreach (var box in new[] { field, headers, fields, link })
            {
                Form.Show(box, site.SelectedIndex == another);
            }

            // A key is for one site, so another one starts without it.
            if (key.Password.Trim() == shown)
            {
                key.Password = shown = UploadSite.KeyFor(Typed(own.Text), kept) ?? "";
            }
        }

        site.SelectionChanged += (_, _) => Changed();
        Changed();
        Check(f, "Always use my upload _site, even if the server takes files", _p.UploadsToSiteFirst, v => _p.UploadsToSiteFirst = v);
        Check(f, "_Remove hidden data from JPEG, PNG and GIF pictures you upload, and ask about others that have it", _p.CleansPictures, v => _p.CleansPictures = v);
        var import = MakeButton("I_mport a ShareX file…", () =>
        {
            var picker = new Microsoft.Win32.OpenFileDialog { Title = "Import a ShareX file", Filter = $"ShareX file|*{ShareXSite.Ending}|All files|*.*" };
            if (!picker.Ask(this))
            {
                return;
            }

            try
            {
                var its = ShareXSite.Open(picker.FileName);
                site.SelectedIndex = another;
                (own.Text, field.Text, headers.Text, fields.Text, link.Text) = (its.Address, its.Field, its.Headers, its.Fields, its.Link);

                // Saved also when it is the same key as before, since it is for this site now.
                (shown, key.Password) = ("\0", its.Key);
                MessageBox.Show(this, $"{its.Says}.\n\nChoose OK in Settings to use it.", Title, MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                MessageBox.Show(this, e.Message + ".", Title, MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        });
        import.HorizontalAlignment = HorizontalAlignment.Left;
        import.Margin = new Thickness(0, 0, 0, 8);
        f.Children.Add(import);
        f.AddNote("The site gets each file you upload there, and sees your address, or that of your proxy. The key goes to that site only, and is kept with your passwords. What you send to catbox.moe without a key can't be deleted later. Many sites give you a ShareX file with all of this in it.");
        return f;
    }

    // ---- Privacy and security.

    private Form LinkGuarding()
    {
        var f = new Form();
        Check(f, "_Ask before opening links that may be fake", _p.GuardsLinks, v => _p.GuardsLinks = v);
        var trusted = f.AddText("Sites to _trust, one per line, such as example.org", string.Join(Environment.NewLine, _p.TrustedSites), hasLines: true);
        IfChanged(() => trusted.Text, v => _p.TrustedSites = Lines(v));
        var unwanted = f.AddText("Sites to a_lways ask about, one per line", string.Join(Environment.NewLine, _p.UnwantedSites), hasLines: true);
        IfChanged(() => unwanted.Text, v => _p.UnwantedSites = Lines(v));
        Check(f, "Make _e-mail addresses links", _p.LinksMail, v => _p.LinksMail = v);
        Check(f, "Look up the titles of lin_ks in new messages", _p.ShowsLinkTitles, v => _p.ShowsLinkTitles = v);
        Check(f, "Show the _pictures of links in new messages", _p.ShowsLinkPictures, v => _p.ShowsLinkPictures = v);
        Number(f, "Largest _width of link pictures, in pixels", _p.LinkPictureWidth, 80, 1200, v => _p.LinkPictureWidth = v);
        Check(f, "Show the title and picture of a page while the mouse p_oints at its link", _p.ShowsLinkCards, v => _p.ShowsLinkCards = v);
        f.AddNote("For titles and pictures, the sites of the links see your address, or that of your proxy. Without this, the menu of a message can still look up its link or show its picture.");
        return f;
    }

    private Form Spam()
    {
        var f = new Form();
        Check(f, "Warn _about people who pass for NickServ or a friend, or want you to type a dangerous command", _p.WarnsOfScams, v => _p.WarnsOfScams = v);
        var guard = Check(f, "_Spam protection: show spam without speech, sounds or notifications", _p.GuardsSpam, v => _p.GuardsSpam = v);
        Check(f, "Hi_de spam completely", _p.HidesSpam, v => _p.HidesSpam = v);
        Number(f, "It is spam when the same text comes this many _times", _p.SpamRepeats, 2, 50, v => _p.SpamRepeats = v);
        Number(f, "Seconds in which repeated text counts as spa_m", _p.SpamSeconds, 5, 3600, v => _p.SpamSeconds = v);
        Number(f, "It is spam when a message _names this many people in the channel (0 for no limit)", _p.SpamNames, 0, 100, v => _p.SpamNames = v);
        Number(f, "_Ignore who sent spam for this many minutes (0 for not at all)", _p.SpamIgnoreMinutes, 0, 10080, v => _p.SpamIgnoreMinutes = v);
        Rest(f, guard);
        f.AddNote("Messages from friends, people with a status in the channel and people you have written to are never spam. Caught spam in the Tools menu, or /spam, lists what was caught.");
        LevelsField(f, "Ignore whoever _floods you with these", _p.AutoIgnoreLevels, v => _p.AutoIgnoreLevels = v);
        Number(f, "Minutes to ignore someone _who floods", _p.AutoIgnoreMinutes, 1, 10080, v => _p.AutoIgnoreMinutes = v);
        Number(f, "It is a flood after m_ore than this many messages of a kind", _p.AutoIgnoreLines, 1, 100, v => _p.AutoIgnoreLines = v);
        Number(f, "Seconds in which a flood is _counted", _p.AutoIgnoreSeconds, 1, 600, v => _p.AutoIgnoreSeconds = v);
        f.AddNote("Nothing in the field for who floods you turns it off. Good ones are MSGS, NOTICES, CTCPS and INVITES, and PUBLIC for messages in channels. Friends, people with a status in the channel and people you have written to are never ignored for it. AppleCat tells you when it ignores someone.");
        return f;
    }

    private Form Private()
    {
        var f = new Form();
        Check(f, "Sen_d typing notifications", _p.SendsTyping, v => _p.SendsTyping = v);
        Check(f, "Send and show _read receipts in private chats", _p.SendsReadReceipts, v => _p.SendsReadReceipts = v);
        Check(f, "Have the server hold back private messages from people you _ignore, if it can", _p.IgnoresOnServer, v => _p.IgnoresOnServer = v);
        Check(f, "_Offer to log in when NickServ asks who you are", _p.OffersLogin, v => _p.OffersLogin = v);
        return f;
    }

    private Form NumberPage()
    {
        var f = new Form();
        string[] held = ["Alt", "Ctrl", "Alt+Shift", "Ctrl+Shift", "None"];
        void Does(string label, MessageAction now, Action<MessageAction> keep) => Choice(f, label, [.. MessageActions.Names], (int)now, v => keep((MessageAction)Math.Max(0, v)));
        var conversations = Choice(f, "_Go to buffers with a number and", held, (int)_p.ConversationKeys, v => _p.ConversationKeys = (NumberKeys)Math.Max(0, v));
        var next = Choice(f, "Go to _buffers 11 to 20 with a number and", held, (int)_p.MoreConversationKeys, v => _p.MoreConversationKeys = (NumberKeys)Math.Max(0, v));
        var messages = Choice(f, "The newest _messages with a number and", held, (int)_p.MessageKeys, v => _p.MessageKeys = (NumberKeys)Math.Max(0, v));
        Check(f, "/3 goes to buffer 3, an_d so on", _p.HasNumberCommands, v => _p.HasNumberCommands = v);
        Does("Newest messages, p_ressed once", _p.MessageOnce, v => _p.MessageOnce = v);
        Does("Newest messages, pressed _twice", _p.MessageTwice, v => _p.MessageTwice = v);
        Does("Newest messages, pressed three t_imes", _p.MessageThrice, v => _p.MessageThrice = v);
        var more = Choice(f, "Second set of keys for the newest messages, _a number and", held, (int)_p.OtherMessageKeys, v => _p.OtherMessageKeys = (NumberKeys)Math.Max(0, v));
        Does("Second set, pressed _once", _p.OtherMessageOnce, v => _p.OtherMessageOnce = v);
        Does("Second set, pressed t_wice", _p.OtherMessageTwice, v => _p.OtherMessageTwice = v);
        Does("Second set, pressed t_hree times", _p.OtherMessageThrice, v => _p.OtherMessageThrice = v);
        KeepApart((conversations, "Buffers 1 to 10"), (next, "Buffers 11 to 20"), (messages, "The newest messages"), (more, "Second set of keys for the newest messages"));
        f.AddNote("The row above the letters goes to buffers 1 to 10 and 11 to 20. A shortcut of your own on one of the second ten leaves that choice at None. For later buffers use Go to buffer or type /21 and so on.");
        _applyLast.Add(() =>
        {
            var wanted = _p.MoreConversationKeys;
            NumberKeyUses.CheckMore(_p);
            if (_p.MoreConversationKeys != wanted)
            {
                _say("A shortcut already uses those keys. Buffers 11 to 20 have none");
            }
        });
        f.AddNote("Two of them can't have the same keys. When you choose what another one has, they change places. Each press does its own thing at once, so pressing three times does all three. They count together when they come as quickly as a double click, which Windows has a setting for.");
        return f;
    }

    /// <summary>Choosing the keys that another one has makes the two change places, so that no two are ever the same.</summary>
    internal void KeepApart(params (ComboBox Box, string Name)[] all)
    {
        var before = all.ToDictionary(a => a.Box, a => a.Box.SelectedIndex);
        var isSwapping = false;
        foreach (var (box, _) in all)
        {
            box.SelectionChanged += (_, _) =>
            {
                if (isSwapping)
                {
                    return;
                }

                var had = before[box];
                if (box.SelectedIndex != (int)NumberKeys.None && all.FirstOrDefault(a => a.Box != box && a.Box.SelectedIndex == box.SelectedIndex) is { Box: { } other } its)
                {
                    isSwapping = true;
                    other.SelectedIndex = had;
                    isSwapping = false;
                    before[other] = had;
                    _say($"{box.SelectedItem}. {its.Name}: {other.SelectedItem} now");
                }

                before[box] = box.SelectedIndex;
            };
        }
    }

    /// <summary>Only what has keys. Everything else that could have some is in the list to choose from when adding.</summary>
    private Form KeysPage()
    {
        var f = new Form();
        f.Add("_Keyboard shortcuts", _keyList);
        _keyList.Chosen += row => ChangeShortcut(row as Shortcut);
        _keyList.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Delete)
            {
                e.Handled = true;
                RemoveShortcut();
            }
        };
        var add = MakeButton("_Add…", () => ChangeShortcut(null));
        add.Margin = new Thickness(0);
        var reset = MakeButton("Reset to _default", ResetShortcut);
        _keyList.SelectionChanged += (_, _) => reset.IsEnabled = _keyList.SelectedItem is Shortcut its && ShortcutEdits.CanReset(its);
        f.Children.Add(new WrapPanel
        {
            Children =
            {
                add, MakeButton("_Change…", () => WithShortcut(ChangeShortcut)), MakeButton("_Remove", RemoveShortcut), reset,
                MakeButton("Reset a_ll…", ResetShortcuts),
            },
        });
        FillKeys();
        _keyList.SelectedIndex = 0;
        var keys = _keys.OfActions.ToList();
        var commands = _keys.OfCommands.ToList();
        _apply.Add(() =>
        {
            if (!keys.SequenceEqual(_keys.OfActions))
            {
                _p.Keys = _keys.OfActions;
            }

            if (!commands.SequenceEqual(_keys.OfCommands))
            {
                Shortcuts.SetCommands(_p, ClientKind.Gui, _keys.OfCommands);
            }
        });
        return f;
    }

    private void FillKeys(string? at = null)
    {
        _keyList.Refill(_keys.All, s => s.Keys);
        if (_keyList.Rows<Shortcut>().FirstOrDefault(s => s.Keys == at) is { } row)
        {
            _keyList.FocusRow(row);
        }
    }

    private void WithShortcut(Action<Shortcut> act)
    {
        if (_keyList.SelectedItem is Shortcut its)
        {
            act(its);
        }
        else
        {
            _say("No shortcut is selected");
        }
    }

    private void ChangeShortcut(Shortcut? old)
    {
        var window = new ShortcutWindow(this, _keys, old, () => BindChoice.All(_actions, _menus, _app, _keys), _say);
        if (window.ShowDialog() == true && window.Its is var (does, keys))
        {
            _keys.Bind(does, keys, old);
            FillKeys(keys);
        }
    }

    private void RemoveShortcut() => WithShortcut(its =>
    {
        var at = _keyList.SelectedIndex;
        _keys.Remove(its);
        _say($"{its} removed");
        var left = _keys.All;
        FillKeys(left.Count == 0 ? null : left[Math.Min(at, left.Count - 1)].Keys);
    });

    private void ResetShortcut() => WithShortcut(its =>
    {
        if (its.Action is { } action && KeyText.Canon(action.UsualKeys) is { } usual && ShortcutWindow.MayTake(this, _keys, usual, its.Name, its.Keys))
        {
            _keys.Bind(action.Id, usual, its);
            FillKeys(usual);
        }
    });

    private void ResetShortcuts()
    {
        if (ChoiceWindow.Agrees(this, "Give every action its usual shortcut again, or none if it has none? Shortcuts for commands stay as they are.", "Keyboard shortcuts", "_Reset shortcuts"))
        {
            _keys.ResetAll();
            FillKeys(_keys.All is [var first, ..] ? first.Keys : null);
        }
    }

    private async void Save(string? reset)
    {
        if (await AcceptAsync(reset,
            question => ChoiceWindow.Agrees(this, question, Title, "_Delete old history"),
            problem => MessageBox.Show(this, problem, Title, MessageBoxButton.OK, MessageBoxImage.Warning)) && IsLoaded)
        {
            DialogResult = true;
        }
    }

    internal async Task<bool> AcceptAsync(string? reset, Func<string, bool> agree, Action<string> warn)
    {
        if (_closed || !_ok.IsEnabled)
        {
            return false;
        }

        // A page that nobody looked at has nothing to check or to keep.
        List<Action> values = [];
        foreach (var (text, before, keep) in _levels)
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

            if (levels != before)
            {
                values.Add(() => keep(levels));
            }
        }

        foreach (var (text, name, least, most, before, keep) in _numbers)
        {
            // IsVisible is also false on a page that hasn't been visited yet.
            if (!text.IsEnabled || text.Visibility != Visibility.Visible || text.Tag is UIElement { Visibility: not Visibility.Visible })
            {
                continue;
            }

            if (!int.TryParse(text.Text, NumberStyles.Integer, CultureInfo.CurrentCulture, out var number) || number < least || number > most)
            {
                _pages.GoTo(text);
                warn($"{name}: a number from {least} to {most}.");
                text.Focus();
                text.SelectAll();
                return false;
            }

            if (number != before)
            {
                values.Add(() => keep(number));
            }
        }

        if (!_checks.TrueForAll(c => IsGood(c.Field, c.WhyNot(c.Field.Text.Trim()), warn)))
        {
            return false;
        }

        // Leave Cancel available during the count. No other field can change after its check.
        _ok.IsEnabled = _reset.IsEnabled = _pages.IsEnabled = false;
        Control? back = null;
        try
        {
            var file = ChosenBackground;
            if (file.Length > 0 && file != _firstBackground)
            {
                var why = await Backdrops.WhyNotAsync(file);
                if (_closed || file != ChosenBackground)
                {
                    return false;
                }

                if (why is not null)
                {
                    warn(why + ".");
                    back = _background;
                    return false;
                }
            }

            var current = HistoryLimits.Of(_p);
            var wanted = Wanted(reset);
            if (wanted != current && _app is { } app)
            {
                bool StillWanted() => !_closed && current == HistoryLimits.Of(_p) && wanted == Wanted(reset) && file == ChosenBackground;
                var change = await app.WouldForgetAsync(wanted);
                if (!StillWanted() || (change.Question is { } question && (!agree(question + " Go on?") || !StillWanted())))
                {
                    back = ChangedField(current, wanted);
                    return false;
                }

                if ((change.Problem ?? await app.KeepLessAsync(change)) is { } problem)
                {
                    if (!_closed)
                    {
                        warn(problem);
                        back = ChangedField(current, wanted);
                    }

                    return false;
                }
            }
            else if (_app is null)
            {
                _p.HistoryDays = wanted.Days;
                _p.EventDays = wanted.EventDays;
                _p.HistoryMegabytes = wanted.Megabytes;
                _p.LogDays = wanted.LogDays;
            }

            if (_closed)
            {
                return false;
            }

            _apply.ForEach(a => a());
            values.ForEach(a => a());
            _applyLast.ForEach(a => a());
            SectionToReset = reset;
            return true;
        }
        finally
        {
            _ok.IsEnabled = _reset.IsEnabled = _pages.IsEnabled = true;
            if (!_closed && back is not null)
            {
                _pages.GoTo(back);
                back.Focus();
            }
        }
    }

    /// <summary>Use only the limits changed here. A reset keeps everything in that section.</summary>
    private HistoryLimits Wanted(string? reset)
    {
        static int Read(TextBox? field, int before) => field is null ? before
            : int.TryParse(field.Text, NumberStyles.Integer, CultureInfo.CurrentCulture, out var value) ? value : -1;
        static int Keep(int before, int field, int now) => field == before ? now : field;
        return new(
            reset == "history" ? 0 : Keep(_keeping.Days, _history is null ? _keeping.Days : _days[Math.Max(0, _history.SelectedIndex)], _p.HistoryDays),
            reset == "history" ? 0 : Keep(_keeping.EventDays, Read(_eventDays, _keeping.EventDays), _p.EventDays),
            reset == "history" ? 0 : Keep(_keeping.Megabytes, Read(_megabytes, _keeping.Megabytes), _p.HistoryMegabytes),
            reset == "logs" ? 0 : Keep(_keeping.LogDays, Read(_logDays, _keeping.LogDays), _p.LogDays));
    }

    private Control? ChangedField(HistoryLimits before, HistoryLimits after) =>
        after.Days != before.Days ? _history : after.EventDays != before.EventDays ? _eventDays : after.Megabytes != before.Megabytes ? _megabytes : _logDays;

    /// <summary>Says what is wrong with a field, if anything is, and goes to it.</summary>
    private bool IsGood(TextBox field, string? problem, Action<string> warn)
    {
        if (problem is null)
        {
            return true;
        }

        _pages.GoTo(field);
        warn(problem + ".");
        field.Focus();
        field.SelectAll();
        return false;
    }

    internal static List<string> Lines(string text) =>
        [.. text.Split((char[])['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)];
}
