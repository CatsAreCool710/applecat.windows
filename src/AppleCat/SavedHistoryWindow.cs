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
using System.Windows.Input;
using AppleCat.Core;

namespace AppleCat;

/// <summary>Every buffer that history is kept from, also those that were closed: to read, export or delete it.</summary>
internal sealed class SavedHistoryWindow : Dialog
{
    private readonly ChatApp _app;
    private readonly CheckBox _onlyClosed;
    private readonly RowList _list = new("Buffers") { Empty = "Loading saved history", Height = 300, MinWidth = 560 };
    private readonly Button _open;
    private readonly Button _export;
    private readonly Button _exportAll;
    private readonly Button _delete;
    private bool _isFilled;
    private bool _closed;
    private bool _reading;
    private bool _repairing;
    private int _request;

    public SavedHistoryWindow(Window? owner, ChatApp app)
        : base(owner, "Closed buffers and history")
    {
        _app = app;
        Closed += (_, _) => _closed = true;
        var form = new Form();
        _onlyClosed = form.AddCheck("Only _closed buffers", true);
        form.Add("_Buffers", _list);
        _open = MakeButton("_Open", Open, isDefault: true);
        _export = MakeButton("_Export…", () => Export([Selected!.Saved], Selected.Name));
        _delete = MakeButton("_Delete…", () => _ = DeleteAsync());
        _exportAll = MakeButton("Export _all…", () =>
        {
            var rows = ForExport;
            Export(rows, Wording.Count(rows.Count, "buffer", "buffers"));
        });
        Fill(form, _open, _export, _delete, _exportAll, MakeButton("_Repair history", () => _ = RepairAsync()), MakeButton("Close", Close, isCancel: true));
        _list.SelectionChanged += (_, _) => EnableButtons();
        _list.Chosen += _ => Open();
        _list.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Delete && Selected is not null)
            {
                e.Handled = true;
                _ = DeleteAsync();
            }
        };
        _onlyClosed.Checked += async (_, _) => await RefreshAsync(tellsCount: true);
        _onlyClosed.Unchecked += async (_, _) => await RefreshAsync(tellsCount: true);
        EnableButtons();
        Loaded += async (_, _) =>
        {
            _list.Focus();
            await RefreshAsync(tellsCount: false);
            if (_list.IsKeyboardFocusWithin)
            {
                _list.FocusRow();
            }
        };
    }

    private Row? Selected => _reading ? null : _list.SelectedItem as Row;

    internal IReadOnlyList<SavedConversation> ForExport => _reading ? [] : [.. _list.Rows<Row>().Select(r => r.Saved)];

    private void EnableButtons()
    {
        _export.IsEnabled = _delete.IsEnabled = Selected is not null;

        // What was on a network that isn't there any more has nowhere to be shown.
        _open.IsEnabled = Selected is { } row && _app.NetworkOf(row.Saved) is not null;
        _exportAll.IsEnabled = !_reading && _list.Items.Count > 0;
    }

    internal Task RefreshAsync(bool tellsCount) => RefreshAsync(tellsCount, _app.TryKeptAsync());

    internal async Task RefreshAsync(bool tellsCount, Task<(IReadOnlyList<SavedConversation> Rows, string? Problem)> reading)
    {
        var request = ++_request;
        _reading = true;
        EnableButtons();
        var (saved, problem) = await reading;
        if (_closed || request != _request)
        {
            return;
        }

        var isOnlyClosed = _onlyClosed.IsChecked == true;
        List<Row> rows = [.. saved.Where(s => !isOnlyClosed || !_app.IsOpen(s)).Select(s => new Row(s, _app.NameOf(s), _app.Describe(s)))];
        _list.Empty = problem ?? (saved.Count == 0 ? "No history is saved" : "No closed buffer has history");
        _list.Refill(rows, r => (r.Saved.NetworkId, r.Saved.Name));
        _reading = false;
        EnableButtons();
        if (problem is not null)
        {
            _app.Announcer.Answer(problem);
        }
        else if (rows.Count == 0)
        {
            _app.Announcer.Answer(_list.Empty);
        }
        else if (tellsCount && _isFilled)
        {
            _app.Announcer.Answer(Wording.Count(rows.Count, "buffer", "buffers"));
        }

        _isFilled = true;
    }

    /// <summary>Saves what can be read from a damaged history.</summary>
    private async Task RepairAsync()
    {
        // A button that turned off would take the keyboard with it.
        if (_repairing)
        {
            _app.Announcer.Answer("Still repairing");
            return;
        }

        _repairing = true;
        _app.Announcer.Answer("Repairing history");
        var (worked, answer) = await _app.History.RepairAsync();
        _repairing = false;
        _app.Announcer.Answer(answer);
        if (worked && !_closed)
        {
            await RefreshAsync(tellsCount: false);
        }
    }

    /// <summary>Shows it again, to read. A channel isn't joined.</summary>
    private void Open()
    {
        if (Selected is { } row && _app.NetworkOf(row.Saved) is not null)
        {
            Close();
            _app.OpenKept(row.Saved);
        }
    }

    private void Export(IReadOnlyList<SavedConversation> which, string name)
    {
        new ExportWindow(this, _app, which, name).ShowDialog();
        _list.FocusRow();
    }

    private async Task DeleteAsync()
    {
        if (Selected is { } row && await DeleteAsync(this, _app, row.Saved.NetworkId, row.Saved.Name, row.Name))
        {
            await RefreshAsync(tellsCount: false);
            _list.FocusRow();
        }
    }

    /// <summary>Deletes a buffer's history once the user is sure.</summary>
    public static Task<bool> DeleteAsync(Window owner, ChatApp app, string networkId, string key, string name) =>
        DeleteAsync(app, networkId, key, name,
            text => ChoiceWindow.Agrees(owner, text, "Delete history", "_Delete history"),
            text => MessageBox.Show(owner, text, "Delete history", MessageBoxButton.OK, MessageBoxImage.Warning));

    internal static async Task<bool> DeleteAsync(ChatApp app, string networkId, string key, string name, Func<string, bool> asks, Action<string> problem)
    {
        if (!asks($"Delete all saved history of {name}? This can't be undone. Text logs, bookmarks, and what a server or bouncer keeps, aren't deleted."))
        {
            return false;
        }

        if (await app.DeleteHistoryAsync(networkId, key) is null)
        {
            problem($"The history of {name} couldn't be deleted. The error log says why.");
            return false;
        }

        app.Announcer.Answer($"History of {name} deleted");
        return true;
    }

    private sealed record Row(SavedConversation Saved, string Name, string About)
    {
        public override string ToString() => About;
    }
}
