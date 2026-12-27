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
using System.Windows.Controls;
using AppleCat.Core;
using AppleCat.Irc.Net;
using AppleCat.Irc.Protocol;
using AppleCat.Irc.Session;
using Microsoft.Win32;

namespace AppleCat;

/// <summary>
/// All networks: the common ones, which are there from the start, and those the user added. Enter
/// connects to one and goes there.
/// </summary>
internal sealed class NetworksWindow : Dialog
{
    private readonly ChatApp _app;
    private readonly RowList _list = new("Networks") { MinHeight = 260, MinWidth = 460 };
    private readonly CheckBox _atStart = new FieldCheckBox { Content = "Auto-connect at _startup", Margin = new Thickness(0, 4, 0, 0) };

    public NetworksWindow(Window owner, ChatApp app)
        : base(owner, "Networks")
    {
        _app = app;
        _list.Chosen += _ => Connect();
        _list.SelectionChanged += (_, _) => _atStart.IsChecked = Selected?.Config.ConnectAtStart == true;

        // Not Click, which doesn't come when a screen reader or voice control changes the box.
        _atStart.Checked += (_, _) => With(SetAtStart);
        _atStart.Unchecked += (_, _) => With(SetAtStart);
        var side = new StackPanel { Margin = new Thickness(8, 0, 0, 0) };
        void Side(string title, Action click)
        {
            var button = MakeButton(title, click);
            button.Margin = new Thickness(0, 0, 0, 8);
            side.Children.Add(button);
        }

        Side("_Connect", Connect);
        Side("_Disconnect", () => With(async n => await n.DisconnectAsync()));
        Side("_Add…", Add);
        Side("_Edit…", Edit);
        Side("_Remove…", Remove);
        side.Children.Add(_atStart);
        var body = new Grid { ColumnDefinitions = { new ColumnDefinition(), new ColumnDefinition { Width = GridLength.Auto } } };
        Grid.SetColumn(side, 1);
        body.Children.Add(_list);
        body.Children.Add(side);
        System.Windows.Input.KeyboardNavigation.SetTabIndex(_list, 0);
        System.Windows.Input.KeyboardNavigation.SetTabIndex(side, 1);
        System.Windows.Input.KeyboardNavigation.SetTabNavigation(side, System.Windows.Input.KeyboardNavigationMode.Local);
        Fill(body, MakeButton("Close", () => { }, isCancel: true));
        Refill(app.Current?.Network);
        foreach (var network in app.Networks)
        {
            network.PropertyChanged += OnNetworkChanged;
        }

        Closed += (_, _) =>
        {
            foreach (var network in app.Networks)
            {
                network.PropertyChanged -= OnNetworkChanged;
            }
        };
        Loaded += (_, _) => _list.FocusRow();
    }

    /// <summary>The network to go to, when one was chosen.</summary>
    public ChatNetwork? Chosen { get; private set; }

    private ChatNetwork? Selected => (_list.SelectedItem as Entry)?.Network;

    /// <summary>Makes sure there is a nick to connect with. False when the user gave none.</summary>
    public static bool HasNick(Window owner, ChatApp app, ChatNetwork network)
    {
        if (network.Config.Nick.Length > 0)
        {
            return true;
        }

        if (app.UsualNick is { Length: > 0 } usual)
        {
            app.UseNick(usual);
            return true;
        }

        var nick = "";
        while (true)
        {
            if (AskWindow.For(owner, "Your nick", "_Nick", nick) is not { } typed)
            {
                return false;
            }

            nick = typed.Trim();
            if (nick.Length > 0 && !nick.Any(char.IsWhiteSpace))
            {
                app.UseNick(nick);
                return true;
            }

            MessageBox.Show(owner, "Type a nick, without spaces.", "Your nick", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void OnNetworkChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ChatNetwork.State) or nameof(ChatNetwork.Title))
        {
            Refresh((ChatNetwork)sender!);
        }
    }

