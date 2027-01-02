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
using System.Windows.Input;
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
    private readonly RowList _list = new("Networks") { Empty = "No networks yet", MinHeight = 100 };
    private readonly CheckBox _atStart = new FieldCheckBox { Content = "Auto-connect at _startup", Margin = new Thickness(0, 4, 0, 0) };
    private readonly CheckBox _onlyUsed = new FieldCheckBox { Content = "On_ly networks that I use", Margin = new Thickness(0, 8, 0, 0) };

    public NetworksWindow(Window owner, ChatApp app)
        : base(owner, "Networks", canResize: true)
    {
        Size(760, 580);
        _app = app;
        _list.Chosen += _ => Connect();
        _list.SelectionChanged += (_, _) => _atStart.IsChecked = Selected?.Config.ConnectAtStart == true;

        // Not Click, which doesn't come when a screen reader or voice control changes the box.
        _atStart.Checked += (_, _) => With(SetAtStart);
        _atStart.Unchecked += (_, _) => With(SetAtStart);
        var side = new WrapPanel();
        void Side(string title, Action click)
        {
            var button = MakeButton(title, click);
            button.Margin = new Thickness(0, 0, 6, 8);
            side.Children.Add(button);
        }

        Side("_Connect", Connect);
        Side("_Disconnect", () => With(async n => await n.DisconnectAsync()));
        Side("_Add…", Add);
        Side("Add _bouncer…", AddBouncer);
        Side("_Import…", () => _ = ImportAsync());
        Side("_Edit…", Edit);
        Side("_Remove…", Remove);
        Side("Move _up", () => Move(-1));
        Side("Move do_wn", () => Move(1));
        side.Children.Add(_atStart);
        _onlyUsed.IsChecked = app.Preferences.ListsOnlyUsedNetworks;
        _onlyUsed.Checked += (_, _) => ListOnlyUsed(true);
        _onlyUsed.Unchecked += (_, _) => ListOnlyUsed(false);
        side.Children.Add(_onlyUsed);
        var body = new NetworkList(_list, side);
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

    private sealed class NetworkList : Grid
    {
        private readonly WrapPanel _buttons;
        private readonly ScrollViewer _actions;

        public NetworkList(RowList networks, WrapPanel buttons)
        {
            MinHeight = 240;
            _buttons = buttons;
            _actions = new ScrollViewer { Content = buttons, Focusable = false, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            ColumnDefinitions.Add(new ColumnDefinition());
            ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition());
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Children.Add(networks);
            Children.Add(_actions);
        }

        protected override Size MeasureOverride(Size constraint)
        {
            var below = constraint.Width < 560 * WindowFont.Wider;
            SetColumn(_actions, below ? 0 : 1);
            SetRow(_actions, below ? 1 : 0);
            _actions.Margin = below ? new Thickness(0, 8, 0, 0) : new Thickness(8, 0, 0, 0);
            _actions.MaxHeight = below ? Math.Max(100, constraint.Height / 2) : double.PositiveInfinity;
            _buttons.ItemWidth = below ? double.NaN : 210 * WindowFont.Wider;
            _buttons.Width = _buttons.ItemWidth;
            return base.MeasureOverride(constraint);
        }
    }

    /// <summary>The network to go to, when one was chosen.</summary>
    public ChatNetwork? Chosen { get; private set; }

    /// <summary>A bouncer was added, whose window is wanted once it is connected.</summary>
    public bool OpensBouncer { get; private set; }

    private ChatNetwork? Selected => (_list.SelectedItem as Entry)?.Network;

    /// <summary>Makes sure there is a nick to connect with. False when the user gave none.</summary>
    public static bool HasNick(Window owner, ChatApp app, ChatNetwork network) =>
        HasNick(app, network, nick => AskWindow.For(owner, "Your nick", "_Nick", nick),
            question => ChoiceWindow.Agrees(owner, question, "Your nick", "_Use this nick"),
            problem => MessageBox.Show(owner, problem, "Your nick", MessageBoxButton.OK, MessageBoxImage.Warning));

    internal static bool HasNick(ChatApp app, ChatNetwork network, Func<string, string?> ask, Func<string, bool> agrees, Action<string> refuse)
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
            if (ask(nick) is not { } typed)
            {
                return false;
            }

            nick = typed.Trim();
            var (problem, question) = Nicks.WhyDoubtful(nick);
            if (problem is not null)
            {
                refuse(problem + ".");
            }
            else if (question is null || agrees(question))
            {
                app.UseNick(nick);
                return true;
            }
        }
    }

    private void OnNetworkChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ChatNetwork.StateText) or nameof(ChatNetwork.State) or nameof(ChatNetwork.Title))
        {
            Refill(Selected);
        }
    }

    private void Refill(ChatNetwork? selected)
    {
        _list.Refill([.. _app.ListedNetworks.Select(n => new Entry(n, $"{n.Title}, {n.StateText}{(n.Config.ConnectAtStart ? ", auto-connect" : "")}"))], e => e.Network);
        if (_list.Rows<Entry>().FirstOrDefault(e => e.Network == selected) is { } entry)
        {
            _list.SelectedItem = entry;
        }
    }

    private void ListOnlyUsed(bool isWanted)
    {
        var p = _app.Preferences;
        p.ListsOnlyUsedNetworks = isWanted;
        _app.SaveSoon();
        Refill(Selected);
        if (_list.SelectedItem is null && _list.Items.Count > 0)
        {
            _list.SelectedIndex = 0;
        }

        _app.Announcer.Answer(Wording.Count(_list.Items.Count, "network", "networks"));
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

    /// <summary>The order here is that of the conversations too.</summary>
    private void Move(int by) => With(network =>
    {
        var hasMoved = _app.MoveListedNetwork(network, by);
        Refill(network);
        var all = _app.ListedNetworks.ToList();
        _app.Announcer.Answer(hasMoved ? $"{network.Title} is {all.IndexOf(network) + 1} of {all.Count}" : $"{network.Title} is {(by < 0 ? "first" : "last")} already");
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
        Refill(network);
    }

    private async Task ImportAsync()
    {
        var added = await ImportWindow.ForAsync(this, _app);
        foreach (var network in added)
        {
            // One of the well-known ones may have become it, which is watched already.
            network.PropertyChanged -= OnNetworkChanged;
            network.PropertyChanged += OnNetworkChanged;
        }

        if (added.Count > 0)
        {
            Refill(added[0]);
            _list.FocusRow();
        }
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

    /// <summary>The bouncer itself, without choosing one of its networks. Those come next, in its window.</summary>
    private void AddBouncer()
    {
        if (FieldsWindow.For(this, "Add bouncer", null, BouncerFields(_app)) is not [var kind, var host, var port, var tls, var user, var password, var device, var nick])
        {
            return;
        }

        var config = new NetworkConfig
        {
            Bouncer = kind == "0" ? BouncerKind.Soju : BouncerKind.Znc,
            Host = host,
            Port = int.Parse(port, System.Globalization.CultureInfo.InvariantCulture),
            UseTls = tls == "on",
            BouncerUser = user,
            Device = device,
            Nick = nick,
        };
        config.Name = ChatNetwork.NameOf(config.Bouncer);

        var added = NetworkEdits.Add(_app, config, new Dictionary<string, string> { [Secrets.Bouncer(config.Id)] = password });
        _ = added.ConnectAsync();
        (Chosen, OpensBouncer) = (added, true);
        DialogResult = true;
    }

    internal static Field[] BouncerFields(ChatApp app) =>
    [
        new("_Kind", "0", FieldKind.Choice) { Choices = ["soju", "ZNC"] },
        new("Server _address") { WhyNot = Field.Word },
        new("_Port", "6697") { WhyNot = BouncerWindow.Port },
        new("_Encrypt connection (TLS)", "on", FieldKind.Check),
        new("_Username") { WhyNot = Field.Word, Purpose = InputScopeNameValue.LogOnName },
        new("Pass_word", Kind: FieldKind.Password) { WhyNot = Field.Needed },
        new("Client _ID, a name for this computer (optional)", new NetworkConfig().Device) { WhyNot = d => d.Length == 0 ? null : Field.Word(d) },
        new("_Nick", app.UsualNick ?? "") { WhyNot = Field.Word, Purpose = InputScopeNameValue.LogOnName },
    ];

    private void Edit() => With(network =>
    {
        NetworkEditor.Edit(this, _app, network);
        Refill(network);
        _list.FocusRow();
    });

    private void Remove() => With(async network =>
    {
        if (await RemoveWindow.ForAsync(this, _app, network) is not { } forgetsHistory || !_app.Networks.Contains(network))
        {
            return;
        }

        network.PropertyChanged -= OnNetworkChanged;
        var all = _app.ListedNetworks.ToList();
        var next = all.ElementAtOrDefault(_list.SelectedIndex + 1) ?? all.ElementAtOrDefault(_list.SelectedIndex - 1);
        var removing = RemoveWindow.RemoveAsync(_app, network, forgetsHistory);
        Refill(next);
        _list.FocusRow();
        await removing;
    });

    /// <summary>A network with its state, which changes while the window is open.</summary>
    private sealed record Entry(ChatNetwork Network, string Text)
    {
        public override string ToString() => Text;
    }
}

/// <summary>Asks before a network is removed, and whether its history goes too.</summary>
internal sealed class RemoveWindow : Dialog
{
    private readonly CheckBox _history;

    internal RemoveWindow(Window owner, string name, string question)
        : base(owner, "Remove " + name)
    {
        var form = new Form();
        var note = form.AddNote(question);
        _history = form.AddCheck("Also delete its _history on this computer (can't be undone)", false);
        var cancel = MakeButton("Cancel", () => { }, isCancel: true);
        Fill(form, MakeButton("_Remove", () => DialogResult = true), cancel);
        Loaded += (_, _) => note.Focus();
    }

    internal static async Task RemoveAsync(ChatApp app, ChatNetwork network, bool forgetsHistory)
    {
        var problem = await app.RemoveNetworkAsync(network, forgetsHistory);
        app.Announcer.Answer(problem ?? $"Removed {network.Title}");
    }

    /// <summary>Whether to delete the history too, or null when it was cancelled.</summary>
    public static async Task<bool?> ForAsync(Window owner, ChatApp app, ChatNetwork network)
    {
        var (question, hasHistory) = await app.AskBeforeRemovingAsync(network);
        if (!hasHistory)
        {
            return ChoiceWindow.Agrees(owner, question, "Remove network", "_Remove network") ? false : null;
        }

        var window = new RemoveWindow(owner, network.Title, question);
        return window.ShowDialog() == true ? window._history.IsChecked == true : null;
    }
}

/// <summary>One network's settings.</summary>
internal sealed class NetworkEditor : Dialog
{
    private readonly ChatApp _app;
    private readonly NetworkConfig _config;
    private readonly Dictionary<string, string> _newSecrets = [];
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
    private readonly ComboBox _method;
    private readonly CheckBox _optional;
    private readonly TextBox _service;
    private readonly TextBox _command;
    private readonly TextBox _servicesHost;
    private readonly TextBox _byBouncer;
    private readonly CheckBox _usesPinned;
    private readonly CheckBox _sharesMutes;
    private readonly CheckBox _sharesPins;
    private readonly RowList _others = new("Other servers") { Empty = "No other servers", MinHeight = 60, MaxHeight = 140 };
    private string _firstOptions;
    private readonly ComboBox _firstKind;
    private readonly TextBox _firstLocal;
    private readonly TextBox _delay;
    private readonly TextBox _account;
    private readonly PasswordBox _password;
    private readonly TextBox _certificate;
    private readonly PasswordBox _certificatePassword;
    private readonly ComboBox _bouncer;
    private readonly TextBox _bouncerUser;
    private readonly PasswordBox _bouncerPassword;
    private readonly TextBox _bouncerNetwork;
    private readonly ComboBox _playback;
    private readonly CheckBox _clearsPlayback;
    private readonly TextBox _device;

    private readonly RowList _channels = new("Channels") { Empty = "No channels", Height = 160 };
    private readonly TextBox _commands;
    private readonly TextBox _userModes;

    private readonly TextBox _userName;
    private readonly TextBox _realName;
    private readonly PasswordBox _serverPassword;
    private readonly ComboBox _usesProxy;
    private readonly ComboBox _proxyKind;
    private readonly TextBox _proxyHost;
    private readonly TextBox _proxyPort;
    private readonly TextBox _proxyUser;
    private readonly PasswordBox _proxyPassword;
    private readonly TextBox _encoding;
    private readonly TextBox _trusted;
    private readonly string _trustedBefore;

    /// <param name="typed">Passwords that were given already, by the names they are kept under.</param>
    internal NetworkEditor(Window owner, ChatApp app, NetworkConfig config, bool isNew, IReadOnlyDictionary<string, string>? typed = null)
        : base(owner, isNew ? "Add network" : $"Edit {config}", canResize: true)
    {
        Size(760, 600);
        _app = app;
        _config = config;
        _firstOptions = config.ServerOptions;
        string? Secret(string name) => typed?.GetValueOrDefault(name) ?? app.Secrets.Find(name);
        foreach (var (name, value) in typed ?? new Dictionary<string, string>())
        {
            _newSecrets[name] = value;
        }


        var server = new Form();
        _name = server.AddText("_Name", config.Name);
        _host = server.AddText("Server _address", config.Host);
        _port = server.AddText("_Port", config.Port.ToString(CultureInfo.InvariantCulture));
        _usesTls = server.AddCheck("_Encrypt connection (TLS)", config.UseTls);
        _serverPassword = server.AddPassword("Server pass_word (if required)", Secret(Secrets.Server(config.Id)));
        _trustedBefore = string.Join(' ', config.AcceptedCertificates);
        _trusted = server.AddText("_Trust the certificate with this fingerprint (blank to need a valid one)", _trustedBefore);
        _connects = server.AddCheck("Auto-_connect at startup", config.ConnectAtStart);
        _firstKind = server.AddChoice("IP ver_sion for this server", ["As for the network", "IPv4 only", "IPv6 only"], 0);
        _firstLocal = server.AddText("Local address (_blank for that of the network)", "");
        ShowFirstOptions();
        _checks.Add((_firstLocal, LocalProblem));
        server.Add("_Other servers, tried in turn when that one can't be reached", _others);
        ShowServers([.. config.Servers.Skip(config.Host.Trim().Length > 0 ? 1 : 0).Select(s => new ServerRow(s, Secret(NetworkEdits.PasswordName(config, s)) ?? "", config.UseTls))]);
        var servers = new WrapPanel { Margin = new Thickness(0, 0, 0, 12) };
        var addServer = MakeButton("Add ser_ver…", () => ChangeServer(null));
        addServer.Margin = new Thickness(0);
        servers.Children.Add(addServer);
        servers.Children.Add(MakeButton("E_dit server…", () => ChangeServer(_others.SelectedItem as ServerRow)));
        servers.Children.Add(MakeButton("_Remove server", RemoveServer));
        servers.Children.Add(MakeButton("Ma_ke it the first", MakeFirst));
        server.Children.Add(servers);
        _others.Chosen += r => ChangeServer(r as ServerRow);
        var color = server.AddText("Co_lor of its mark in the buffer list, such as blue (blank for none)", config.Color);
        server.Children.Add(ColorFields.Buttons(this, color, app.Announcer.Answer, "C_hoose a color…"));
        _checks.Add((color, NickColors.WhyNot));
        _apply.Add(() => config.Color = NickColors.Kept(color.Text));

        var proxy = new Form();
        _usesProxy = proxy.AddChoice("Pro_xy", ["As in Settings", "One of its own", "None"], (int)config.ProxyUse);
        _proxyKind = proxy.AddChoice("Proxy _type", ["SOCKS5", "HTTP"], (int)config.ProxyKind);
        _proxyHost = proxy.AddText("Proxy a_ddress", config.ProxyHost);
        _proxyPort = proxy.AddText("Proxy po_rt", config.ProxyPort.ToString(CultureInfo.InvariantCulture));
        _proxyUser = proxy.AddText("Proxy _username", config.ProxyUser);
        _proxyPassword = proxy.AddPassword("Proxy pa_ssword", Secret(Secrets.Proxy(config.Id)));

        var advanced = new Form();
        Own(advanced, "_IP version", "ip_version", SettingsWindow.AddressKinds);
        Own(advanced, "Go over to IP_v4 when a connection over IPv6 broke, until AppleCat is closed", "ipv4_fallback");
        Own(advanced, "_Local address (blank for any)", "local_address");
        Own(advanced, "Seconds that a server has to _take the connection", "connect_timeout");
        Choice(advanced, "_Sending speed", ["Normal", "Slow", "Fast", "Unlimited (your own server)"], (int)config.Pace, v => config.Pace = (NetworkPace)v);
        Own(advanced, "_Milliseconds between lines at normal speed (0 for no wait)", "send_delay");
        Own(advanced, "Li_nes sent at once before the wait begins", "send_at_once");
        _encoding = advanced.AddText("Fallback encodin_g, such as windows-1251", config.OldEncoding);
        Check(advanced, "Also send messages in the _fallback encoding", config.SendsOldEncoding, v => config.SendsOldEncoding = v);
        // Not Click, which doesn't come when a screen reader or voice control changes the box.
        _usesProxy.SelectionChanged += (_, _) => ShowProxy();
        var again = new Form();
        Check(again, "_Reconnect after losing the connection", config.Reconnects, v => config.Reconnects = v);
        Own(again, "_Seconds before connecting again (each try after waits twice as long)", "reconnect_seconds");
        Own(again, "_Most seconds between two tries", "reconnect_longest");
        Own(again, "_Give up after this many failed tries (0 to keep trying)", "reconnect_tries");
        Own(again, "_Channels to join again", "rejoin_channels", SettingsWindow.RejoinKinds);
        Own(again, "Seconds _between two checks that the server is still there", "ping_seconds");
        Own(again, "Seconds to wait for _an answer to a connection check", "ping_timeout");
        _pages.Add("Connection", ("Server", server), ("Reconnecting", again), ("Proxy", proxy), ("Advanced", advanced), ("Server features", Capabilities()));

        var identity = new Form();
        _nick = identity.AddText("Ni_ck", config.Nick.Length > 0 ? config.Nick : app.UsualNick, purpose: InputScopeNameValue.LogOnName);
        _otherNicks = identity.AddText("_Alternate nicks, separated by spaces", string.Join(' ', config.OtherNicks));
        _realName = identity.AddText("_Real name", config.RealName, purpose: InputScopeNameValue.PersonalFullName);
        _userName = identity.AddText("_Username (ident)", config.UserName, purpose: InputScopeNameValue.LogOnName);
        _userModes = identity.AddText("Your _modes, such as +ix", config.UserModes);

        var login = new Form();
        _byBouncer = login.AddNote("Your bouncer logs in to this network. How to log in to the bouncer is on the Bouncer tab.");
        _login = login.AddChoice("_Login method", ["None", "SASL password", "SASL EXTERNAL (certificate)", "NickServ password", "SASL ECDSA (certificate's key)"], (int)config.Login);
        _account = login.AddText("Account na_me (blank for your nick)", config.Account, purpose: InputScopeNameValue.LogOnName);
        _password = login.AddPassword("Pass_word", Secret(Secrets.Account(config.Id)));
        _method = login.AddChoice("SASL mec_hanism", ["Automatic", "SCRAM-SHA-512", "SCRAM-SHA-256", "PLAIN"], (int)config.SaslMethod);
        _optional = login.AddCheck("_Stay connected if login fails (others may see your address)", config.ConnectsWithoutLogin);
        _answers = login.AddCheck("Identify when NickSer_v asks", config.AnswersNickServ);
        _service = login.AddText("Service _name (blank for NickServ)", config.NickServName);
        _command = login.AddText("Lo_gin command (blank for IDENTIFY), such as AUTH $account $password", config.NickServCommand);
        _servicesHost = login.AddText("Services _host (blank to trust the first that answers)", config.NickServAddress);
        var uploads = login.AddText("Other hosts that may get my password for _uploads, one per line", string.Join(Environment.NewLine, config.UploadHosts), hasLines: true);
        _apply.Add(() => config.UploadHosts = SettingsWindow.Lines(uploads.Text));

        var bouncer = new Form();
        _bouncer = bouncer.AddChoice("_Bouncer", ["None", "ZNC", "soju"], (int)config.Bouncer);
        _bouncerUser = bouncer.AddText("_Username", config.BouncerUser, purpose: InputScopeNameValue.LogOnName);
        _bouncerPassword = bouncer.AddPassword("Pass_word", Secret(Secrets.Bouncer(config.Id)));
        _bouncerNetwork = bouncer.AddText("_Network on the bouncer", config.BouncerNetwork);
        _device = bouncer.AddText("Client _ID", config.Device);
        _playback = bouncer.AddChoice("_Playback", ["Missed messages", "All", "None"], (int)config.Playback);
        _clearsPlayback = bouncer.AddCheck("_Clear playback once received (affects your other clients)", config.ClearsPlayback);
        _usesPinned = bouncer.AddCheck("Log in with the _certificate instead of the password", config.UsesBouncerCertificate);
        _sharesMutes = bouncer.AddCheck("Share _muted buffers with your other clients", config.SharesMutes);
        _sharesPins = bouncer.AddCheck("Share pinned buffers with your _other clients", config.SharesPins);
        Own(bouncer, "Always _show the bouncer in the buffer list", "show_bouncers");

        var certificate = new Form();
        _certificate = certificate.AddText("Certificate _file (blank for none)", config.CertificateFile);
        _certificatePassword = certificate.AddPassword("Certificate pass_word", Secret(Secrets.Certificate(config.Id)));
        var files = new WrapPanel { Margin = new Thickness(0, 0, 0, 12) };
        var browse = MakeButton("_Browse…", Browse);
        browse.Margin = new Thickness(0);
        files.Children.Add(browse);
        files.Children.Add(MakeButton("_Make a certificate", MakeCertificate));
        certificate.Children.Add(files);
        certificate.AddNote("Your account or bouncer has to know the certificate. After connecting with it, type /certificate add.");

        _bouncer.SelectionChanged += (_, _) => ShowLogin();
        _login.SelectionChanged += (_, _) => ShowLogin();
        _pages.Add("Identity and login", ("Identity", identity), ("Login", login), ("Bouncer", bouncer), ("Certificate", certificate));

        var channels = new Form();
        channels.Add("C_hannels", _channels);
        ShowChannels([.. config.Channels.Where(NetworkEdits.IsInList).Select(c => new Entry(c.Name, c.HasKey, NetworkEdits.JoinsOnConnect(config, c.Name), c.Bots, Secret(Secrets.ChannelCommand(config.Id, c.Name)) ?? ""))]);
        _channels.Chosen += r => ChangeChannel(r as Entry);
        var buttons = new WrapPanel { Margin = new Thickness(0, 0, 0, 12) };
        var add = MakeButton("_Add…", () => ChangeChannel(null));
        add.Margin = new Thickness(0);
        buttons.Children.Add(add);
        buttons.Children.Add(MakeButton("_Edit…", () => ChangeChannel(_channels.SelectedItem as Entry)));
        buttons.Children.Add(MakeButton("_Remove", RemoveChannel));
        channels.Children.Add(buttons);
        _commands = channels.AddText("_Commands to run on connect, one per line", string.Join(Environment.NewLine, config.CommandsOnConnect), hasLines: true);
        channels.AddVariables(app.AllVariables, hasPlace: false, "_Variables for commands");
        _delay = channels.AddText("_Wait before commands and joins (seconds)", config.JoinDelay.ToString(CultureInfo.CurrentCulture));
        _pages.Add("On connect", channels);

        _pages.Add("Messages", ("Highlights and filters", Filters()), ("Private chats", Chats()), ("Where messages go", Routes()));
        _pages.Add("Channels", ("Joining", Joining()), ("What channels show", Places()), ("For ops", Ops()));
        _pages.Add("Speech", Heard());
        _pages.Add("Sounds and notifications", Alerts());
        _pages.Add("Default messages", ("Quit, part, kick and away", Defaults()), ("CTCP replies", Replies()));
        _pages.Add("History and logs", Logs());

        ShowLogin();
        ShowProxy();
        Fill(_pages, MakeButton("OK", Accept, isDefault: true), MakeButton("Cancel", () => { }, isCancel: true));
        Loaded += (_, _) => _pages.FocusName();
    }

    private readonly List<Action> _apply = [];
    private readonly List<(TextBox Field, Func<string, string?> WhyNot)> _checks = [];
    private TextBox? _hidden;
    private TextBox? _shown;

    private void Choice(Form form, string label, string[] choices, int value, Action<int> keep)
    {
        var box = form.AddChoice(label, choices, value);
        _apply.Add(() => keep(Math.Max(0, box.SelectedIndex)));
    }

    private static void Check(List<Action> apply, Form form, string label, bool value, Action<bool> keep)
    {
        var box = form.AddCheck(label, value);
        apply.Add(() => keep(box.IsChecked == true));
    }

    private void Check(Form form, string label, bool value, Action<bool> keep) => Check(_apply, form, label, value, keep);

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

    /// <summary>The same for a setting of the program, by the name that commands have for it.</summary>
    private void Own(Form form, string label, string name, params string[] choices)
    {
        var option = Options.Overridable.First(o => o.Name == name);
        var usual = option.Read(_app.Preferences);
        var value = _config.Own.GetValueOrDefault(name, usual);
        Func<string> read;
        if (option.IsSwitch)
        {
            var box = form.AddCheck(label, value == "on");
            read = () => box.IsChecked == true ? "on" : "off";
        }
        else if (choices.Length == 0)
        {
            var box = form.AddText(label, value);
            _checks.Add((box, t => option.Write(new Preferences(), t)));
            read = () => box.Text.Trim();
        }
        else
        {
            var at = option.Choices.IndexOf(value.Split(' ', 2)[0]);
            var box = form.AddChoice(label, choices, at);
            read = () => box.SelectedIndex < 0 || box.SelectedIndex == at ? value : option.Choices[box.SelectedIndex];
        }

        _apply.Add(() =>
        {
            var now = read();
            if (now == value)
            {
                return;
            }

            if (now == usual)
            {
                _config.Own.Remove(name);
            }
            else
            {
                _config.Own[name] = now;
            }
        });
    }

    private Form Filters()
    {
        var (f, c) = (new Form(), _config);
        var words = f.AddText("Extra _highlight words, one per line (* is a wildcard)", string.Join(Environment.NewLine, c.MentionWords), hasLines: true);
        _apply.Add(() => c.MentionWords = SettingsWindow.Lines(words.Text));
        var texts = f.AddText("Message _filters, one per line (* is a wildcard)", string.Join(Environment.NewLine, c.Filters), hasLines: true);
        _apply.Add(() => c.Filters = SettingsWindow.Lines(texts.Text));
        Own(f, "My _nick is a highlight word", "highlight_nick");
        _hidden = LevelsWindow.AddField(this, f, "Hidden _levels", c.Hidden);
        _shown = LevelsWindow.AddField(this, f, "Levels to _show here that Settings hides", c.Shown);
        Own(f, "Hide _joins, parts, quits and nick changes from inactive nicks", "smart_filter");
        Own(f, "Look up the _titles of links in new messages", "link_titles");
        return f;
    }

    /// <summary>What servers offer besides plain IRC. All of it is used unless it is turned off here.</summary>
    private Form Capabilities()
    {
        var f = new Form();
        f.AddNote("What AppleCat uses when the server offers it (IRCv3 capabilities). Turn one off when it makes trouble there. It counts from the next connection, and /cap tells what is used now.");
        foreach (var its in ServerCapabilities.All)
        {
            Check(f, its.IsForBouncers ? $"Bouncers: {char.ToLowerInvariant(its.Title[0])}{its.Title[1..]}" : its.Title, !ServerCapabilities.IsOff(_config, its), v => ServerCapabilities.Turn(_config, its, v));
        }

        return f;
    }

    private Form Joining()
    {
        var f = new Form();
        Own(f, "_Go to a channel when you join it", "focus_joined");
        Own(f, "Show the _topic when you join a channel", "show_topic_on_join");
        Own(f, "_List nicks when you join a channel", "names_on_join");
        Own(f, "List nicks only in channels with up to this many _people (0 for any number)", "names_on_join_limit");
        Own(f, "Ask the server for addresses, accounts and more of the people in a channel you _join", "channel_sync");
        Own(f, "Ask for addresses and accounts only in channels with up to this _many people", "channel_max_who_sync");
        Own(f, "Most accounts to look up when many people join at once, where the server doesn't say them (_0 for none)", "account_max_chase");
        Own(f, "Join any channel when _invited", "join_on_invite");
        Own(f, "Join when invited to one of my auto-join _channels", "join_auto_chans_on_invite");
        Own(f, "_Ask whether to join channels when invited", "invite_ask");
        Own(f, "_Rejoin a channel after being kicked", "rejoin_after_kick");
        Own(f, "Try again every five minutes when a channel is _unavailable for now, as after a netsplit", "channels_rejoin_unavailable");
        return f;
    }

    private Form Ops()
    {
        var f = new Form();
        Own(f, "_Ban by default", "ban_type", ChannelWindow.BanKinds);
        Own(f, "With /kickban, _kick before the ban", "kick_first_on_kickban");
        Own(f, "/kn_ockout lets someone in again after (minutes)", "knockout_time");
        Own(f, "Most people that a _wildcard may stand for, as in /kick ann* (0 for any number)", "max_wildcard_modes");
        Own(f, "/wall writes to other ops _as ($0 is the channel and $1- the message)", "wall_format");
        Own(f, "Your own modes after becoming a _server operator, such as +s", "opermode");
        return f;
    }

    private Form Places()
    {
        var f = new Form();
        Own(f, "Show /names in _columns", "names_columns");
        Own(f, "_Most columns for /names (0 for as many as fit)", "names_max_columns");
        Own(f, "Lo_ngest line of /names, in characters (0 for the width of the list)", "names_max_width");
        Own(f, "Show hosts in joins, parts and _quits", "show_hosts");
        Own(f, "Group joins, _parts and quits in a row into one line", "group_traffic");
        Own(f, "Show a quit in only one channel, with the names o_f all of them", "show_quit_once");
        Own(f, "In a buffer with several channels, tell once who joins or leaves more than one of them", "show_joins_once");
        Own(f, "Show in channels when people go away and come bac_k", "show_away");
        Own(f, "Show who goes away _or comes back only in the current channel", "show_away_once");
        Own(f, "_Include away messages, also my own", "show_away_message");
        Own(f, "Tell chan_ges of modes in words", "show_modes_in_words");
        Own(f, "Show the account and _real name of who joins", "show_extended_join");
        Own(f, "Show who _logs in to an account or out of it", "show_account_notify");
        Own(f, "Show _your own new nick only once", "show_own_nickchange_once");
        Own(f, "Show a notice to you _about a channel, such as [#cats], in that channel", "notice_channel_context");
        Own(f, "Look for who left when /_whois finds nobody", "auto_whowas");
        return f;
    }

    private Form Chats()
    {
        var (f, c) = (new Form(), _config);
        Own(f, "_Open a private chat when you use /msg", "autocreate_own_query");
        Own(f, "Go to a pri_vate chat when it opens", "autofocus_query");
        Own(f, "_Keep the chat when someone writes from another nick, but the same address", "query_track_nick_changes");
        Own(f, "_Levels that open a private chat", "autocreate_query_level");
        var known = f.AddText("People whose messages never wait as _requests, one nick per line", string.Join(Environment.NewLine, c.Known), hasLines: true);
        _apply.Add(() => c.Known = SettingsWindow.Lines(known.Text));
        Own(f, "Mark me back when I _send a message", "back_on_message");
        Own(f, "Answer private messages while I'm _away, once for each person", "away_answer");
        Own(f, "Ans_wer", "away_answer_text");
        Own(f, "Answer the same person a_gain after (minutes, 0 for once until I'm back)", "away_answer_again");
        Own(f, "Show someone's away _message only once", "away_reply_once");
        Maybe(f, "Send t_yping notifications", _config.SendsTyping, _app.Preferences.SendsTyping, v => _config.SendsTyping = v);
        return f;
    }

    private Form Routes()
    {
        var f = new Form();
        string[] routes = ["Status window", "Status window and current buffer", "All buffers"];
        Own(f, "Show _errors in", "route_errors", routes);
        Own(f, "Also show _channel errors in", "route_channel_errors", "None", "Current buffer", "All buffers");
        Own(f, "Show _invites in", "route_invites", routes);
        Own(f, "Show _wallops in", "route_wallops", routes);
        Own(f, "Show message of the _day (MOTD)", "show_motd");
        Own(f, "Show the server's _greeting, such as its version and how many people are there", "show_greeting");
        Own(f, "Show what the server s_upports when connecting (005)", "show_server_support");
        Own(f, "Show what the server _offers and what is used of it (IRCv3 capabilities)", "show_capabilities");
        return f;
    }

    /// <summary>What is heard from this network, where it differs from the others.</summary>
    private Form Heard()
    {
        var (f, c) = (new Form(), _config);
        var formats = c.SpeechFormats;
        Check(f, "_Speech", c.Spoken.IsOn ?? true, v => c.Spoken.IsOn = v ? null : false);
        var usual = _app.Preferences.SpokenLevels;
        var spoken = LevelsWindow.AddField(this, f, "Spoken _levels", (usual | c.AlsoSpoken) & ~c.Unspoken);
        var before = spoken.Text;
        _checks.Add((spoken, LevelsWindow.WhyNot));
        _apply.Add(() =>
        {
            var chosen = Levels.None;
            if (spoken.Text != before && LevelText.Change(spoken.Text, ref chosen) is null)
            {
                var general = _app.Preferences.SpokenLevels;
                c.AlsoSpoken = chosen & ~general;
                c.Unspoken = general & ~chosen;
            }
        });
        Own(f, "Messages in the _current buffer", "speech_open");
        Maybe(f, "Messages in _other channels", c.Spoken.WhenNotOpen, _app.Preferences.SpeaksOtherChannels, v => c.Spoken.WhenNotOpen = v);
        Own(f, "What ser_vers say while another buffer is open", "speech_servers");
        Own(f, "_Mentions", "speech_mentions");
        Own(f, "_Private messages", "speech_private");
        Own(f, "Your o_wn messages", "speech_own");
        Own(f, "Say formatt_ing", "speech_formatting", SettingsWindow.FormattingChoices);
        Own(f, "Connec_tion status", "speech_connection");
        Own(f, "_Friends going online and offline", "speech_friends");
        Own(f, "Topic when you _join a channel", "speech_topic_on_join");
        Own(f, "T_yping in", "speech_typing", SettingsWindow.TypingChoices);
        Own(f, "Who is typing, in the background", "speech_typing_background");
        Own(f, "Who goes _away and comes back, where that is shown", "speech_away");
        Own(f, "Who goes away and comes back, in the back_ground", "speech_away_background");
        var silent = f.AddText("_Don't speak messages containing (one per line, * is a wildcard)", string.Join(Environment.NewLine, c.SpeechFilters), hasLines: true);
        _apply.Add(() => c.SpeechFilters = SettingsWindow.Lines(silent.Text));
        FormatsWindow.AddTo(f, this, SpeechFormats.Speech, "M_essages are read as", () => formats, v => formats = v, _app.Preferences.SpeechFormats);
        var name = f.AddText("Spoken _name (blank for network name)", c.SpokenName);
        _apply.Add(() => c.SpokenName = name.Text.Trim());
        Check(f, "Don't speak in the _background", c.Spoken.InBackground == false, v => c.Spoken.InBackground = v ? false : null);
        Own(f, "S_ummarize busy channels", "speech_summary");
        Own(f, "Read this many messages of a busy channel before summarizing", "speech_busy_count");
        Own(f, "Seconds in which messages of a busy channel are counted", "speech_busy_seconds");
        _apply.Add(() => c.SpeechFormats = formats);
        return f;
    }

    private Form Alerts()
    {
        var (f, c) = (new Form(), _config);
        Check(f, "S_ounds", !c.MutesSounds, v => c.MutesSounds = !v);
        Check(f, "Windows no_tifications", !c.MutesNotifications, v => c.MutesNotifications = !v);
        Own(f, "_Mentions and highlight words", "notify_mentions");
        Own(f, "_Private messages", "notify_private");
        Own(f, "When you are _kicked", "notify_kicks");
        Own(f, "When a _connection is lost", "notify_connection");
        Own(f, "When it is connected _again", "notify_reconnect");
        Own(f, "Errors from ser_vers and connections", "notify_errors");
        Own(f, "When a _login fails", "notify_login");
        Own(f, "When fri_ends come online", "notify_friends");
        Own(f, "Check which friends are online every (minutes), on servers that don't tell", "notify_check_time");
        Own(f, "Check whether friends are away every (minutes, 0 for never)", "notify_whois_time");
        Own(f, "_Reactions to your messages", "notify_reactions");
        Own(f, "Sho_w encrypted message text in notifications", "notify_encrypted");
        var friends = f.AddText("_Friends, one nick per line", string.Join(Environment.NewLine, c.Friends), hasLines: true);
        _apply.Add(() => c.Friends = SettingsWindow.Lines(friends.Text));
        return f;
    }

    private Form Logs()
    {
        var (f, c) = (new Form(), _config);
        Maybe(f, "_Save message history", c.KeepsHistory, _app.Preferences.KeepsHistory, v => c.KeepsHistory = v);
        Own(f, "Messages to _get from the server after being away (0 for none)", "history_fetch");
        Own(f, "Save _encrypted messages", "keep_encrypted");
        Own(f, "Save _joins, parts, quits and other events", "keep_events");
        Maybe(f, "Log to _text files", c.Logs, _app.Preferences.WritesLogs, v => c.Logs = v);
        var logName = f.AddText("Log file _name pattern (blank for the same as other networks)", c.LogName ?? "");
        _checks.Add((logName, t => t.Trim().Length == 0 ? null : LogStyle.WhyNotName(t.Trim())));
        _apply.Add(() => c.LogName = logName.Text.Trim() is { Length: > 0 } name ? name : null);
        return f;
    }

    /// <summary>What others there get to see without the user typing it. What is empty is as in the settings.</summary>
    private Form Defaults()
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
        Text("_Nick while I'm away, such as $N|away", c.AwayNick, v => c.AwayNick = string.Concat(v.Where(x => !char.IsWhiteSpace(x))));
        f.AddVariables(_app.AllVariables, hasPlace: true);
        return f;
    }

    private Form Replies()
    {
        var f = new Form();
        var replies = f.AddText("C_TCP replies, one per line, such as VERSION AppleCat (a name alone for no reply)", CtcpText.Write(_config.CtcpReplies), hasLines: true);
        _apply.Add(() => _config.CtcpReplies = CtcpText.Read(replies.Text));
        f.AddVariables(_app.AllVariables, hasPlace: false);
        return f;
    }

    /// <summary>Asks for a new network, and gives it when there is one. It isn't connected to yet.</summary>
    /// <param name="typed">Passwords that were given already, by the names they are kept under.</param>
    public static ChatNetwork? Add(Window owner, ChatApp app, NetworkConfig? start = null, string? channelKey = null, IReadOnlyDictionary<string, string>? typed = null)
    {
        var config = start ?? new NetworkConfig();
        var window = new NetworkEditor(owner, app, config, isNew: true, typed);
        if (channelKey is not null)
        {
            window._newSecrets[Secrets.ChannelKey(config.Id, config.Channels[0].Name)] = channelKey;
        }

        if (window.ShowDialog() != true)
        {
            return null;
        }

        return NetworkEdits.Add(app, config, window.SecretsTyped());
    }

    /// <param name="start">The settings to begin with, when something in them was changed before.</param>
    /// <param name="typed">Passwords that were given with them.</param>
    public static void Edit(Window owner, ChatApp app, ChatNetwork network, NetworkConfig? start = null, IReadOnlyDictionary<string, string>? typed = null)
    {
        var before = network.Config.Copy();
        var config = start ?? before.Copy();
        var window = new NetworkEditor(owner, app, config, isNew: false, typed);
        if (window.ShowDialog() != true)
        {
            return;
        }

        if (window.SaveChanges(network, before) && ChoiceWindow.Agrees(
            owner, "Reconnect now to use the changes?", network.Title, "_Reconnect", accepts: true))
        {
            _ = Reconnect(network);
        }
    }

    internal bool SaveChanges(ChatNetwork network, NetworkConfig before) =>
        NetworkEdits.Change(network, before, _config, SecretsTyped(), _trusted.Text.Trim() != _trustedBefore ? _config.AcceptedCertificates : null);

    private static async Task Reconnect(ChatNetwork network)
    {
        await network.DisconnectAsync();
        await network.ConnectAsync();
    }

    private void ShowLogin()
    {
        var hasBouncer = _bouncer.SelectedIndex > 0;
        var login = hasBouncer ? LoginKind.None : (LoginKind)Math.Max(0, _login.SelectedIndex);
        var isZnc = _bouncer.SelectedIndex == (int)BouncerKind.Znc;
        void Shown(bool isShown, params Control[] fields) => Array.ForEach(fields, f => Form.Show(f, isShown));
        Shown(hasBouncer, _bouncerUser, _bouncerPassword, _bouncerNetwork, _device);
        Shown(isZnc, _playback, _clearsPlayback);
        Shown(hasBouncer && !isZnc, _usesPinned, _sharesMutes, _sharesPins);
        _byBouncer.Visibility = hasBouncer ? Visibility.Visible : Visibility.Collapsed;
        Shown(!hasBouncer, _login);
        Shown(login != LoginKind.None, _account);
        Shown(login is LoginKind.Password or LoginKind.NickServ, _password, _answers);
        Shown(login == LoginKind.NickServ, _service, _command, _servicesHost);
        Shown(login == LoginKind.Password, _method);
        Shown(login != LoginKind.NickServ && login != LoginKind.None, _optional);
    }

    private void ShowProxy()
    {
        foreach (var control in new Control[] { _proxyKind, _proxyHost, _proxyPort, _proxyUser, _proxyPassword })
        {
            Form.Show(control, _usesProxy.SelectedIndex == (int)ProxyUse.On);
        }
    }

    private void Browse()
    {
        var dialog = new OpenFileDialog { Filter = "Certificates|*.pfx;*.p12;*.pem|All files|*.*" };
        if (dialog.Ask(this))
        {
            _certificate.Text = dialog.FileName;
        }
    }

    private void MakeCertificate()
    {
        if (_certificate.Text.Trim().Length > 0)
        {
            Refuse("This network has a certificate already. Clear the field to make another.", _certificate);
            return;
        }

        try
        {
            (_certificate.Text, _certificatePassword.Password) = OwnCertificate.MakeFor(_app, _config);
            _app.Announcer.Answer("Certificate made");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.Cryptography.CryptographicException)
        {
            Refuse("The certificate can't be saved: " + e.Message, _certificate);
        }
    }

    /// <summary>Adds a channel, or changes one with all that goes with it.</summary>
    private void ChangeChannel(Entry? old)
    {
        var key = old is { HasKey: true } ? _newSecrets.GetValueOrDefault(Secrets.ChannelKey(_config.Id, old.Name)) ?? _app.Secrets.Find(Secrets.ChannelKey(_config.Id, old.Name)) ?? "" : "";
        if (FieldsWindow.For(
            this,
            old is null ? "Add channel" : "Edit channel",
            null,
            new("_Channel", old?.Name ?? "#")
            {
                WhyNot = c => ServerRules.Default.ReadChannelName(c) is not { } typed ? "Invalid channel name"
                    : _channels.Rows<Entry>().Any(e => e != old && e.Name.Equals(typed, StringComparison.OrdinalIgnoreCase)) ? $"{typed} is in the list already. Edit that one" : null,
            },
            new("_Key (optional)", key, FieldKind.Password),
            new("_Join when connecting", old?.IsJoined == false ? "off" : "on", FieldKind.Check),
            new("Commands to _run after joining, with ; between them", old?.Commands ?? ""),
            new("Only when one of these _bots is there, nicks or masks (blank for always, @ in front for an op)", old?.Bots ?? "")) is not [var name, var newKey, var joins, var commands, var bots])
        {
            return;
        }

        var channel = ServerRules.Default.ReadChannelName(name)!;
        var entries = _channels.Rows<Entry>().ToList();
        var at = old is null ? -1 : entries.IndexOf(old);
        if (old is not null && !old.Name.Equals(channel, StringComparison.OrdinalIgnoreCase))
        {
            Forget(old);
        }

        var changed = new Entry(channel, newKey.Length > 0, joins == "on", bots, NetworkDraft.JoinCommands(NetworkDraft.ReadCommands(commands)));
        entries.RemoveAll(e => e == old || e.Name.Equals(channel, StringComparison.OrdinalIgnoreCase));
        entries.Insert(at < 0 ? entries.Count : Math.Min(at, entries.Count), changed);
        (_newSecrets[Secrets.ChannelKey(_config.Id, channel)], _newSecrets[Secrets.ChannelCommand(_config.Id, channel)]) = (newKey, changed.Commands);
        ShowChannels(entries);
        _channels.FocusRow(changed);
    }

    private void Forget(Entry gone) =>
        _newSecrets[Secrets.ChannelKey(_config.Id, gone.Name)] = _newSecrets[Secrets.ChannelCommand(_config.Id, gone.Name)] = "";

    private void ShowChannels(List<Entry> entries) => _channels.Refill(entries, e => e.Name);

    private void RemoveChannel()
    {
        if (_channels.SelectedItem is Entry gone)
        {
            var index = _channels.SelectedIndex;
            var entries = _channels.Rows<Entry>().Where(e => e != gone).ToList();
            Forget(gone);
            ShowChannels(entries);
            _channels.FocusRow(entries.Count == 0 ? null : entries[Math.Min(index, entries.Count - 1)]);
        }
    }

    private void ShowServers(List<ServerRow> rows) => _others.Refill(rows, r => r.ToString());

    /// <summary>Adds another server of the network, or changes one.</summary>
    private void ChangeServer(ServerRow? old)
    {
        var its = old?.Server;
        var isEncrypted = _usesTls.IsChecked == true;
        if (FieldsWindow.For(
            this,
            old is null ? "Add server" : "Edit server",
            null,
            new("Server _address", its?.Host ?? "") { WhyNot = static t => TypedServer.Read(t) is { Server: null, Problem: { } wrong } ? wrong : null },
            new("_Port", (its?.PortIn(isEncrypted) ?? 6697).ToString(CultureInfo.InvariantCulture)) { WhyNot = static t => TypedServer.ReadPort(t) is null ? "The port is a number from 1 to 65535, usually 6697" : null },
            new("_Encrypt connection (TLS)", its?.IsEncrypted(isEncrypted) == false ? "off" : "on", FieldKind.Check),
            new("Pass_word (if required)", old?.Password ?? "", FieldKind.Password),
            new("_IP version", $"{(int)(its?.AddressKind ?? AddressKind.Any)}", FieldKind.Choice) { Choices = ["As for the network", "IPv4 only", "IPv6 only"] },
            new("_Local address (blank for that of the network)", its?.LocalAddress ?? "") { WhyNot = LocalProblem }) is not [var host, var port, var tls, var password, var kind, var local])
        {
            return;
        }

        // An address with its port, or a link, counts more than the field with the usual one.
        var typed = TypedServer.Read(host).Server!;
        var changed = new ServerRow(
            new ServerEntry(typed.Host, typed.Port ?? TypedServer.ReadPort(port)!.Value.Number)
            {
                UsesTls = typed.UsesTls ?? tls == "on",
                AddressKind = kind == "0" ? null : (AddressKind)int.Parse(kind, CultureInfo.InvariantCulture),
                LocalAddress = local,
            },
            password.Length > 0 ? password : typed.Password ?? "",
            isEncrypted);
        var rows = _others.Rows<ServerRow>().ToList();
        if (First() is { } main && IsSame(main, changed))
        {
            MessageBox.Show(this, $"{changed.Server.Host} with that port is the first server already. It is in the fields above the list.", Title, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (rows.Find(r => r != old && IsSame(r, changed)) is { } twin)
        {
            MessageBox.Show(this, $"{changed.Server.Host} is in the list already with that port. Edit that one.", Title, MessageBoxButton.OK, MessageBoxImage.Warning);
            _others.FocusRow(twin);
            return;
        }

        if (old is null)
        {
            rows.Add(changed);
        }
        else
        {
            rows[rows.IndexOf(old)] = changed;
        }

        ShowServers(rows);
        _others.FocusRow(changed);
    }

    /// <summary>One password is kept for each address and port, so the same server twice would lose one.</summary>
    private bool IsSame(ServerRow one, ServerRow other)
    {
        var isEncrypted = _usesTls.IsChecked == true;
        return one.Server.Host.Equals(other.Server.Host, StringComparison.OrdinalIgnoreCase) && one.Server.PortIn(isEncrypted) == other.Server.PortIn(isEncrypted);
    }

    private void RemoveServer()
    {
        if (_others.SelectedItem is ServerRow gone)
        {
            var index = _others.SelectedIndex;
            var rows = _others.Rows<ServerRow>().Where(r => r != gone).ToList();
            ShowServers(rows);
            _others.FocusRow(rows.Count == 0 ? null : rows[Math.Min(index, rows.Count - 1)]);
        }
    }

    private static string? LocalProblem(string text) => text.Length > 0 && !System.Net.IPAddress.TryParse(text, out _)
        ? "Type one of this computer's addresses, such as 192.168.1.20" : null;

    private void ShowFirstOptions()
    {
        var first = ServerEntry.Read($"x {_firstOptions}");
        _firstKind.SelectedIndex = (int)(first?.AddressKind ?? AddressKind.Any);
        _firstLocal.Text = first?.LocalAddress ?? "";
    }

    /// <summary>Puts the chosen server in the fields above, and what was there into the list.</summary>
    private void MakeFirst() => MakeFirst(Refuse);

    internal void MakeFirst(Action<string, Control> refuse)
    {
        if (_others.SelectedItem is not ServerRow chosen)
        {
            return;
        }

        if (_host.Text.Trim().Length > 0)
        {
            if (!ushort.TryParse(_port.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var port) || port == 0)
            {
                refuse("The port is a number from 1 to 65535, usually 6697.", _port);
                return;
            }

            if (LocalProblem(_firstLocal.Text.Trim()) is { } problem)
            {
                refuse(problem + ".", _firstLocal);
                return;
            }
        }

        var rows = _others.Rows<ServerRow>().ToList();
        var at = rows.IndexOf(chosen);
        var isEncrypted = _usesTls.IsChecked == true;
        if (First() is { } first)
        {
            rows[at] = first;
        }
        else
        {
            rows.RemoveAt(at);
        }

        (_host.Text, _port.Text, _serverPassword.Password) = (chosen.Server.Host, chosen.Server.PortIn(isEncrypted).ToString(CultureInfo.InvariantCulture), chosen.Password);
        (_usesTls.IsChecked, _firstOptions) = (chosen.Server.IsEncrypted(isEncrypted), chosen.Server.Options);
        ShowFirstOptions();
        ShowServers(rows);
        _host.Focus();
        _app.Announcer.Answer($"{chosen.Server.Host} is the first server");
    }

    /// <summary>The server in the fields, or null while there is none.</summary>
    private ServerRow? First()
    {
        _firstOptions = new ServerEntry(_host.Text)
        {
            AddressKind = _firstKind.SelectedIndex > 0 ? (AddressKind)_firstKind.SelectedIndex : null,
            LocalAddress = _firstLocal.Text.Trim(),
        }.Options;
        var isEncrypted = _usesTls.IsChecked == true;
        return _host.Text.Trim() is not { Length: > 0 } host || TypedServer.ReadPort(_port.Text.Trim()) is not { } port ? null
            : new((ServerEntry.Read($"x {_firstOptions}") ?? new ServerEntry("x")) with { Host = host, Port = port.Number, UsesTls = isEncrypted }, _serverPassword.Password, isEncrypted);
    }

    private void Accept()
    {
        // Numbers that aren't any become 0, which is refused below with the rest.
        static int Port(TextBox box) => int.TryParse(box.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var port) ? port : 0;
        foreach (var (field, whyNot) in _checks)
        {
            if (whyNot(field.Text.Trim()) is { } wrong)
            {
                _pages.GoTo(field);
                Refuse(wrong + ".", field);
                return;
            }
        }

        if (First() is { } main && _others.Rows<ServerRow>().FirstOrDefault(r => IsSame(r, main)) is { } twin)
        {
            _pages.GoTo(_host);
            Refuse($"{twin.Server.Host} with that port is also in the list of other servers. Change one of them, or remove it from the list.", _host);
            return;
        }

        var c = _config;
        c.Name = _name.Text.Trim();
        if (First() is { } first)
        {
            NetworkEdits.PlaceServers(c, [.. new[] { first }.Concat(_others.Rows<ServerRow>()).Select(r => (r.Server, r.Password))], _newSecrets);
        }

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
        c.SaslMethod = (SaslMethod)_method.SelectedIndex;
        c.ConnectsWithoutLogin = _optional.IsChecked == true;
        c.NickServName = _service.Text.Trim();
        c.NickServCommand = _command.Text.Trim();
        c.NickServAddress = _servicesHost.Text.Trim();
        c.UsesBouncerCertificate = _usesPinned.IsChecked == true;
        c.SharesMutes = _sharesMutes.IsChecked == true;
        c.SharesPins = _sharesPins.IsChecked == true;
        if (!int.TryParse(_delay.Text.Trim(), NumberStyles.None, CultureInfo.CurrentCulture, out var delay) || delay > 600)
        {
            _pages.GoTo(_delay);
            Refuse("Type a number of seconds up to 600.", _delay);
            return;
        }

        c.JoinDelay = delay;
        c.UserModes = _userModes.Text.Trim();
        c.CommandsOnConnect = [.. _commands.Text.Split((char[])['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)];
        c.RealName = _realName.Text.Trim();
        c.UserName = _userName.Text.Trim();
        c.ProxyUse = (ProxyUse)_usesProxy.SelectedIndex;
        c.ProxyKind = (ProxyKind)_proxyKind.SelectedIndex;
        c.ProxyHost = _proxyHost.Text.Trim();
        c.ProxyPort = c.ProxyUse == ProxyUse.On || Port(_proxyPort) > 0 ? Port(_proxyPort) : c.ProxyPort;
        c.ProxyUser = _proxyUser.Text.Trim();
        c.OldEncoding = _encoding.Text.Trim();
        if (NetworkEdits.WhyNot(c, _password.Password.Length > 0, _app.DataFolder) is { } problem)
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
                nameof(c.OtherServers) => _others,
                nameof(c.NickServName) => _service,
                nameof(c.NickServCommand) => _command,
                _ => _password,
            };
            _pages.GoTo(where);
            Refuse(problem.Text + ".", where);
            return;
        }

        // What is there already isn't looked at again, so that nothing old keeps the window open.
        if (_trusted.Text.Trim() != _trustedBefore)
        {
            if (OwnCertificate.ReadFingerprints(_trusted.Text) is not { } trusted)
            {
                _pages.GoTo(_trusted);
                Refuse(OwnCertificate.NoFingerprint + ".", _trusted);
                return;
            }

            c.AcceptedCertificates = trusted;
        }

        foreach (var levels in new[] { _hidden!, _shown! })
        {
            if (LevelsWindow.WhyNot(levels.Text) is not null)
            {
                _pages.GoTo(levels);
                LevelsWindow.Check(this, levels, out _);
                return;
            }
        }

        var (hidden, shown) = (Levels.None, Levels.None);
        LevelText.Change(_hidden!.Text, ref hidden);
        LevelText.Change(_shown!.Text, ref shown);
        c.Hidden = hidden;
        c.Shown = shown;
        // Channels that are only open or joined for now aren't in the list, and stay as they are.
        var joined = _channels.Rows<Entry>().ToList();
        c.Channels = NetworkEdits.ChannelsAfter(c, [.. joined.Select(e => (e.Name, e.HasKey, e.Bots, e.IsJoined))], StringComparer.OrdinalIgnoreCase);
        joined.ForEach(e => NetworkEdits.SetJoinsOnConnect(c, e.Name, e.IsJoined));
        ApplySettings();
        DialogResult = true;
    }

    internal void ApplySettings() => _apply.ForEach(a => a());

    /// <summary>Every secret as it is in the window, by the name it is kept under.</summary>
    private Dictionary<string, string> SecretsTyped()
    {
        var id = _config.Id;
        var typed = new Dictionary<string, string>
        {
            [Secrets.Account(id)] = _password.Password,
            [Secrets.Bouncer(id)] = _bouncerPassword.Password,
            [Secrets.Certificate(id)] = _certificatePassword.Password,
            [Secrets.Proxy(id)] = _proxyPassword.Password,
        };
        foreach (var (name, value) in _newSecrets)
        {
            typed.TryAdd(name, value);
        }

        return typed;
    }

    private sealed record Entry(string Name, bool HasKey, bool IsJoined, string Bots, string Commands)
    {
        public override string ToString() => $"{Name}{(HasKey ? ", with a key" : "")}{(Commands.Length > 0 ? ", with commands" : "")}{(IsJoined ? "" : ", not joined when connecting")}";
    }

    private sealed record ServerRow(ServerEntry Server, string Password, bool IsFirstEncrypted)
    {
        public override string ToString() => Server.Describe(IsFirstEncrypted) + (Password.Length > 0 ? ", with a password" : "");
    }
}
