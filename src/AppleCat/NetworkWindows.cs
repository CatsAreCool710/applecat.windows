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
using AppleCat.Irc.Net;
using AppleCat.Irc.Session;
using AppleCat.Core;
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
    private readonly CheckBox _atStart = new FieldCheckBox { Content = "Connect at _start", Margin = new Thickness(0, 4, 0, 0) };

    public NetworksWindow(Window owner, ChatApp app)
        : base(owner, "Networks")
    {
        _app = app;
        _list.Chosen += _ => Connect();
        _list.SelectionChanged += (_, _) => _atStart.IsChecked = Selected?.Config.ConnectAtStart == true;
        _atStart.Click += (_, _) => With(SetAtStart);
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
            if (AskWindow.For(owner, "Your nick", "_Nick, for every network that has none yet", nick) is not { } typed)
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
        // Asked for now, because there may be nobody to ask when it connects.
        var isWanted = _atStart.IsChecked == true && HasNick(this, _app, network);
        _atStart.IsChecked = isWanted;
        network.Config.ConnectAtStart = isWanted;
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
        var answer = MessageBox.Show(
            this,
            $"Remove {network.Title}, with its saved passwords?\n\nYes also deletes its history on this computer, which can't be undone. No keeps the history.",
            "Remove network", MessageBoxButton.YesNoCancel, MessageBoxImage.Warning, MessageBoxResult.Cancel);
        if (answer == MessageBoxResult.Cancel)
        {
            return;
        }

        network.PropertyChanged -= OnNetworkChanged;
        var next = _app.Networks.ElementAtOrDefault(_list.SelectedIndex + 1) ?? _app.Networks.ElementAtOrDefault(_list.SelectedIndex - 1);
        var removing = _app.RemoveNetworkAsync(network, forgetsHistory: answer == MessageBoxResult.Yes);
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
            $"{Network.Title}, {Wording.State(Network.State).ToLowerInvariant()}{(Network.Config.ConnectAtStart ? ", connects at start" : "")}";
    }
}

/// <summary>One network's settings.</summary>
internal sealed class NetworkEditor : Dialog
{
    private readonly ChatApp _app;
    private readonly NetworkConfig _config;
    private readonly Dictionary<string, string> _newKeys = [];
    private readonly Pages _pages = new("Pages");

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
        _host = connection.AddText("_Server address", config.Host);
        _port = connection.AddText("_Port", config.Port.ToString(CultureInfo.InvariantCulture));
        _serverPassword = connection.AddPassword("Server pass_word, which few servers have", Secret(Secrets.Server(config.Id)));
        _usesTls = connection.AddCheck("_Encrypt the connection", config.UseTls);
        _nick = connection.AddText("N_ick", config.Nick.Length > 0 ? config.Nick : app.UsualNick);
        _otherNicks = connection.AddText("_Other nicks to try, with spaces between", string.Join(' ', config.OtherNicks));
        _connects = connection.AddCheck("_Connect when AppleCat starts", config.ConnectAtStart);
        _pages.Add("Connection", connection);

        var login = new Form();
        _bouncer = login.AddChoice("_Bouncer", ["None", "ZNC", "soju"], (int)config.Bouncer);
        _bouncerUser = login.AddText("Bouncer _user name", config.BouncerUser);
        _bouncerPassword = login.AddPassword("Bouncer _password", Secret(Secrets.Bouncer(config.Id)));
        _bouncerNetwork = login.AddText("_Network on the bouncer", config.BouncerNetwork);
        _playback = login.AddChoice("_Messages that ZNC kept", ["What you missed", "Everything", "None"], (int)config.Playback);
        _clearsPlayback = login.AddCheck("_Clear ZNC's copy once they are here, for your other devices too", config.ClearsPlayback);
        _login = login.AddChoice("_Log in to an account", ["No", "With a password", "With a certificate", "With a password, through NickServ"], (int)config.Login);
        _account = login.AddText("_Account, if it isn't your nick", config.Account);
        _password = login.AddPassword("Pass_word", Secret(Secrets.Account(config.Id)));
        _certificate = login.AddText("Certificate _file", config.CertificateFile);
        _browse = login.Add("Browse for a certificate", MakeButton("B_rowse…", Browse));
        ((StackPanel)_browse.Tag).Children.RemoveAt(0);
        _browse.HorizontalAlignment = HorizontalAlignment.Left;
        _browse.Margin = new Thickness(0);
        _certificatePassword = login.AddPassword("_Certificate password", Secret(Secrets.Certificate(config.Id)));
        _device = login.AddText("Name for this _device", config.Device);
        _answers = login.AddCheck("Log in again when Nick_Serv asks who you are", config.AnswersNickServ);
        _bouncer.SelectionChanged += (_, _) => ShowLogin();
        _login.SelectionChanged += (_, _) => ShowLogin();
        _pages.Add("Login", login);