    private void Refresh(ChatNetwork network) => _list.Items.OfType<Entry>().FirstOrDefault(e => e.Network == network)?.Refresh();

    private void Refill(ChatNetwork? selected)
    {
        var entries = _app.Networks.Select(n => new Entry(n)).ToList();
        _list.ItemsSource = entries;
        _list.SelectedItem = entries.Find(e => e.Network == selected) ?? entries.FirstOrDefault();
    }

    private void With(Action<ChatNetwork> action)
    {
        if (Selected is { } network)
        {
            action(network);
        }
    }

    private void Connect() => With(network =>
    {
        if (!network.IsConnected)
        {
            if (!HasNick(this, _app, network))
            {
                return;
            }

            _ = network.ConnectAsync();
        }

        Chosen = network;
        DialogResult = true;
    });

    private void SetAtStart(ChatNetwork network)
    {
        if (network.Config.ConnectAtStart == (_atStart.IsChecked == true))
        {
            // Only another network was selected.
            return;
        }

        // Asked for now, because there may be nobody to ask when it connects.
        var isWanted = _atStart.IsChecked == true && HasNick(this, _app, network);
        network.Config.ConnectAtStart = isWanted;
        _atStart.IsChecked = isWanted;
        _app.SaveSoon();
        Refresh(network);
    }

    private void Add()
    {
        if (NetworkEditor.Add(this, _app) is { } added)
        {
            added.PropertyChanged += OnNetworkChanged;
            Refill(added);
            _list.FocusRow();
        }
    }

    private void Edit() => With(network =>
    {
        NetworkEditor.Edit(this, _app, network);
        Refill(network);
        _list.FocusRow();
    });

    private void Remove() => With(async network =>
    {
        if (RemoveWindow.For(this, network.Title) is not { } forgetsHistory)
        {
            return;
        }

        network.PropertyChanged -= OnNetworkChanged;
        var next = _app.Networks.ElementAtOrDefault(_list.SelectedIndex + 1) ?? _app.Networks.ElementAtOrDefault(_list.SelectedIndex - 1);
        var removing = _app.RemoveNetworkAsync(network, forgetsHistory);
        Refill(next);
        _list.FocusRow();
        await removing;
    });

    /// <summary>A network with its state, which changes while the window is open.</summary>
    private sealed class Entry(ChatNetwork network) : CommunityToolkit.Mvvm.ComponentModel.ObservableObject
    {
        public ChatNetwork Network { get; } = network;

        public void Refresh() => OnPropertyChanged("");

        public override string ToString() =>
            $"{Network.Title}, {Wording.State(Network.State).ToLowerInvariant()}{(Network.Config.ConnectAtStart ? ", auto-connect" : "")}";
    }
}

/// <summary>Asks before a network is removed, and whether its history goes too.</summary>
internal sealed class RemoveWindow : Dialog
{
    private readonly CheckBox _history;

    internal RemoveWindow(Window owner, string name)
        : base(owner, "Remove " + name)
    {
        var form = new Form();
        form.Children.Add(new TextBlock { Text = $"Remove {name} and its saved passwords?", TextWrapping = TextWrapping.Wrap, MaxWidth = 420, Margin = new Thickness(0, 0, 0, 12) });
        _history = form.AddCheck("Also delete its _history on this computer (can't be undone)", false);
        var cancel = MakeButton("Cancel", () => { }, isCancel: true);
        Fill(form, MakeButton("_Remove", () => DialogResult = true), cancel);
        Loaded += (_, _) => cancel.Focus();
    }

    /// <summary>Whether to delete the history too, or null when it was cancelled.</summary>
    public static bool? For(Window owner, string name)
    {
        var window = new RemoveWindow(owner, name);
        return window.ShowDialog() == true ? window._history.IsChecked == true : null;
    }
}

/// <summary>One network's settings.</summary>
internal sealed class NetworkEditor : Dialog
{
    private readonly ChatApp _app;
    private readonly NetworkConfig _config;
    private readonly Dictionary<string, string> _newKeys = [];
    private readonly Pages _pages = new("Categories");

