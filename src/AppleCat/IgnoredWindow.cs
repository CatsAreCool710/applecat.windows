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

namespace AppleCat;

/// <summary>Whom a network ignores, who is a friend, whose files are taken, which nicks are relay bots, and which have a color of their own.</summary>
internal sealed class IgnoredWindow : Dialog
{
    private const int Colors = 4;
    private const int Blocked = 7;

    private static readonly (string Name, string Note)[] Kinds =
    [
        ("Ignored", "What they send is hidden. A mask such as *!*@host counts for everyone with that address."),
        ("Friends", "You are told when they come online and go offline."),
        ("Accounts whose files are accepted", "Small files from these accounts are received without asking."),
        ("Relay bots", "Bots that pass on messages from elsewhere. Their messages show who wrote them."),
        ("Nick colors", "Nicks that you gave a color. The others have an automatic one, unless that is off in Settings."),
        ("Silenced on the server", "The server doesn't pass on what these masks send, so it doesn't reach your other programs either."),
        ("Allowed to write to you", "While you have user mode +g, only these nicks can send you private messages."),
        ("Blocked in all your programs", "Your bouncer keeps this list for this network. What these nicks say is hidden in every program that uses it."),
    ];

    private static readonly (string Name, string Time)[] Times = [("Until removed", ""), ("30 minutes", "30"), ("1 hour", "1h"), ("1 day", "1d"), ("1 week", "7d")];

    private readonly ChatNetwork _network;
    private readonly ComboBox _kind;
    private readonly TextBox _note;
    private readonly RowList _list = new("Entries") { Empty = "No entries", Height = 220 };
    private readonly Button _change;
    private readonly Button _remove;
    private int _request;

    /// <summary>The numbers of the lists that this server has.</summary>
    private readonly List<int> _kinds;

    /// <summary>What the server said is in its lists, or null as long as it wasn't asked.</summary>
    private readonly Dictionary<ServerListKind, IReadOnlyList<string>?> _onServer = [];

    public IgnoredWindow(Window owner, ChatNetwork network)
        : base(owner, $"Ignored, friends, relay bots and nick colors: {network.Title}")
    {
        _network = network;
        AskList = network.Lists.AskAsync;
        var form = new Form();
        _kinds = [0, .. network.Blocks.IsAvailable ? [Blocked] : Array.Empty<int>(), .. Enumerable.Range(1, Blocked - 1).Where(k => !IsOnServer(k) || network.Lists.Has(OnServer(k)))];
        _kind = form.AddChoice("_List", _kinds.Select(k => Kinds[k].Name), 0);
        _note = form.AddNote("");
        form.Add("_Entries", _list);
        _remove = MakeButton("_Remove", Remove);
        _change = MakeButton("_Change…", Change);
        _list.Chosen += _ => Change();
        Fill(form, MakeButton("_Add…", Add), _change, _remove, MakeButton("Close", Close, isCancel: true));
        Closed += (_, _) => _request++;
        _kind.SelectionChanged += (_, _) =>
        {
            _request++;
            Refresh();
            if (IsOnServer(Kind))
            {
                _ = AskServerAsync(Kind, _request);
            }
        };
        Refresh();
        Loaded += (_, _) => _list.FocusRow();
    }

    internal Func<ServerListKind, Task<IReadOnlyList<string>?>> AskList { get; set; }

    private int Kind => _kinds[Math.Max(0, _kind.SelectedIndex)];

    private static bool IsOnServer(int kind) => kind is > Colors and < Blocked;

    private static ServerListKind OnServer(int kind) => kind == 5 ? ServerListKind.Silence : ServerListKind.Accept;

    /// <summary>Asks for the list again, since the server can shorten or refuse what it was sent.</summary>
    private async Task AskServerAsync(int kind, int request, string? to = null)
    {
        var found = await AskList(OnServer(kind));
        if (request != _request)
        {
            return;
        }

        _onServer[OnServer(kind)] = found;
        Refresh(to);
        _network.App.Announcer.Answer(found is null ? "The server didn't send its list" : Wording.Count(found.Count, "entry", "entries"));
    }

