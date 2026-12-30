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

using System.IO;
using System.Windows;
using AppleCat.Core;

namespace AppleCat;

/// <summary>Chooses which networks to take over from another program's settings.</summary>
internal sealed class ImportWindow : Dialog
{
    private readonly ChatApp _app;
    private readonly RowList _list = new("Networks to import") { Height = 300, MinWidth = 520 };
    private readonly IReadOnlyList<ImportedNetwork> _found;
    private readonly HashSet<ImportedNetwork> _chosen;
    private readonly System.Windows.Controls.ComboBox _connects;

    internal ImportWindow(Window? owner, ChatApp app, IReadOnlyList<ImportedNetwork> found, string notice = "")
        : base(owner, "Import networks")
    {
        _app = app;

        // The user's own first, as many programs come with a long list.
        _found = [.. found.Where(n => Importing.Known(app, n) is null).OrderByDescending(n => n.IsOwn)];
        _chosen = [.. _found.Where(n => n.IsOwn)];
        var form = new Form();
        form.Add("Networks to _import", _list);
        Refill();
        _list.Switches<Entry>(e => (e.Name, e.IsOn), Turn);
        _list.Chosen += _ => Turn();
        var buttons = new System.Windows.Controls.WrapPanel();
        var turn = MakeButton("_Turn on or off", Turn);
        turn.Margin = new Thickness(0);
        buttons.Children.Add(turn);
        buttons.Children.Add(MakeButton("_All on", () => TurnAll(true)));
        buttons.Children.Add(MakeButton("All _off", () => TurnAll(false)));
        form.Children.Add(buttons);
        _connects = form.AddChoice("_Connect now", ["To those that connected by themselves there", "To all that are on", "To none"], 0);
        if (notice.Length > 0)
        {
            form.AddNote(notice + ".");
        }

        if (found.Count > _found.Count)
        {
            form.AddNote($"{Wording.Count(found.Count - _found.Count, "network is", "networks are")} in your list already.");
        }

        Fill(form, MakeButton("OK", Accept, isDefault: true), MakeButton("Cancel", () => { }, isCancel: true));
        Loaded += (_, _) => _list.FocusRow();
    }

    /// <summary>Asks for files and what to take from them. The networks that were added, or none.</summary>
    public static async Task<IReadOnlyList<ChatNetwork>> ForAsync(Window owner, ChatApp app)
    {
        var picker = new Microsoft.Win32.OpenFileDialog { Title = "File with the list of servers", Filter = "All files|*.*", Multiselect = true };
        if (picker.ShowDialog(owner) != true)
        {
            return [];
        }

        var (found, problem, notice) = await ReadAsync(app, picker.FileNames);
        if (!owner.IsVisible)
        {
            return [];
        }

        if (problem is not null)
        {
            MessageBox.Show(owner, problem, "Import networks", MessageBoxButton.OK, MessageBoxImage.Information);
            return [];
        }

        var window = new ImportWindow(owner, app, found, notice);
        return window.ShowDialog() == true ? window.Added : [];
    }

    internal static async Task<(IReadOnlyList<ImportedNetwork> Found, string? Problem, string Notice)> ReadAsync(ChatApp app, string[] files)
    {
        string notice;
        IReadOnlyList<ImportedNetwork> found;
        try
        {
            (found, notice) = await Importing.PreviewAsync(files);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return ([], e.Message, "");
        }

        var problem = found.Count == 0 ? "There are no networks in that file that AppleCat can read."
            : found.All(n => Importing.Known(app, n) is not null) ? "All of its networks are in your list already." : null;
        return (found, problem is not null && notice.Length > 0 ? $"{problem} {notice}." : problem, notice);
    }

    internal IReadOnlyList<ChatNetwork> Added { get; private set; } = [];

    internal void Accept()
    {
        List<ImportedNetwork> wanted = [.. _found.Where(_chosen.Contains)];
        if (wanted.Count == 0)
        {
            MessageBox.Show(this, "Turn on the networks to import.", Title, MessageBoxButton.OK, MessageBoxImage.Information);
            _list.FocusRow();
            return;
        }

        foreach (var network in wanted)
        {
            while (Importing.Doubt(_app, network) is { } doubt)
            {
                if (ChoiceWindow.For(this, Title, "_Question", doubt.Question, [.. doubt.Answers.Select(Words)]) is not { } answer)
                {
                    // Nothing is imported yet, and the list is there to choose others.
                    _list.FocusRow();
                    return;
                }

                doubt.Answer(doubt.Answers[answer]);
            }
        }

        var connects = _connects.SelectedIndex switch { 1 => ImportConnect.All, 2 => ImportConnect.None, _ => ImportConnect.Starting };
        var result = Importing.AddAll(_app, wanted, connects);
        Added = result.Networks;
        _app.Announcer.Answer(result.Text);
        _ = result.ConnectAsync(connects);
        DialogResult = true;
    }

    /// <summary>What <see cref="ImportDoubt.Say"/> has, with keys.</summary>
    private static string Words(ImportAnswer answer) => answer switch
    {
        ImportAnswer.Bouncer => "It's my _bouncer",
        ImportAnswer.Server => "It's one of its _servers",
        ImportAnswer.Apart => "_Keep it apart",
        _ => "_Leave it out",
    };

    private void Refill() => _list.Refill([.. _found.Select(n => new Entry(n, Importing.Fate(_app, n), _chosen.Contains(n)))], e => e.Network);

    private void Turn()
    {
        if (_list.SelectedItem is Entry entry)
        {
            if (!_chosen.Remove(entry.Network))
            {
                _chosen.Add(entry.Network);
            }

            Refill();
        }
    }

    private void TurnAll(bool isOn)
    {
        _chosen.Clear();
        _chosen.UnionWith(isOn ? _found : []);
        Refill();
        _app.Announcer.Answer(isOn ? "All on" : "All off");
    }

    private sealed record Entry(ImportedNetwork Network, string Fate, bool IsOn)
    {
        public string Name => $"{Network}{(Fate.Length > 0 ? ", " + Fate : "")}";

        public override string ToString() => $"{Name}, {(IsOn ? "on" : "off")}";
    }
}