    private readonly TextBox _name;
    private readonly TextBox _host;
    private readonly TextBox _port;
    private readonly CheckBox _usesTls;
    private readonly TextBox _nick;
    private readonly TextBox _otherNicks;
    private readonly CheckBox _connects;

    private readonly ComboBox _login;
    private readonly CheckBox _answers;
    private readonly TextBox _account;
    private readonly PasswordBox _password;
    private readonly TextBox _certificate;
    private readonly Button _browse;
    private readonly PasswordBox _certificatePassword;
    private readonly ComboBox _bouncer;
    private readonly TextBox _bouncerUser;
    private readonly PasswordBox _bouncerPassword;
    private readonly TextBox _bouncerNetwork;
    private readonly ComboBox _playback;
    private readonly CheckBox _clearsPlayback;
    private readonly TextBox _device;

    private readonly RowList _channels = new("Channels") { Height = 160 };
    private readonly TextBox _commands;
    private readonly TextBox _userModes;

    private readonly TextBox _userName;
    private readonly TextBox _realName;
    private readonly PasswordBox _serverPassword;
    private readonly CheckBox _usesProxy;
    private readonly ComboBox _proxyKind;
    private readonly TextBox _proxyHost;
    private readonly TextBox _proxyPort;
    private readonly TextBox _proxyUser;
    private readonly PasswordBox _proxyPassword;
    private readonly TextBox _encoding;
    private readonly CheckBox? _forgetsCertificate;