        var channels = new Form();
        channels.Add("Channels to _join", _channels);
        _channels.ItemsSource = config.Channels.Select(c => new Entry(c.Name, c.HasKey)).ToList();
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
        var add = MakeButton("_Add…", AddChannel);
        add.Margin = new Thickness(0);
        buttons.Children.Add(add);
        buttons.Children.Add(MakeButton("_Remove", RemoveChannel));
        channels.Children.Add(buttons);
        _commands = channels.AddText("_Commands to send after connecting, one on each line", string.Join(Environment.NewLine, config.CommandsOnConnect), hasLines: true);
        _pages.Add("Channels", channels);

        _pages.Add("Speech and alerts", Heard());
        _pages.Add("Messages", Said());
        _pages.Add("Default messages and CTCP", Replies());

        var more = new Form();
        _realName = more.AddText("_Real name, or anything else to show there", config.RealName);
        _userName = more.AddText("_User name", config.UserName);
        _usesProxy = more.AddCheck("Connect through a pro_xy", config.UseProxy);
        _proxyKind = more.AddChoice("Proxy _kind", ["SOCKS5, also for Tor", "HTTP"], (int)config.ProxyKind);
        _proxyHost = more.AddText("Proxy _address", config.ProxyHost);
        _proxyPort = more.AddText("Proxy p_ort", config.ProxyPort.ToString(CultureInfo.InvariantCulture));
        _proxyUser = more.AddText("Proxy user _name", config.ProxyUser);
        _proxyPassword = more.AddPassword("Proxy pass_word", Secret(Secrets.Proxy(config.Id)));
        _encoding = more.AddText("_Encoding of old messages, such as windows-1251", config.OldEncoding);
        if (config.AcceptedCertificates.Count > 0)
        {
            _forgetsCertificate = more.AddCheck("_Forget the certificate you accepted", false);
        }

        _usesProxy.Click += (_, _) => ShowProxy();
        _pages.Add("Advanced", more);

