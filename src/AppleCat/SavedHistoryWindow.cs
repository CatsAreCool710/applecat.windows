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

/// <summary>Every conversation that history is kept from, also those that aren't open any more.</summary>
internal sealed class SavedHistoryWindow : Dialog
{
    private readonly ChatApp _app;
    private readonly RowList _list = new("Conversations") { Height = 300, MinWidth = 560 };
    private readonly Button _export;
    private readonly Button _delete;

    public SavedHistoryWindow(Window? owner, ChatApp app)
        : base(owner, "Saved history")
    {
        _app = app;
        var form = new Form();
        form.Add("_Conversations", _list);
        _export = MakeButton("_Export…", () => _ = ExportAsync(this, app, Selected!.Saved.NetworkId, Selected.Saved.Name, Selected.Network, Selected.Name));
        _delete = MakeButton("_Delete…", Delete);
        Fill(form, _export, _delete, MakeButton("Close", Close, isCancel: true));
        _list.SelectionChanged += (_, _) => _export.IsEnabled = _delete.IsEnabled = Selected is not null;
        _export.IsEnabled = _delete.IsEnabled = false;
        Loaded += async (_, _) =>
        {
            _list.Focus();
            await RefreshAsync();
            if (_list.IsKeyboardFocusWithin)
            {
                _list.FocusRow();
            }
        };
    }

    private Row? Selected => _list.SelectedItem as Row;

    private async Task RefreshAsync()
    {
        var at = _list.SelectedIndex;
        var saved = await _app.History.ListAsync();
        if (!IsLoaded)
        {
            return;
        }

        List<Row> rows = [.. saved.Select(s => new Row(s, _app.NetworkOf(s) ?? "a removed network", _app.NameOf(s)))
            .OrderBy(r => r.Network, StringComparer.CurrentCultureIgnoreCase).ThenBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase)];
        _list.ItemsSource = rows;
        _list.SelectedIndex = Math.Min(Math.Max(0, at), rows.Count - 1);
        if (rows.Count == 0)
        {
            _app.Announcer.Answer("No history is saved");
        }
    }

    private async void Delete()
    {
        if (Selected is { } row && Delete(this, _app, row.Saved.NetworkId, row.Saved.Name, row.Name))
        {
            await RefreshAsync();
            _list.FocusRow();
        }
    }

    /// <summary>Asks for a file, and writes a conversation to it.</summary>
    public static async Task ExportAsync(Window owner, ChatApp app, string networkId, string key, string network, string name)
    {
        var usual = app.ExportPath(network, name);
        var picker = new Microsoft.Win32.SaveFileDialog { Title = $"Export history of {name}", Filter = "Text files|*.txt|All files|*.*", FileName = Path.GetFileName(usual) };
        if (picker.ShowDialog(owner) != true)
        {
            return;
        }

        var (count, problem) = await app.ExportAsync(networkId, key, picker.FileName);
        if (problem is null)
        {
            app.Announcer.Answer($"{Wording.Count(count, "line", "lines")} exported");
        }
        else
        {
            MessageBox.Show(owner, problem.TrimEnd('.') + ".", picker.Title, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    /// <summary>Deletes a conversation's history once the user is sure.</summary>
    public static bool Delete(Window owner, ChatApp app, string networkId, string key, string name)
    {
        if (MessageBox.Show(owner, $"Delete all saved history of {name}? This can't be undone. Text logs, and what a server or bouncer keeps, aren't deleted.",
            "Delete history", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
        {
            return false;
        }

        app.DeleteHistory(networkId, key);
        app.Announcer.Answer($"History of {name} deleted");
        return true;
    }

    private sealed record Row(SavedConversation Saved, string Network, string Name)
    {
        public override string ToString() => $"{Name} on {Network}, {Wording.Count(Saved.Count, "line", "lines")}, last {Wording.Moment(Saved.Last)}";
    }
}