    internal NetworkEditor(Window owner, ChatApp app, NetworkConfig config, bool isNew)
        : base(owner, isNew ? "Add network" : $"Edit {config}", canResize: true)
    {
        Size(760, 600);
        _app = app;
        _config = config;
        string? Secret(string name) => app.Secrets.Find(name);

        var connection = new Form();
        _name = connection.AddText("_Name", config.Name);
        _host = connection.AddText("Server _address", config.Host);
        _port = connection.AddText("_Port", config.Port.ToString(CultureInfo.InvariantCulture));
        _usesTls = connection.AddCheck("_Encrypt connection (TLS)", config.UseTls);
        _serverPassword = connection.AddPassword("Server pass_word (if required)", Secret(Secrets.Server(config.Id)));
        _connects = connection.AddCheck("Auto-_connect at startup", config.ConnectAtStart);
        _usesProxy = connection.AddCheck("Use pro_xy", config.UseProxy);
        _proxyKind = connection.AddChoice("Proxy _type", ["SOCKS5", "HTTP"], (int)config.ProxyKind);
        _proxyHost = connection.AddText("Proxy a_ddress", config.ProxyHost);
        _proxyPort = connection.AddText("Proxy po_rt", config.ProxyPort.ToString(CultureInfo.InvariantCulture));
        _proxyUser = connection.AddText("Proxy _username", config.ProxyUser);
        _proxyPassword = connection.AddPassword("Proxy pa_ssword", Secret(Secrets.Proxy(config.Id)));
        _encoding = connection.AddText("Fallback encodin_g, such as windows-1251", config.OldEncoding);
        if (config.AcceptedCertificates.Count > 0)
        {
            _forgetsCertificate = connection.AddCheck("_Forget accepted certificates", false);
        }

        // Not Click, which doesn't come when a screen reader or voice control changes the box.
        _usesProxy.Checked += (_, _) => ShowProxy();
        _usesProxy.Unchecked += (_, _) => ShowProxy();
        _pages.Add("Connection", connection);

        var login = new Form();
        _nick = login.AddText("Ni_ck", config.Nick.Length > 0 ? config.Nick : app.UsualNick);
        _otherNicks = login.AddText("_Alternate nicks, separated by spaces", string.Join(' ', config.OtherNicks));
        _realName = login.AddText("_Real name", config.RealName);
        _userName = login.AddText("_Username (ident)", config.UserName);
        _bouncer = login.AddChoice("_Bouncer", ["None", "ZNC", "soju"], (int)config.Bouncer);
        _bouncerUser = login.AddText("Bouncer us_ername", config.BouncerUser);
        _bouncerPassword = login.AddPassword("Bouncer passwor_d", Secret(Secrets.Bouncer(config.Id)));
        _bouncerNetwork = login.AddText("Bouncer _network", config.BouncerNetwork);
        _playback = login.AddChoice("ZNC _playback", ["Missed messages", "All", "None"], (int)config.Playback);
        _clearsPlayback = login.AddCheck("Clear _ZNC playback once received (affects your other clients)", config.ClearsPlayback);
        _login = login.AddChoice("_Login method", ["None", "SASL password", "SASL EXTERNAL (certificate)", "NickServ password"], (int)config.Login);
        _account = login.AddText("Account na_me (blank for your nick)", config.Account);
        _password = login.AddPassword("Pass_word", Secret(Secrets.Account(config.Id)));
        _certificate = login.AddText("Certificate _file", config.CertificateFile);
        _browse = login.Add("Browse for a certificate", MakeButton("Br_owse…", Browse));
        ((StackPanel)_browse.Tag).Children.RemoveAt(0);
        _browse.HorizontalAlignment = HorizontalAlignment.Left;
        _browse.Margin = new Thickness(0);
        _certificatePassword = login.AddPassword("Cer_tificate password", Secret(Secrets.Certificate(config.Id)));
        _device = login.AddText("Client _ID", config.Device);
        _answers = login.AddCheck("Identify when Nick_Serv asks", config.AnswersNickServ);
        _bouncer.SelectionChanged += (_, _) => ShowLogin();
        _login.SelectionChanged += (_, _) => ShowLogin();
        _pages.Add("Identity and login", login);

        var channels = new Form();
        channels.Add("Auto-_join channels", _channels);
        _channels.ItemsSource = config.Channels.Select(c => new Entry(c.Name, c.HasKey)).ToList();
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
        var add = MakeButton("_Add…", AddChannel);
        add.Margin = new Thickness(0);
        buttons.Children.Add(add);
        buttons.Children.Add(MakeButton("_Remove", RemoveChannel));
        channels.Children.Add(buttons);
        _commands = channels.AddText("_Commands to run on connect, one per line", string.Join(Environment.NewLine, config.CommandsOnConnect), hasLines: true);
        _userModes = channels.AddText("Your _modes, such as +ix", config.UserModes);
        _pages.Add("On connect", channels);

        _pages.Add("Alerts", Heard());
        _pages.Add("Messages", Said());
        _pages.Add("Default messages and CTCP", Replies());

        ShowLogin();
        ShowProxy();
        Fill(_pages, MakeButton("OK", Accept, isDefault: true), MakeButton("Cancel", () => { }, isCancel: true));
        Loaded += (_, _) => _pages.FocusName();
    }

    private readonly List<Action> _apply = [];
    private TextBox? _hidden;

    private void Choice(Form form, string label, string[] choices, int value, Action<int> keep)
    {
        var box = form.AddChoice(label, choices, value);
        _apply.Add(() => keep(Math.Max(0, box.SelectedIndex)));
    }

    /// <summary>One that is as in Settings until it is set here.</summary>
    /// <summary>One that is as in the settings unless it differs from them here.</summary>
    private void Maybe(Form form, string label, bool? value, bool usual, Action<bool?> keep)
    {
        var box = form.AddCheck(label, value ?? usual);
        _apply.Add(() =>
        {
            if ((box.IsChecked == true) != (value ?? usual))
            {
                keep(box.IsChecked == usual ? null : box.IsChecked);
            }
        });
    }

