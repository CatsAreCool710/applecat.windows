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

/// <summary>Whom a network ignores, who is a friend, whose files are taken, and which nicks are relay bots.</summary>
internal sealed class IgnoredWindow : Dialog
{
    private static readonly (string Name, string Note)[] Kinds =
    [
        ("Ignored", "What they send is hidden. A mask such as *!*@host counts for everyone with that address."),
        ("Friends", "You are told when they come online and go offline."),
        ("Accounts whose files are accepted", "Small files from these accounts are received without asking."),
        ("Relay bots", "Bots that pass on messages from elsewhere. Their messages show who wrote them."),
    ];

    private static readonly (string Name, string Time)[] Times = [("Until removed", ""), ("30 minutes", "30"), ("1 hour", "1h"), ("1 day", "1d"), ("1 week", "7d")];

    private readonly ChatNetwork _network;
    private readonly ComboBox _kind;
    private readonly TextBox _note;
    private readonly RowList _list = new("Entries") { Height = 220 };
    private readonly Button _remove;

    public IgnoredWindow(Window owner, ChatNetwork network)
        : base(owner, $"Ignored, friends and relay bots: {network.Title}")
    {
        _network = network;
        var form = new Form();
        _kind = form.AddChoice("_List", Kinds.Select(k => k.Name), 0);
        _note = form.AddNote("");
        form.Add("_Entries", _list);
        _remove = MakeButton("_Remove", Remove);
        Fill(form, MakeButton("_Add…", Add), _remove, MakeButton("Close", Close, isCancel: true));
        _kind.SelectionChanged += (_, _) => Refresh();
        Refresh();
        Loaded += (_, _) => _list.FocusRow();
    }

    private int Kind => Math.Max(0, _kind.SelectedIndex);

    private void Refresh(string? to = null)
    {
        var at = _list.SelectedIndex;
        var c = _network.Config;
        List<Row> rows = Kind switch
        {
            0 => [.. _network.IgnoredEntries.Select(i => new Row(i.Mask, i.Description + (i.IsEverywhere ? ", on every network" : ""), i))],
            1 => [.. c.Friends.Select(f => new Row(f, f))],
            2 => [.. c.TrustedSenders.Select(f => new Row(f, f))],
            _ => [.. c.Bridges.Select(f => new Row(f, f))],
        };
        _note.Text = Kinds[Kind].Note;
        _list.ItemsSource = rows;
        _list.SelectedIndex = rows.FindIndex(r => r.Name.Equals(to, StringComparison.OrdinalIgnoreCase)) is >= 0 and var added ? added : Math.Min(Math.Max(0, at), rows.Count - 1);
        _remove.IsEnabled = rows.Count > 0;
    }

    private async void Add()
    {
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
            if (await Commands.TypedAsync(_network.App, _network.Server, $"/ignore {(isEverywhere == "on" ? "-all " : "")}{(until.Length > 0 ? $"-time {until} " : "")}{mask} {levels}"))
            {
                Refresh(mask);
            }
            else
            {
                MessageBox.Show(this, _network.App.Announcer.Last + ".", Title, MessageBoxButton.OK, MessageBoxImage.Warning);
            }

            return;
        }

        if (FieldsWindow.For(this, "Add", null, new Field(Kind == 2 ? "_Account" : "_Nick") { WhyNot = Field.Word }) is not [var name])
        {
            return;
        }

        Set(name, isOn: true);
        Refresh(name);
        _list.FocusRow();
    }

    private void Remove()
    {
        if (_list.SelectedItem is not Row row)
        {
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

    private void Set(string name, bool isOn)
    {
        switch (Kind)
        {
            case 1:
                _network.SetFriend(name, isOn);
                break;
            case 2:
                var others = _network.Config.TrustedSenders.Where(t => !t.Equals(name, StringComparison.OrdinalIgnoreCase));
                _network.Config.TrustedSenders = [.. others, .. isOn ? [name] : Array.Empty<string>()];
                _network.App.SaveSoon();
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
