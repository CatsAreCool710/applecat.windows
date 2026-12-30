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

/// <summary>A buffer of the user's: its name, the channels and chats it shows, and the levels it takes from elsewhere.</summary>
internal sealed class OwnBufferWindow : Dialog
{
    private readonly ChatApp _app;
    private readonly Conversation? _buffer;
    private readonly TextBox _name;
    private readonly RowList _list = new("Channels and chats to show in it") { Height = 240, MinWidth = 480 };
    private readonly TextBox _levels;
    private readonly ComboBox _network;
    private readonly List<ChatNetwork> _networks;
    private readonly List<Conversation> _chosen;

    /// <param name="buffer">The one to change, or null for a new one.</param>
    /// <param name="first">What a new one starts with.</param>
    internal OwnBufferWindow(Window owner, ChatApp app, Conversation? buffer, Conversation? first = null)
        : base(owner, buffer is null ? "New buffer" : "Change " + buffer.Name)
    {
        (_app, _buffer) = (app, buffer);
        _chosen = buffer is not null ? [.. buffer.Parts] : first is { IsTalk: true } ? [first] : [];
        _networks = [.. app.Networks.Where(n => n.IsShown)];
        var form = new Form();
        _name = form.AddText("_Name", buffer?.Name ?? "");
        form.Add("_Channels and chats to show in it", _list);
        _list.Switches<Entry>(e => (e.Name, e.IsOn), Turn);
        _list.Chosen += _ => Turn();
        _levels = LevelsWindow.AddField(this, form, "Also show other lines of these _levels", buffer?.Levels ?? Levels.None);
        _network = form.AddChoice("_From", ["Every network", .. _networks.Select(n => n.Title)],
            buffer?.Window is { Network.Length: > 0 } config ? _networks.FindIndex(n => n.Config.Id == config.Network) + 1 : 0);
        Refill();
        Fill(form, MakeButton("OK", Accept, isDefault: true), MakeButton("Cancel", () => { }, isCancel: true));
        Loaded += (_, _) =>
        {
            _name.Focus();
            _name.SelectAll();
        };
    }

    /// <summary>Asks for a new one. Null when it was cancelled.</summary>
    public static Conversation? Make(Window owner, ChatApp app, Conversation? first = null)
    {
        var window = new OwnBufferWindow(owner, app, null, first);
        return window.ShowDialog() == true ? window.Made : null;
    }

    public static void Change(Window owner, ChatApp app, Conversation buffer) => new OwnBufferWindow(owner, app, buffer).ShowDialog();

    private Conversation? Made { get; set; }

    /// <summary>Those that are open, in the order of the list. What is in another buffer says so.</summary>
    private void Refill() => _list.Refill(
        [.. _networks.SelectMany(n => n.Conversations).Where(c => c.IsTalk).Select(c => new Entry(c, _chosen.Contains(c), c.IsPart && c.Buffer != _buffer ? c.Buffer.Name : ""))], e => e.Conversation);

    private void Turn()
    {
        if (_list.SelectedItem is Entry entry)
        {
            if (!_chosen.Remove(entry.Conversation))
            {
                _chosen.Add(entry.Conversation);
            }

            Refill();
        }
    }

    private void Accept()
    {
        var name = _name.Text.Trim();
        if (name.Length == 0 || _app.Windows.Any(w => w != _buffer && w.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
        {
            MessageBox.Show(this, name.Length == 0 ? "Type a name for the buffer." : $"There is a buffer called {name} already.", Title, MessageBoxButton.OK, MessageBoxImage.Warning);
            _name.Focus();
            _name.SelectAll();
            return;
        }

        if (!LevelsWindow.Check(this, _levels, out var levels))
        {
            return;
        }

        var network = _network.SelectedIndex > 0 ? _networks[_network.SelectedIndex - 1] : null;
        var buffer = _buffer ?? _app.AddWindow(name, levels);
        if (buffer is null)
        {
            return;
        }

        if (buffer.Name != name)
        {
            _app.RenameWindow(buffer, name);
        }

        buffer.Levels = levels;
        if (buffer.Window!.Network != (network?.Config.Id ?? ""))
        {
            _app.BindWindow(buffer, network);
        }

        UseChosen(buffer);
        Made = buffer;
        DialogResult = true;
    }

    internal void UseChosen(Conversation buffer)
    {
        _chosen.RemoveAll(c => !_app.Networks.Contains(c.Network) || !c.Network.Conversations.Contains(c));
        foreach (var gone in buffer.Parts.Except(_chosen).ToList())
        {
            _app.Release(gone);
        }

        foreach (var part in _chosen)
        {
            _app.Hold(buffer, part);
        }
    }

    private sealed record Entry(Conversation Conversation, bool IsOn, string In)
    {
        public string Name => Describe("");

        public override string ToString() => Describe(IsOn ? ", on" : ", off");

        private string Describe(string state) =>
            $"{Conversation.Title}, {Conversation.Network.Title}{state}{(!IsOn && In.Length > 0 ? $", in {In}" : "")}";
    }
}