    /// <summary>What is heard from this network, where it differs from the others.</summary>
    private Form Heard()
    {
        var (f, c) = (new Form(), _config);
        var formats = c.SpeechFormats;
        var name = f.AddText("Spoken _name (blank for network name)", c.SpokenName);
        _apply.Add(() => c.SpokenName = name.Text.Trim());
        var speech = f.AddCheck("_Speech", c.Spoken.IsOn ?? true);
        _apply.Add(() => c.Spoken.IsOn = speech.IsChecked == true ? null : false);
        f.Children.Add(FormatsWindow.Button(this, SpeechFormats.Speech, () => formats, v => formats = v, _app.Preferences.SpeechFormats));
        _apply.Add(() => c.SpeechFormats = formats);
        var isQuietBehind = f.AddCheck("Don't speak in the _background", c.Spoken.InBackground == false);
        _apply.Add(() => c.Spoken.InBackground = isQuietBehind.IsChecked == true ? false : null);
        Maybe(f, "Speak messages in other _channels", c.Spoken.WhenNotOpen, _app.Preferences.SpeaksOtherChannels, v => c.Spoken.WhenNotOpen = v);
        var sounds = f.AddCheck("S_ounds", !c.MutesSounds);
        _apply.Add(() => c.MutesSounds = sounds.IsChecked != true);
        var notifications = f.AddCheck("Windows no_tifications", !c.MutesNotifications);
        _apply.Add(() => c.MutesNotifications = notifications.IsChecked != true);
        var friends = f.AddText("_Friends, one nick per line", string.Join(Environment.NewLine, c.Friends), hasLines: true);
        _apply.Add(() => c.Friends = SettingsWindow.Lines(friends.Text));
        var words = f.AddText("Extra _highlight words, one per line (* is a wildcard)", string.Join(Environment.NewLine, c.MentionWords), hasLines: true);
        _apply.Add(() => c.MentionWords = SettingsWindow.Lines(words.Text));
        return f;
    }

    /// <summary>What is done with this network's messages, where it differs from the others.</summary>
    private Form Said()
    {
        var (f, c) = (new Form(), _config);
        var texts = f.AddText("Message _filters, one per line (* is a wildcard)", string.Join(Environment.NewLine, c.Filters), hasLines: true);
        _apply.Add(() => c.Filters = SettingsWindow.Lines(texts.Text));
        _hidden = LevelsWindow.AddField(this, f, "Hidden _levels", c.Hidden);
        Maybe(f, "_Save message history", c.KeepsHistory, _app.Preferences.KeepsHistory, v => c.KeepsHistory = v);
        Maybe(f, "Log to _text files", c.Logs, _app.Preferences.WritesLogs, v => c.Logs = v);
        var logName = f.AddText("Log file _name pattern (blank for the same as other networks)", c.LogName ?? "");
        _apply.Add(() => c.LogName = LogStyle.WhyNotName(logName.Text.Trim()) is null ? logName.Text.Trim() : null);
        Maybe(f, "Send t_yping notifications", c.SendsTyping, _app.Preferences.SendsTyping, v => c.SendsTyping = v);
        return f;
    }

    /// <summary>What others there get to see without the user typing it. What is empty is as in the settings.</summary>
    private Form Replies()
    {
        var (f, c) = (new Form(), _config);
        void Text(string label, string value, Action<string> keep)
        {
            var box = f.AddText(label + " (blank for default)", value);
            _apply.Add(() => keep(box.Text.Trim()));
        }

        Text("_Quit message", c.QuitMessage, v => c.QuitMessage = v);
        Text("_Part message", c.PartMessage, v => c.PartMessage = v);
        Text("_Kick message", c.KickMessage, v => c.KickMessage = v);
        Text("_Away message", c.AwayMessage, v => c.AwayMessage = v);
        var replies = f.AddText("C_TCP replies, one per line, such as VERSION AppleCat (a name alone for no reply)",
            CtcpText.Write(c.CtcpReplies), hasLines: true);
        _apply.Add(() => c.CtcpReplies = CtcpText.Read(replies.Text));
        return f;
    }

