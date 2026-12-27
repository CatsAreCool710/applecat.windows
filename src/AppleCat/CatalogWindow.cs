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
using System.Windows.Automation;
using System.Windows.Controls;
using AppleCat.Core;
using AppleCat.Core.Extensions;

namespace AppleCat;

/// <summary>The scripts and plugins on AppleCat's site, to install or update.</summary>
internal sealed class CatalogWindow : Dialog
{
    private readonly ChatApp _app;
    private readonly TextBox _search;
    private readonly RowList _list = new("Scripts and plugins") { Height = 260 };
    private readonly TextBox _about;
    private readonly Button _install;
    private readonly Button _updateAll;
    private readonly Button _page;
    private string _state = "Getting the list…";
    private bool _isBusy;

    public CatalogWindow(Window? owner, ChatApp app)
        : base(owner, "Get scripts and plugins")
    {
        _app = app;
        var form = new Form();
        _search = form.AddText("_Find", "");
        form.Add("_Scripts and plugins", _list);
        _about = form.AddText("_Details", _state, hasLines: true);
        _about.IsReadOnly = true;
        _about.AcceptsReturn = false;
        _about.TextWrapping = TextWrapping.Wrap;
        _about.MaxWidth = 520;
        _install = MakeButton("_Install", () => _ = InstallAsync());
        _updateAll = MakeButton("Update _all", () => _ = UpdateAllAsync());
        _page = MakeButton("Open _web page", () => UpdateWindow.Browse(Catalog.PageOf(Selected!.Item.Info)));
        Fill(form, _install, _updateAll, _page, MakeButton("Close", Close, isCancel: true));
        _search.TextChanged += (_, _) => Refresh();
        _list.SelectionChanged += (_, _) => ShowSelected();
        _list.Chosen += _ => _ = InstallAsync();
        _list.ContextMenu = ChatWindow.MakeContextMenu(_list, FillMenu);
        Refresh();
        Loaded += (_, _) =>
        {
            _search.Focus();
            _ = LoadAsync();
        };
    }

    private Row? Selected => _list.SelectedItem as Row;

    private async Task LoadAsync()
    {
        var problem = await _app.Catalog.RefreshAsync();
        if (!IsLoaded)
        {
            return;
        }

        _state = problem ?? "";
        Refresh();
        _app.Announcer.Answer(problem ?? (_app.Catalog.Updates.Count is > 0 and var updates
            ? $"{Wording.Count(_app.Catalog.Items.Length, "script or plugin", "scripts and plugins")}, {Wording.Count(updates, "update", "updates")}"
            : Wording.Count(_app.Catalog.Items.Length, "script or plugin", "scripts and plugins")));
    }

    /// <summary>Those to update first, then the rest by kind and name.</summary>
    private void Refresh()
    {
        var text = _search.Text.Trim();
        bool Has(string where) => where.Contains(text, StringComparison.CurrentCultureIgnoreCase);
        var rows = _app.Catalog.Items.Where(i => Has(i.Info.Name) || Has(i.Info.About) || Has(i.Info.Group))
            .Select(i => new Row(i, _app.Catalog.VersionHere(i), _app.Catalog.IsUpdate(i))).OrderByDescending(r => r.IsUpdate).ToList();
        _list.Refill(rows, r => (r.Item.Info.Kind, r.Item.Info.Name));
        ShowSelected();
    }

    private void ShowSelected()
    {
        var row = Selected;
        _install.Content = row?.IsUpdate == true ? "_Update" : row?.Here is not null ? "_Install again" : "_Install";
        _install.IsEnabled = row is not null;
        _updateAll.IsEnabled = _app.Catalog.Updates.Count > 0;
        _page.IsEnabled = row is not null;
        _about.Text = row is null ? _state.Length > 0 ? _state : "Nothing found" : TextOf(row);
    }

