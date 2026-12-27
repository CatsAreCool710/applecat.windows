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

using System.Windows;
using System.Windows.Controls;
using AppleCat.Core;

namespace AppleCat;

/// <summary>A channel's modes, and its bans and other lists.</summary>
internal sealed class ChannelWindow : Dialog
{
    private static readonly (char Mode, string Label)[] Switches =
    [
        ('i', "_Invite only"), ('m', "_Moderated (only ops and voiced can talk)"), ('n', "No messages from _outside"), ('t', "Only ops change the _topic"), ('s', "_Secret (not in channel lists)"),
    ];

    private readonly Conversation _channel;
    private readonly Dictionary<char, CheckBox> _switches = [];
    private readonly TextBox _key;
    private readonly TextBox _limit;
    private readonly ComboBox _kind;
    private readonly List<(char Mode, string Name)> _kinds;
    private readonly RowList _entries = new("Entries") { Height = 180 };
    private readonly Button _remove;

    public ChannelWindow(Window owner, Conversation channel)
        : base(owner, $"Modes and bans of {channel.Name}")
    {
        _channel = channel;
        var form = new Form();
        foreach (var (mode, label) in Switches)
        {
            _switches[mode] = form.AddCheck(label, false);
        }

        _key = form.AddText("_Key (blank for none)", "");
        _limit = form.AddText("User _limit (blank for none)", "");
        var apply = MakeButton("_Apply modes", Apply);
        apply.HorizontalAlignment = HorizontalAlignment.Left;
        apply.Margin = new Thickness(0, 0, 0, 12);
        form.Children.Add(apply);

        var rules = channel.Network.Rules;
        _kinds = [('b', "Bans")];
        foreach (var kind in new[] { ('e', "Ban exceptions"), ('I', "Invite exceptions"), ('q', "Mutes") })
        {
            if (rules.ListModes.Contains(kind.Item1, StringComparison.Ordinal))
            {
                _kinds.Add(kind);
            }
        }

        _kind = form.AddChoice("_List", _kinds.Select(k => k.Name), 0);
        _kind.SelectionChanged += (_, _) => Load();
        form.Add("_Entries", _entries);
        var add = MakeButton("A_dd…", Add);
        _remove = MakeButton("_Remove", Remove);
        Fill(form, add, _remove, MakeButton("Close", Close, isCancel: true));
        if (!channel.IsOperator)
        {
            foreach (var control in _switches.Values.Append<UIElement>(_key).Append(_limit).Append(apply).Append(add).Append(_remove))
            {
                control.IsEnabled = false;
            }
        }

        channel.RulesChanged += Refresh;
        Closed += (_, _) => channel.RulesChanged -= Refresh;
        Loaded += (_, _) =>
        {
            Refresh();
            _ = channel.Network.AskModesAsync(channel);
            Load();
            _ = MoveFocus(new System.Windows.Input.TraversalRequest(System.Windows.Input.FocusNavigationDirection.First));
        };
    }

    private char Kind => _kinds[Math.Max(0, _kind.SelectedIndex)].Mode;

    private void Load()
    {
        Refresh();
        _ = _channel.Network.AskListAsync(_channel, Kind);
    }

    private void Refresh()
    {
        foreach (var (mode, box) in _switches)
        {
            box.IsChecked = _channel.HasMode(mode);
        }

        // Not over what is being typed.
        if (!_key.IsKeyboardFocusWithin && !_limit.IsKeyboardFocusWithin)
        {
            (_key.Text, _limit.Text) = (_channel.ModeValue('k') ?? "", _channel.ModeValue('l') ?? "");
        }

        var masks = _channel.ListOf(Kind);
        if (!masks.SequenceEqual(_entries.Items.OfType<string>()))
        {
            var at = _entries.SelectedIndex;
            _entries.ItemsSource = masks;
            _entries.SelectedIndex = Math.Min(Math.Max(0, at), masks.Count - 1);
            _channel.Network.App.Announcer.Answer(Wording.Count(masks.Count, "entry", "entries"));
        }
    }

    private void Apply()
    {
        var limit = _limit.Text.Trim();
        if (limit.Length > 0 && !(int.TryParse(limit, out var users) && users > 0))
        {
            Refuse("The limit is a number, such as 50.", _limit);
            return;
        }

        if (_key.Text.Any(char.IsWhiteSpace))
        {
            Refuse("A key can't have spaces.", _key);
            return;
        }

        _ = _channel.Network.SetModesAsync(_channel, _switches.ToDictionary(s => s.Key, s => s.Value.IsChecked == true), _key.Text, limit);
    }

    private void Add()
    {
        if (AskWindow.For(this, "Add to " + _kinds[Math.Max(0, _kind.SelectedIndex)].Name.ToLowerInvariant(), "_Nick or mask",
            whyNot: m => m.Length == 0 || m.Any(char.IsWhiteSpace) ? "Type a nick or a mask, such as *!*@host" : null)?.Trim() is { } mask)
        {
            _ = _channel.Network.ChangeListAsync(_channel, Kind, mask.IndexOfAny(['!', '@', '*', '$', '~', ':']) < 0 ? mask + "!*@*" : mask, isAdded: true);
        }
    }

    private void Remove()
    {
        if (_entries.SelectedItem is string mask)
        {
            _ = _channel.Network.ChangeListAsync(_channel, Kind, mask, isAdded: false);
        }
        else
        {
            _channel.Network.App.Announcer.Answer("Nothing selected");
        }
    }
}