    /// <summary>Asks for a new network, and gives it when there is one. It isn't connected to yet.</summary>
    public static ChatNetwork? Add(Window owner, ChatApp app, NetworkConfig? start = null, string? channelKey = null)
    {
        var config = start ?? new NetworkConfig();
        var window = new NetworkEditor(owner, app, config, isNew: true);
        if (channelKey is not null)
        {
            window._newKeys[config.Channels[0].Name] = channelKey;
        }

        if (window.ShowDialog() != true)
        {
            return null;
        }

        return NetworkEdits.Add(app, config, window.SecretsTyped());
    }

    public static void Edit(Window owner, ChatApp app, ChatNetwork network)
    {
        var config = network.Config.Copy();
        var window = new NetworkEditor(owner, app, config, isNew: false);
        if (window.ShowDialog() != true)
        {
            return;
        }

        if (NetworkEdits.Change(network, config, window.SecretsTyped(), window._forgetsCertificate?.IsChecked == true) && MessageBox.Show(
            owner, "Reconnect now to use the changes?", network.Title, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
        {
            _ = Reconnect(network);
        }
    }

    private static async Task Reconnect(ChatNetwork network)
    {
        await network.DisconnectAsync();
        await network.ConnectAsync();
    }

    private void ShowLogin()
    {
        var hasBouncer = _bouncer.SelectedIndex > 0;
        var login = hasBouncer ? 0 : _login.SelectedIndex;
        Form.Show(_bouncerUser, hasBouncer);
        Form.Show(_bouncerPassword, hasBouncer);
        Form.Show(_bouncerNetwork, hasBouncer);
        var isZnc = _bouncer.SelectedIndex == (int)BouncerKind.Znc;
        Form.Show(_playback, isZnc);
        Form.Show(_clearsPlayback, isZnc);
        Form.Show(_login, !hasBouncer);
        Form.Show(_account, login > 0);
        Form.Show(_password, login is 1 or 3);
        Form.Show(_answers, login is 1 or 3);
        Form.Show(_certificate, login == 2);
        Form.Show(_browse, login == 2);
        Form.Show(_certificatePassword, login == 2);
        Form.Show(_device, hasBouncer || login is 1 or 2);
    }

    private void ShowProxy()
    {
        foreach (var control in new Control[] { _proxyKind, _proxyHost, _proxyPort, _proxyUser, _proxyPassword })
        {
            Form.Show(control, _usesProxy.IsChecked == true);
        }
    }

    private void Browse()
    {
        var dialog = new OpenFileDialog { Filter = "Certificates|*.pfx;*.p12;*.pem|All files|*.*" };
        if (dialog.ShowDialog(this) == true)
        {
            _certificate.Text = dialog.FileName;
        }
    }

    private void AddChannel()
    {
        if (AskWindow.For(this, "Add channel", "_Channel", "#", "_Key (optional)", static c => ServerRules.Default.ReadChannelName(c) is null ? "Invalid channel name" : null) is not ({ } name, { } key))
        {
            return;
        }

        var channel = ServerRules.Default.ReadChannelName(name)!;
        var entries = _channels.Items.OfType<Entry>().Where(e => !e.Name.Equals(channel, StringComparison.OrdinalIgnoreCase)).ToList();
        var added = new Entry(channel, key.Length > 0);
        entries.Add(added);
        _newKeys[channel] = key;
        _channels.ItemsSource = entries;
        _channels.FocusRow(added);
    }

    private void RemoveChannel()
    {
        if (_channels.SelectedItem is Entry gone)
        {
            var index = _channels.SelectedIndex;
            var entries = _channels.Items.OfType<Entry>().Where(e => e != gone).ToList();
            _newKeys[gone.Name] = "";
            _channels.ItemsSource = entries;
            _channels.FocusRow(entries.Count == 0 ? null : entries[Math.Min(index, entries.Count - 1)]);
        }
    }

    private void Accept()
    {
        // Numbers that aren't any become 0, which is refused below with the rest.
        static int Port(TextBox box) => int.TryParse(box.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var port) ? port : 0;
        var c = _config;
        c.Name = _name.Text.Trim();
        c.Host = _host.Text.Trim();
        c.Port = Port(_port);
        c.UseTls = _usesTls.IsChecked == true;
        c.Nick = _nick.Text.Trim();
        c.OtherNicks = [.. _otherNicks.Text.Split((char[])[' ', ','], StringSplitOptions.RemoveEmptyEntries)];
        c.ConnectAtStart = _connects.IsChecked == true;
        c.Bouncer = (BouncerKind)_bouncer.SelectedIndex;
        c.BouncerUser = _bouncerUser.Text.Trim();
        if (c.BouncerNetwork != _bouncerNetwork.Text.Trim())
        {
            // Another one, whose identifier isn't known.
            c.BouncerNetworkId = "";
        }

        c.BouncerNetwork = _bouncerNetwork.Text.Trim();
        c.Playback = (PlaybackRange)_playback.SelectedIndex;
        c.ClearsPlayback = _clearsPlayback.IsChecked == true;
        c.Device = _device.Text.Trim();
        c.Login = (LoginKind)_login.SelectedIndex;
        c.Account = _account.Text.Trim();
        c.AnswersNickServ = _answers.IsChecked == true;
        c.CertificateFile = _certificate.Text.Trim();
        c.UserModes = _userModes.Text.Trim();
        c.CommandsOnConnect = [.. _commands.Text.Split((char[])['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)];
        c.RealName = _realName.Text.Trim();
        c.UserName = _userName.Text.Trim();
        c.UseProxy = _usesProxy.IsChecked == true;
        c.ProxyKind = (ProxyKind)_proxyKind.SelectedIndex;
        c.ProxyHost = _proxyHost.Text.Trim();
        c.ProxyPort = c.UseProxy || Port(_proxyPort) > 0 ? Port(_proxyPort) : c.ProxyPort;
        c.ProxyUser = _proxyUser.Text.Trim();
        c.OldEncoding = _encoding.Text.Trim();
        if (NetworkEdits.WhyNot(c, _password.Password.Length > 0) is { } problem)
        {
            Control where = problem.Field switch
            {
                nameof(c.Host) => _host,
                nameof(c.Port) => _port,
                nameof(c.ProxyHost) => _proxyHost,
                nameof(c.ProxyPort) => _proxyPort,
                nameof(c.Nick) => _nick,
                nameof(c.BouncerUser) => _bouncerUser,
                nameof(c.CertificateFile) => _certificate,
                _ => _password,
            };
            _pages.GoTo(where);
            Refuse(problem.Text + ".", where);
            return;
        }

        var hidden = Levels.None;
        if (LevelText.Change(_hidden!.Text, ref hidden) is not null)
        {
            _pages.GoTo(_hidden);
            LevelsWindow.Check(this, _hidden, out _);
            return;
        }

        c.Hidden = hidden;
        c.Channels = [.. _channels.Items.OfType<Entry>().Select(e => new ChannelConfig { Name = e.Name, HasKey = e.HasKey })];
        _apply.ForEach(a => a());
        DialogResult = true;
    }

    /// <summary>Every secret as it is in the window, by the name it is kept under.</summary>
    private Dictionary<string, string> SecretsTyped()
    {
        var id = _config.Id;
        var typed = new Dictionary<string, string>
        {
            [Secrets.Account(id)] = _password.Password,
            [Secrets.Bouncer(id)] = _bouncerPassword.Password,
            [Secrets.Server(id)] = _serverPassword.Password,
            [Secrets.Certificate(id)] = _certificatePassword.Password,
            [Secrets.Proxy(id)] = _proxyPassword.Password,
        };
        foreach (var (channel, key) in _newKeys)
        {
            typed[Secrets.ChannelKey(id, channel)] = key;
        }

        return typed;
    }

    private sealed record Entry(string Name, bool HasKey)
    {
        public override string ToString() => HasKey ? $"{Name}, with a key" : Name;
    }
}