    /// <summary>What can be done with the selected one, for Shift+F10.</summary>
    private void FillMenu(ContextMenu menu)
    {
        if (Selected is not { } row)
        {
            return;
        }

        if (!_isBusy)
        {
            menu.Items.Add(ChatWindow.Item((string)_install.Content, () => _ = InstallAsync()));
        }

        menu.Items.Add(ChatWindow.Item("Open _web page", () => UpdateWindow.Browse(Catalog.PageOf(row.Item.Info))));
    }

    private string TextOf(Row row)
    {
        var info = row.Item.Info;
        List<string> lines =
        [
            info.About, "", $"Version: {info.Version}{(row.Here is { Length: > 0 } here && here != info.Version ? $" (you have {here})" : "")}",
            "Author: " + info.Author, "License: " + info.License,
            "Uses: " + (info.IsPlugin ? "anything, as every plugin can" : row.Item.Uses.IsEmpty ? "nothing outside AppleCat" : string.Join(", ", row.Item.Uses)),
        ];
        if (info.Needs.Length > 0)
        {
            lines.Add($"Needs: AppleCat {info.Needs} or later");
        }

        // Before an update only what it brings.
        IReadOnlyList<ExtensionChange> changes = row.IsUpdate ? _app.Catalog.News(row.Item) : info.Changes;
        if (changes.Count > 0)
        {
            lines.InsertRange(row.IsUpdate ? 0 : lines.Count, row.IsUpdate ? [ExtensionChange.TextOf(changes), ""] : ["", ExtensionChange.TextOf(changes)]);
        }

        return string.Join('\n', lines);
    }

    private Task InstallAsync() => Selected is not { } row ? Task.CompletedTask : WorkAsync(async () =>
    {
        var name = row.Item.Info.Name;
        _app.Announcer.Answer($"Getting {name}");
        if (await _app.Catalog.InstallAsync(row.Item, loads: row.Here is null) is { } problem)
        {
            return problem;
        }

        _app.Announcer.Answer(row.IsUpdate ? $"{name} updated to {row.Item.Info.Version}" : _app.Extensions.Find(name) is null ? $"{name} installed" : $"{name} installed and loaded");
        return null;
    });

    private Task UpdateAllAsync() => WorkAsync(async () =>
    {
        List<string> problems = [];
        var updates = _app.Catalog.Updates;
        _app.Announcer.Answer("Updating");
        foreach (var item in updates)
        {
            if (await _app.Catalog.InstallAsync(item, loads: false) is { } problem)
            {
                problems.Add(problem);
            }
        }

        _app.Announcer.Answer(Wording.Count(updates.Count - problems.Count, "update installed", "updates installed"));
        return problems.Count > 0 ? string.Join('\n', problems) : null;
    });

    /// <summary>
    /// One at a time. The buttons stay on meanwhile: one that goes off loses focus, and the user
    /// may have gone somewhere else by the time that it would be given back.
    /// </summary>
    private async Task WorkAsync(Func<Task<string?>> work)
    {
        if (_isBusy)
        {
            _app.Announcer.Answer("Still busy with the last one");
            return;
        }

        _isBusy = true;
        string? problem;
        try
        {
            problem = await work();
        }
        finally
        {
            _isBusy = false;
        }

        if (!IsLoaded)
        {
            return;
        }

        var focused = System.Windows.Input.Keyboard.FocusedElement as Button;
        Refresh();
        if (focused is { IsEnabled: false } && GetWindow(focused) == this)
        {
            _list.FocusRow();
        }

        if (problem is not null)
        {
            MessageBox.Show(this, problem, Title, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private sealed record Row(CatalogItem Item, string? Here, bool IsUpdate)
    {
        public override string ToString() => $"{Item.Info.Name} {Item.Info.Version}, {Item.Info.Kind}{(IsUpdate ? $", update{(Here is { Length: > 0 } ? $", you have {Here}" : "")}" : Here is not null ? ", installed" : "")}";
    }
}