        ShowLogin();
        ShowProxy();
        Fill(_pages, MakeButton("OK", Accept, isDefault: true), MakeButton("Cancel", () => { }, isCancel: true));
        Loaded += (_, _) => _name.Focus();
    }

    private readonly List<Action> _apply = [];
    private TextBox? _hidden;

    private void Choice(Form form, string label, string[] choices, int value, Action<int> keep)
    {
        var box = form.AddChoice(label, choices, value);
        _apply.Add(() => keep(Math.Max(0, box.SelectedIndex)));
    }

    /// <summary>One that is as in the settings for everything until it is set here.</summary>
    private void Maybe(Form form, string label, bool? value, Action<bool?> keep) =>
        Choice(form, label, ["As in the settings", "Yes", "No"], value switch { true => 1, false => 2, _ => 0 }, v => keep(v switch { 1 => true, 2 => false, _ => null }));

    /// <summary>What is heard from this network, where it differs from the others.</summary>
    private Form Heard()
    {
        var (f, c) = (new Form(), _config);
        var name = f.AddText("_Name in speech, if not the network's own", c.SpokenName);
        _apply.Add(() => c.SpokenName = name.Text.Trim());
        Choice(f, "_Speech", ["While a conversation is open", "Always, also in the background", "Never, except mentions"], (int)c.Speech, v => c.Speech = (SpeechChoice)v);
        NoticeLevel[] levels = [NoticeLevel.Default, NoticeLevel.Everything, NoticeLevel.Mentions, NoticeLevel.Nothing];
        Choice(f, "_Which messages", ["As in the settings", "Everything", "Mentions only", "Nothing"], Array.IndexOf(levels, c.Notices), v => c.Notices = levels[v]);
        var sounds = f.AddCheck("S_ounds", !c.MutesSounds);
        _apply.Add(() => c.MutesSounds = sounds.IsChecked != true);
        var notifications = f.AddCheck("Windows no_tifications", !c.MutesNotifications);
        _apply.Add(() => c.MutesNotifications = notifications.IsChecked != true);
        var words = f.AddText("_Highlight words here, besides those in the settings, one on each line", string.Join(Environment.NewLine, c.MentionWords), hasLines: true);
        _apply.Add(() => c.MentionWords = SettingsWindow.Lines(words.Text));
        return f;
    }

    /// <summary>What is done with this network's messages, where it differs from the others.</summary>
    private Form Said()
    {
        var (f, c) = (new Form(), _config);
        var texts = f.AddText("Hide messages with these _texts, one on each line", string.Join(Environment.NewLine, c.Filters), hasLines: true);
        _apply.Add(() => c.Filters = SettingsWindow.Lines(texts.Text));
        _hidden = LevelsWindow.AddField(this, f, "Lines that _aren't shown", c.Hidden);
        Maybe(f, "_Keep messages on this computer", c.KeepsHistory, v => c.KeepsHistory = v);
        Maybe(f, "_Write conversations to text files", c.Logs, v => c.Logs = v);
        Maybe(f, "Tell others when you are t_yping", c.SendsTyping, v => c.SendsTyping = v);
        return f;
    }

    /// <summary>What others there get to see without the user typing it. What is empty is as in the settings.</summary>
    private Form Replies()
    {
        var (f, c) = (new Form(), _config);
        void Text(string label, string value, Action<string> keep)
        {
            var box = f.AddText(label + ", or empty for the one in Settings", value);
            _apply.Add(() => keep(box.Text.Trim()));
        }

        Text("_Quit message", c.QuitMessage, v => c.QuitMessage = v);
        Text("_Part message", c.PartMessage, v => c.PartMessage = v);
        Text("_Kick message", c.KickMessage, v => c.KickMessage = v);
        Text("_Away message", c.AwayMessage, v => c.AwayMessage = v);
        var replies = f.AddText("C_TCP replies, one on each line, such as VERSION terminal. A name alone gets no reply, and the rest are as in Settings",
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

        var network = app.AddNetwork(config);
        window.KeepSecrets();
        app.UseNick(config.Nick);
        return network;
    }

    public static void Edit(Window owner, ChatApp app, ChatNetwork network)
    {
        var config = network.Config.Copy();
        var window = new NetworkEditor(owner, app, config, isNew: false);
        if (window.ShowDialog() != true)
        {
            return;
        }

        var old = network.Config;
        var password = app.Secrets.Find(Secrets.Account(old.Id)) ?? "";
        var serverPassword = app.Secrets.Find(Secrets.Server(old.Id)) ?? "";
        window.KeepSecrets();
        network.Reconfigure(config);
        if (window._forgetsCertificate?.IsChecked == true)
        {
            network.Config.AcceptedCertificates = [];
        }

        app.Settings.Networks[app.Networks.IndexOf(network)] = config;
        app.UseNick(config.Nick);
        if (network.IsConnected && !NeedsNewConnection(old, config) && serverPassword == window._serverPassword.Password)
        {
            // An account can be logged in to on the connection there is.
            if (network.HasLogin && (network.Account is null || old.Account != config.Account)
                && (old.Login != config.Login || old.Account != config.Account || password != window._password.Password))
            {
                _ = network.LogInAsync();
            }

            return;
        }

        if (network.State != ConnectionState.Disconnected && MessageBox.Show(
            owner, "Connect again now, to use the changes?", network.Title, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
        {
            _ = Reconnect(network);
        }
    }

    /// <summary>Whether something changed that only matters while connecting.</summary>
    private static bool NeedsNewConnection(NetworkConfig a, NetworkConfig b)
    {
        static object Of(NetworkConfig c) => (
            (c.Host, c.Port, c.UseTls, c.Nick, c.UserName, c.RealName, c.Device),
            (c.Bouncer, c.BouncerUser, c.BouncerNetwork, c.BouncerNetworkId, c.Playback),
            (c.UseProxy, c.ProxyKind, c.ProxyHost, c.ProxyPort, c.ProxyUser), c.OldEncoding);
        return !Of(a).Equals(Of(b)) || b.Login == LoginKind.Certificate || b.Bouncer != BouncerKind.None || b.UseProxy;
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
        if (AskWindow.For(this, "Add channel", "_Channel", "#", "_Key, if it has one") is not ({ } name, { } key))
        {
            return;
        }

        if (ChatNetwork.CleanChannel(name) is not { } channel)
        {
            Refuse("That can't be a channel's name.", _channels);
            return;
        }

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
        static bool IsPort(string text, out int port) => int.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out port) && port is > 0 and < 65536;
        static bool HasSpace(string text) => text.Trim().Any(char.IsWhiteSpace);

        void Wrong(string text, Control where)
        {
            _pages.GoTo(where);
            Refuse(text, where);
        }

        var hidden = Levels.None;
        if (_host.Text.Trim().Length == 0 || HasSpace(_host.Text))
        {
            Wrong("Type the server's address, such as irc.libera.chat.", _host);
        }
        else if (!IsPort(_port.Text, out var port))
        {
            Wrong("The port is a number from 1 to 65535. It is usually 6697.", _port);
        }
        else if (_nick.Text.Trim().Length == 0 || HasSpace(_nick.Text))
        {
            Wrong("Type a nick, without spaces.", _nick);
        }
        else if (_bouncer.SelectedIndex > 0 && _bouncerUser.Text.Trim().Length == 0)
        {
            Wrong("Type your user name on the bouncer.", _bouncerUser);
        }
        else if (_bouncer.SelectedIndex == 0 && _login.SelectedIndex is 1 or 3 && _password.Password.Length == 0)
        {
            Wrong("Type the password.", _password);
        }
        else if (_bouncer.SelectedIndex == 0 && _login.SelectedIndex == 2 && !File.Exists(_certificate.Text.Trim()))
        {
            Wrong("There is no such certificate file.", _certificate);
        }
        else if (_usesProxy.IsChecked == true && _proxyHost.Text.Trim().Length == 0)
        {
            Wrong("Type the proxy's address.", _proxyHost);
        }
        else if (!IsPort(_proxyPort.Text, out var proxyPort))
        {
            Wrong("The proxy's port is a number from 1 to 65535.", _proxyPort);
        }
        else if (LevelText.Change(_hidden!.Text, ref hidden) is not null)
        {
            _pages.GoTo(_hidden);
            LevelsWindow.Check(this, _hidden, out _);
        }
        else
        {
            var c = _config;
            c.Hidden = hidden;
            _apply.ForEach(a => a());
            c.Name = _name.Text.Trim();
            c.Host = _host.Text.Trim();
            c.Port = port;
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
            c.Channels = [.. _channels.Items.OfType<Entry>().Select(e => new ChannelConfig { Name = e.Name, HasKey = e.HasKey })];
            c.CommandsOnConnect = [.. _commands.Text.Split((char[])['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)];
            c.RealName = _realName.Text.Trim();
            c.UserName = _userName.Text.Trim();
            c.UseProxy = _usesProxy.IsChecked == true;
            c.ProxyKind = (ProxyKind)_proxyKind.SelectedIndex;
            c.ProxyHost = _proxyHost.Text.Trim();
            c.ProxyPort = proxyPort;
            c.ProxyUser = _proxyUser.Text.Trim();
            c.OldEncoding = _encoding.Text.Trim();
            DialogResult = true;
        }
    }

    private void KeepSecrets()
    {
        var id = _config.Id;
        _app.Secrets.Keep(Secrets.Account(id), _password.Password);
        _app.Secrets.Keep(Secrets.Bouncer(id), _bouncerPassword.Password);
        _app.Secrets.Keep(Secrets.Server(id), _serverPassword.Password);
        _app.Secrets.Keep(Secrets.Certificate(id), _certificatePassword.Password);
        _app.Secrets.Keep(Secrets.Proxy(id), _proxyPassword.Password);
        foreach (var (channel, key) in _newKeys)
        {
            _app.Secrets.Keep(Secrets.ChannelKey(id, channel), key);
        }
    }

    private sealed record Entry(string Name, bool HasKey)
    {
        public override string ToString() => HasKey ? $"{Name}, with a key" : Name;
    }
}
