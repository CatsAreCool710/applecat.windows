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
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using AppleCat.Core;
using AppleCat.Irc.Net;
using AppleCat.Irc.Session;

namespace AppleCat;

/// <summary>Looking after soju or ZNC: its networks, channels, certificates and users.</summary>
internal sealed class BouncerWindow : Dialog
{
    private readonly ChatApp _app;
    private readonly ChatNetwork _network;
    private readonly bool _isZnc;
    private bool _closed;
    private readonly RowList _networks = new("Networks") { Height = 200 };
    private readonly RecentLines _answers = new("Answers from the bouncer", 500, selectsLast: true) { Height = 110 };

    /// <param name="goesTo">Opens what the bouncer itself said, which is hidden otherwise.</param>
    public BouncerWindow(Window owner, ChatApp app, ChatNetwork network, Action<Conversation>? goesTo = null)
        : base(owner, $"{(network.Config.Bouncer == BouncerKind.Znc ? "ZNC" : "soju")}: {network.Title}", canResize: true)
    {
        Size(780, 640);
        (_app, _network, _isZnc) = (app, network, network.Config.Bouncer == BouncerKind.Znc);
        var pages = new Pages("Categories");
        pages.Add("Networks", Networks());
        pages.Add("Channels", Channels());
        if (_isZnc)
        {
            pages.Add("Modules", Modules());
        }

        pages.Add("Certificates", Certificates());
        pages.Add("Administration", Administration());

        var said = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
        said.Children.Add(new FieldLabel { Content = "A_nswers:", Target = _answers, Padding = new Thickness(0, 0, 0, 2) });
        said.Children.Add(_answers);
        Fill(Stack(null, pages, said),
            MakeButton("Messages from the _bouncer", () =>
            {
                Close();
                goesTo?.Invoke((app.Networks.FirstOrDefault(n => n.IsWholeBouncer && n.IsOnSameBouncer(network)) ?? network).Server);
            }),
            MakeButton("Close", Close, isCancel: true));

        network.BouncerChanged += Refresh;
        network.ServiceSpoke += Hear;
        Closed += (_, _) =>
        {
            _closed = true;
            network.BouncerChanged -= Refresh;
            network.ServiceSpoke -= Hear;
        };
        Refresh();
        Loaded += (_, _) =>
        {
            pages.FocusName();
            _ = ListAsync();
        };
    }

    private async Task ListAsync()
    {
        if (await _network.ListBouncerNetworksAsync(isAsked: false) && IsLoaded && _network.BouncerNetworks.Count == 0)
        {
            Hint(_app.Announcer, "No networks yet. New network adds one");
        }
    }

    private sealed record Row(BouncerNetwork Network, bool IsHere)
    {
        public override string ToString() => string.Join(", ", new[]
        {
            Network.Name, Network.State.Length > 0 ? Network.State : null, Network.Error, IsHere ? "in AppleCat" : null,
        }.OfType<string>());
    }

    private Row? Selected => _networks.SelectedItem as Row;