    private void Refresh(string? to = null)
    {
        var c = _network.Config;
        List<Row> rows = Kind switch
        {
            0 => [.. _network.IgnoredEntries.Select(i => new Row(i.Mask, i.Description + (i.IsEverywhere ? ", on every network" : ""), i))],
            1 => [.. c.Friends.Select(f => new Row(f, f))],
            2 => [.. c.TrustedSenders.Select(f => new Row(f, f))],
            3 => [.. c.Bridges.Select(f => new Row(f, f))],
            Colors => [.. c.NickColors.Select(n => new Row(n.Nick, n.ToString()))],
            Blocked => [.. _network.Blocks.Nicks.Select(f => new Row(f, f))],
            _ => [.. (_onServer.GetValueOrDefault(OnServer(Kind)) ?? []).Select(f => new Row(f, f))],
        };
        _note.Text = Kinds[Kind].Note;
        _list.Refill(rows, r => Kind == Colors ? (Kind, r.Name) : (Kind, (object)r));
        if (rows.Find(r => r.Name.Equals(to, StringComparison.OrdinalIgnoreCase)) is { } added)
        {
            _list.SelectedItem = added;
        }

        _remove.IsEnabled = rows.Count > 0;
        _change.IsEnabled = rows.Count > 0;
        _change.Visibility = Kind == Colors ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Another color for a nick, or a color for one that has none yet.</summary>
    private void ChangeColor(string nick)
    {
        var window = new NickColorWindow(this, _network, nick);
        if (window.ShowDialog() == true)
        {
            Refresh(window.Nick);
            _list.FocusRow();
            _network.App.Announcer.Answer(window.Said);
        }
    }

    private void Change()
    {
        if (Kind == Colors && _list.SelectedItem is Row row)
        {
            ChangeColor(row.Name);
        }
    }

    private async void Add()
    {
        if (Kind == Colors)
        {
            ChangeColor("");
            return;
        }

        if (Kind == 0)
        {
            var typed = FieldsWindow.For(this, "Ignore", null,
                new Field("_Nick or mask, such as ann or *!*@example.org") { WhyNot = Field.Word },
                new Field("_Levels", "ALL") { WhyNot = LevelsWindow.WhyNot },
                new Field("_For how long", "0", FieldKind.Choice) { Choices = [.. Times.Select(t => t.Name)] },
                new Field("On _every network", "off", FieldKind.Check));
            if (typed is not [var mask, var levels, var time, var isEverywhere])
            {
                return;
            }

            var until = Times[int.Parse(time, CultureInfo.InvariantCulture)].Time;
            if (await Commands.RunOwnAsync(_network.App, _network.Server, "ignore", $"{(isEverywhere == "on" ? "-all " : "")}{(until.Length > 0 ? $"-time {until} " : "")}{mask} {levels}"))
            {
                Refresh(mask);
            }
            else
            {
                MessageBox.Show(this, _network.App.Announcer.Last + ".", Title, MessageBoxButton.OK, MessageBoxImage.Warning);
            }

            return;
        }

        if (FieldsWindow.For(this, "Add", null, new Field(Kind switch { 2 => "_Account", 5 => "_Mask, such as ann!*@* or *!*@example.org", _ => "_Nick" }) { WhyNot = Kind == Blocked ? _network.Blocks.WhyNotNick : Field.Word }) is not [var name] || !CanChange())
        {
            return;
        }

        if (IsOnServer(Kind))
        {
            await ChangeServerAsync(name, true, _network.Lists.ChangeAsync);
            return;
        }

        Set(name, isOn: true);
        Refresh(name);
        _list.FocusRow();
    }

    private async void Remove()
    {
        if (_list.SelectedItem is not Row row)
        {
            _network.App.Announcer.Answer("Nothing selected");
            return;
        }

        if (!AgreesToRemove($"Remove {row.Text} from {Kinds[Kind].Name}?") || !CanChange())
        {
            return;
        }

        if (IsOnServer(Kind))
        {
            await ChangeServerAsync(row.Name, false, _network.Lists.ChangeAsync);
            return;
        }

        if (Kind == 0)
        {
            _network.StopIgnoring(row.Ignored!);
        }
        else
        {
            Set(row.Name, isOn: false);
        }

        _network.App.Announcer.Answer($"{row.Name} removed");
        Refresh();
        _list.FocusRow();
    }

    /// <summary>The bouncer keeps its list, so nothing in it changes without it.</summary>
    private bool CanChange()
    {
        if (Kind != Blocked || _network.Blocks.WhyNot is not { } why)
        {
            return true;
        }

        MessageBox.Show(this, why + ".", Title, MessageBoxButton.OK, MessageBoxImage.Warning);
        return false;
    }

    internal async Task ChangeServerAsync(string name, bool add, Func<ServerListKind, string, bool, Task<bool>> change)
    {
        var kind = Kind;
        var request = ++_request;
        await change(OnServer(kind), name, add);
        if (request != _request)
        {
            return;
        }

        await AskServerAsync(kind, request, add ? name : null);
        if (!add && request == _request)
        {
            _list.FocusRow();
        }
    }

    private void Set(string name, bool isOn)
    {
        switch (Kind)
        {
            case 1:
                _network.SetFriend(name, isOn);
                break;
            case Colors:
                _network.SetNickColor(name, "");
                break;
            case Blocked:
                _network.Blocks.Set(name, isOn);
                break;
            case 2:
                _network.SetTrustedSender(name, isOn);
                break;
            default:
                _network.SetBridge(name, isOn);
                break;
        }
    }

    private sealed record Row(string Name, string Text, IgnoredEntry? Ignored = null)
    {
        public override string ToString() => Text;
    }
}