    private void Refresh()
    {
        var rows = _network.BouncerNetworks.Values.OrderBy(n => n.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(n => new Row(n, NetworkEdits.FindBouncerNetwork(_app, _network, n) is not null)).ToList();
        if (rows.SequenceEqual(_networks.Rows<Row>()))
        {
            return;
        }

        _networks.Refill(rows, r => r.Network.Id);
    }

    private void Hear(string who, string text) => _answers.Append(text);

    /// <summary>Does what /bouncer does with this, which says itself what came of it.</summary>
    private async void Run(string command)
    {
        await Commands.TypedAsync(_app, _network.Server, "/bouncer " + command);
        Refresh();
    }

    /// <summary>The same without typing it, for what has passwords and spaces in it.</summary>
    private async void Do(Task<bool> work)
    {
        await work;
        Refresh();
    }

    /// <summary>What was left blank is up to the bouncer.</summary>
    private static string? Filled(string text) => text.Trim() is { Length: > 0 } filled ? filled : null;

    private async void Tell(string command)
    {
        await _network.TellBouncerAsync(command);
        Refresh();
    }

    private static WrapPanel Buttons(params Button[] buttons)
    {
        var row = new WrapPanel { Margin = new Thickness(0, 0, 0, 12) };
        foreach (var button in buttons)
        {
            button.Margin = new Thickness(0, 0, 8, 4);
            row.Children.Add(button);
        }

        return row;
    }

    // ---- Networks.

    private Form Networks()
    {
        var f = new Form();
        f.Add("Net_works", _networks);
        _networks.Chosen += _ => Bring();
        _networks.ContextMenu = new ContextMenu();
        _networks.ContextMenuOpening += (_, e) => e.Handled = !FillMenu(_networks.ContextMenu);
        Button more = null!;
        more = MakeButton("_More…", () =>
        {
            var menu = new ContextMenu { PlacementTarget = more, Placement = PlacementMode.Bottom };
            menu.Opened += (_, _) => Dispatcher.BeginInvoke(DispatcherPriority.Input, () => menu.Items.OfType<MenuItem>().FirstOrDefault(i => i.IsEnabled)?.Focus());
            menu.IsOpen = FillMenu(menu);
        });
        f.Children.Add(Buttons(
            MakeButton("_Add to AppleCat", Bring), MakeButton("Add a_ll", () => Run("import all")), MakeButton("New networ_k…", MakeNetwork),
            MakeButton("_Edit…", EditNetwork), MakeButton("_Remove…", RemoveNetwork), more));
        return f;
    }

    private bool FillMenu(ContextMenu menu)
    {
        menu.Items.Clear();
        if (Selected is not { Network: { Name: var name } its })
        {
            _app.Announcer.Answer("No networks");
            return false;
        }

        void Add(string title, Action run)
        {
            var item = new MenuItem { Header = title };
            item.Click += (_, _) => run();
            menu.Items.Add(item);
        }

        Add("_Connect", () => Run("on " + name));
        Add("_Disconnect", () => Run("off " + name));
        Add("_Login…", () =>
        {
            if (FieldsWindow.For(this, $"Login of {name}", "The bouncer logs in to the network with this.",
                new Field("_Account") { WhyNot = Field.Word }, new Field("Pass_word", Kind: FieldKind.Password) { WhyNot = Field.Needed }) is [var account, var password])
            {
                Run($"login {name} {account} {password}");
            }
        });
        Add("Log _out", () => Run("logout " + name));
        Add("Commands on co_nnect…", () =>
        {
            if (FieldsWindow.For(this, $"Commands of {name}", "These replace the commands the bouncer has for this network.",
                new Field("_Commands, one per line", Kind: FieldKind.Lines)) is [var lines])
            {
                Do(ChangeCommandsAsync(name, lines, text => MessageBox.Show(this, text, Title, MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes));
            }
        });
        if (!_isZnc)
        {
            Add("_Away while no client is connected", () => Run($"away {name} on"));
            Add("Never away by _itself", () => Run($"away {name} off"));
            Add("_Make a certificate", () => Tell(SojuCommands.MakeCertificate(its.Name)));
            Add("_Show the certificate's fingerprint", () => Tell(SojuCommands.ShowCertificate(its.Name)));
        }

        Theme.Size(menu);
        return true;
    }

    private void Bring()
    {
        if (Selected is not { } row)
        {
            _app.Announcer.Answer("No networks");
        }
        else if (row.IsHere)
        {
            _app.Announcer.Answer($"{row.Network.Name} is already in AppleCat");
        }
        else
        {
            Run("import " + row.Network.Name);
        }
    }

    internal Task<bool> ChangeCommandsAsync(string name, string lines, Func<string, bool> agrees)
    {
        var commands = SettingsWindow.Lines(lines);
        if (commands.Count == 0 && !agrees($"Remove all commands on connecting to {name}?"))
        {
            return Task.FromResult(false);
        }

        return Commands.SetBouncerCommandsAsync(_network, name, commands);
    }

    internal static string FirstPort(string port, bool encrypted) => port.Length > 0 ? port : encrypted ? "6697" : "6667";

    internal static ushort? PortChange(string port, bool encrypted, string value) => value == FirstPort(port, encrypted) ? null : ushort.Parse(value, CultureInfo.InvariantCulture);

    internal static string? Port(string text) => ushort.TryParse(text, out var port) && port > 0 ? null : "Type a port from 1 to 65535";

    private void MakeNetwork()
    {
        if (FieldsWindow.For(this, "New network on the bouncer", null,
            new Field(_isZnc ? "_Name" : "_Name (blank for its address)") { WhyNot = n => _isZnc ? Field.Word(n) : null },
            new Field("Server _address, such as irc.libera.chat") { WhyNot = Field.Word },
            new Field("_Port", "6697") { WhyNot = Port },
            new Field("_Encrypt connection (TLS)", "on", FieldKind.Check),
            new Field("Ni_ck (blank for the bouncer's)"),
            new Field("_Username (blank for the bouncer's)"),
            new Field("_Real name (blank for the bouncer's)"),
            new Field("Server pass_word (if required)", Kind: FieldKind.Password),
            new Field("Add _it to AppleCat too", "on", FieldKind.Check))
            is [var name, var host, var port, var tls, var nick, var user, var real, var password, var isWanted])
        {
            var draft = new BouncerDraft
            {
                Name = Filled(name),
                Address = host.Trim(),
                Port = ushort.Parse(port, CultureInfo.InvariantCulture),
                UsesTls = tls == "on",
                Nick = Filled(nick),
                UserName = Filled(user),
                RealName = Filled(real),
                Password = password.Length > 0 ? password : null,
            };
            Do(Commands.AddToBouncerAsync(_app, _network, draft, isWanted == "on"));
        }
    }

    private void EditNetwork()
    {
        if (Selected is not { Network: var its })
        {
            _app.Announcer.Answer("No networks");
            return;
        }

        string Now(string key) => its.Attributes.GetValueOrDefault(key, "");
        if (_isZnc)
        {
            if (FieldsWindow.For(this, $"Edit {its.Name}", "What is left blank stays as it is.",
                new Field("Ni_ck"), new Field("_Alternate nick"), new Field("_Username (ident)"), new Field("_Real name"),
                new Field("Add a _server, such as irc.example.org +6697") { WhyNot = s => s.Length == 0 ? null : TypedServer.Read(s).Problem }) is not [var nick, var other, var user, var real, var address])
            {
                return;
            }

            // ZNC's own way to write a server has a plus where it is encrypted.
            var added = address.Length > 0 ? TypedServer.Read(address).Server : null;
            var draft = new BouncerDraft
            {
                Nick = Filled(nick),
                OtherNick = Filled(other),
                UserName = Filled(user),
                RealName = Filled(real),
                Address = added?.Host,
                Port = added?.Port,
                UsesTls = added is null ? null : added.UsesTls ?? added.Port is null or 6697,
                Password = added?.Password,
            };
            if (draft != new BouncerDraft())
            {
                Do(Commands.ChangeOnBouncerAsync(_app, _network, its.Name, draft));
            }

            return;
        }

        if (FieldsWindow.For(this, $"Edit {its.Name}", null,
            new Field("_Name", its.Name) { WhyNot = Field.Needed },
            new Field("Server _address", Now("host")) { WhyNot = Field.Word },
            new Field("_Port", FirstPort(Now("port"), Now("tls") != "0")) { WhyNot = Port },
            new Field("_Encrypt connection (TLS)", Now("tls") == "0" ? "off" : "on", FieldKind.Check),
            new Field("Ni_ck", Now("nickname")),
            new Field("_Username", Now("username")),
            new Field("_Real name", Now("realname")),
            new Field("New server pass_word (blank to keep it)", Kind: FieldKind.Password),
            new Field("Trust the certificate with this _fingerprint (blank to change nothing)")
            {
                WhyNot = f => f.Length == 0 || OwnCertificate.ReadFingerprint(f) is not null ? null : OwnCertificate.NoFingerprint,
            })
            is not [var newName, var host, var port, var tls, var newNick, var username, var realname, var password, var trusted])
        {
            return;
        }

        if (OwnCertificate.ReadFingerprint(trusted) is { } fingerprint)
        {
            // First, while the network still has the name that it had.
            _ = _network.TellBouncerAsync(SojuCommands.TrustCertificate(its.Name, fingerprint));
        }

        static string? Changed(string now, string before) => now == before ? null : now;
        var changes = new BouncerDraft
        {
            Name = Changed(newName, its.Name),
            Address = Changed(host, Now("host")),
            Port = PortChange(Now("port"), Now("tls") != "0", port),
            UsesTls = (tls == "on") == (Now("tls") != "0") ? null : tls == "on",
            Nick = Changed(newNick, Now("nickname")),
            UserName = Changed(username, Now("username")),
            RealName = Changed(realname, Now("realname")),
            Password = password.Length > 0 ? password : null,
        };
        if (changes != new BouncerDraft())
        {
            Do(Commands.ChangeOnBouncerAsync(_app, _network, its.Name, changes));
        }
    }

    private void RemoveNetwork() => _ = RemoveAfterAnswerAsync(
        question => MessageBox.Show(this, question, "Remove network", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes,
        name => Commands.RemoveFromBouncerAsync(_app, _network, name));

    internal async Task RemoveAfterAnswerAsync(Func<string, bool> agrees, Func<string, Task<bool>> remove)
    {
        if (Selected is not { Network: var its })
        {
            _app.Announcer.Answer("No networks");
            return;
        }

        var before = _network.Config;
        if (!agrees($"Remove {its.Name} from the bouncer? What the bouncer saved for it may be deleted too."))
        {
            return;
        }

        if (_closed)
        {
            return;
        }

        if (!_app.Networks.Contains(_network) || _network.Config != before
            || !_network.BouncerNetworks.TryGetValue(its.Id, out var now) || !now.Name.Equals(its.Name, StringComparison.OrdinalIgnoreCase))
        {
            _app.Announcer.Answer("The list of networks changed. Choose the network again");
            return;
        }

        var here = NetworkEdits.FindBouncerNetwork(_app, _network, its);
        if (here is not null && here.Config.BouncerNetworkId.Length > 0 && here.Config.BouncerNetworkId != its.Id)
        {
            here = null;
        }

        await RemoveHereAsync(here, remove(its.Name), () => RemoveWindow.ForAsync(this, _app, here!));
    }

    internal async Task RemoveHereAsync(ChatNetwork? here, Task<bool> removing, Func<Task<bool?>> ask)
    {
        var before = here?.Config;
        if (!await removing || _closed)
        {
            return;
        }

        Refresh();
        if (here is not null && here != _network && _app.Networks.Contains(here) && here.Config == before
            && await ask() is { } forgets && !_closed && _app.Networks.Contains(here) && here.Config == before)
        {
            await RemoveWindow.RemoveAsync(_app, here, forgets);
        }
    }

    // ---- The rest.

    private Form Channels()
    {
        var f = new Form();
        var channel = f.AddText("_Channel", _app.Current is { Kind: ConversationKind.Channel } open && open.Network == _network ? open.Name : "");
        void With(Action<string> act)
        {
            if (_network.Rules.ReadChannelName(channel.Text.Trim()) is { } name)
            {
                if (_network.WhyNotOnBouncer(name) is { } problem)
                {
                    Refuse(problem + ".", channel);
                    return;
                }

                act(name);
            }
            else
            {
                Refuse("Type a channel, such as #applecat.", channel);
            }
        }

        if (_isZnc)
        {
            var lines = f.AddText("_Lines ZNC keeps", "500");
            f.Children.Add(Buttons(
                MakeButton("_Set", () => With(name =>
                {
                    if (int.TryParse(lines.Text.Trim(), out var count) && count >= 0)
                    {
                        Tell($"SetBuffer {name} {count}");
                    }
                    else
                    {
                        Refuse("Type a number of lines.", lines);
                    }
                })),
                MakeButton("Clear the_m", () => With(name => Tell("ClearBuffer " + name))),
                MakeButton("_Detach", () => With(name => Tell("Detach " + name))),
                MakeButton("_Attach", () => With(name => Tell("Attach " + name))),
                MakeButton("S_how channels", () => Tell("ListChans"))));
            return f;
        }

        // soju's own words for these are in SojuCommands.Filters, and the first leaves things as they are.
        string[] filters = ["No change", "soju's default", "Nothing", "Highlights", "All messages"];
        var relay = f.AddChoice("While detached, _pass on", filters, 0);
        var reattach = f.AddChoice("_Reattach on", filters, 0);
        var detach = f.AddChoice("_Stay attached because of", filters, 0);
        var after = f.AddText("_Detach after being quiet for (such as 2h30m, 0 for never, blank for no change)", "");
        static string? Of(ComboBox box) => box.SelectedIndex <= 0 ? null : SojuCommands.Filters[box.SelectedIndex - 1];
        f.Children.Add(Buttons(
            MakeButton("Appl_y", () => With(name =>
            {
                var time = after.Text.Trim();
                if (time.Length > 0 && SojuCommands.WhyNotTime(time) is { } problem)
                {
                    Refuse(problem + ".", after);
                }
                else if (SojuCommands.Channel(name, Of(relay), Of(reattach), Of(detach), time.Length > 0 ? time : null) is { } command)
                {
                    Tell(command);
                }
                else
                {
                    _app.Announcer.Answer("Nothing to change");
                }
            })),
            MakeButton("S_how channels", () => Tell("channel status"))));
        return f;
    }

    private Form Modules()
    {
        var f = new Form();
        var name = f.AddText("_Module, such as playback", "");
        var arguments = f.AddText("_Arguments (optional)", "");
        var scope = f.AddChoice("Load _for", ["This network", "All your networks"], 0);
        void With(Func<string, string> command)
        {
            var module = name.Text.Trim();
            if (Field.Word(module) is not null)
            {
                Refuse("Type a module's name.", name);
                return;
            }

            Tell(command($"--type={(scope.SelectedIndex == 1 ? "user" : "network")} {module}"));
        }

        f.Children.Add(Buttons(
            MakeButton("_Load", () => With(m => $"LoadMod {m} {arguments.Text.Trim()}".TrimEnd())),
            MakeButton("_Unload", () => With(m => "UnloadMod " + m)),
            MakeButton("R_eload", () => With(m => "ReloadMod " + m)),
            MakeButton("_Show loaded", () => Tell("ListMods")),
            MakeButton("Show a_vailable", () => Tell("ListAvailMods"))));
        return f;
    }

    private Form Certificates()
    {
        var f = new Form();
        f.AddNote("With a certificate, AppleCat can log in to the bouncer without a password. Make one in this network's settings, on the Certificate tab.");
        f.Children.Add(Buttons(
            MakeButton("_Use this computer's certificate", () => Run("certificate add")),
            MakeButton("_Show certificates", () => Run("certificate list")),
            MakeButton("_Remove…", () =>
            {
                var label = _isZnc ? "_Number, as listed" : "_Fingerprint, as listed";
                if (FieldsWindow.For(this, "Remove certificate", null, new Field(label) { WhyNot = Field.Word }) is [var which])
                {
                    Run("certificate remove " + which);
                }
            })));
        return f;
    }

    private Form Administration()
    {
        var f = new Form();
        List<Button> all =
        [
            MakeButton("_Show users", () => Run("users")),
            MakeButton("_Add user…", () =>
            {
                if (FieldsWindow.For(this, "Add user", null, new Field("_Name") { WhyNot = Field.Word }, new Field("Pass_word", Kind: FieldKind.Password) { WhyNot = Field.Word },
                    new Field("_Administrator", "off", FieldKind.Check)) is [var name, var password, var isAdmin])
                {
                    Do(Commands.AddBouncerUserAsync(_app, _network, name, password, isAdmin == "on"));
                }
            }),
            MakeButton("_Remove user…", () =>
            {
                if (FieldsWindow.For(this, "Remove user", "The user's networks and settings on the bouncer are deleted too. This can't be undone.", new Field("_Name") { WhyNot = Field.Word }) is [var name]
                    && MessageBox.Show(this, $"Delete the user {name}?", "Remove user", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes)
                {
                    Run("user remove -yes " + name);
                }
            }),
            MakeButton("Send a noti_ce…", () =>
            {
                if (FieldsWindow.For(this, "Notice to all users", null, new Field("_Message") { WhyNot = Field.Needed }) is [var text])
                {
                    Run("notice " + text);
                }
            }),
            MakeButton("Sho_w status", () => Run("status")),
        ];
        if (_isZnc)
        {
            all.AddRange(
            [
                MakeButton("Connected c_lients", () => Tell("ListClients")), MakeButton("_Version", () => Tell("Version")), MakeButton("_Uptime", () => Tell("Uptime")),
                MakeButton("Save ZNC's se_ttings", () => Tell("SaveConfig")),
            ]);
        }
        else
        {
            Button OnOff(string title, string word) => MakeButton(title, () =>
            {
                if (FieldsWindow.For(this, title.Replace("_", "", StringComparison.Ordinal).TrimEnd('…'), null, new Field("_Name") { WhyNot = Field.Word }) is [var name])
                {
                    Run($"user {word} {name}");
                }
            });
            all.InsertRange(3, [OnOff("Turn user o_ff…", "off"), OnOff("Turn user _on…", "on")]);
        }

        f.Children.Add(Buttons([.. all]));
        return f;
    }
}
