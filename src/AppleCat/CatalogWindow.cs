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

/// <summary>The plugins and scripts on AppleCat's site, on a tab each, to install or update.</summary>
internal sealed class CatalogWindow : Dialog
{
    private readonly ChatApp _app;
    private readonly TextBox _search;
    private readonly ComboBox _category;
    private readonly Tabs _tabs = new() { Margin = new Thickness(8, 0, 8, 0) };
    private readonly RowList[] _lists = [new("Plugins") { Height = 220 }, new("Scripts") { Height = 220 }];
    private readonly TextBox _about;
    private readonly Button _install;
    private readonly Button _updateAll;
    private readonly Button _page;
    private string _state = "Getting the list…";
    private bool _isBusy;

    public CatalogWindow(Window? owner, ChatApp app, bool isAtScripts = false)
        : base(owner, "Get scripts and plugins")
    {
        _app = app;
        var top = new Form();
        _search = top.AddText("_Find", "");
        _category = top.AddChoice("_Category", ["All", .. Categories.All], 0);
        AutomationProperties.SetName(_tabs, "Scripts and plugins");
        foreach (var list in _lists)
        {
            _tabs.Items.Add(new TabItem { Header = new GroupTitle(), Content = list });
            list.SelectionChanged += (_, _) => ShowSelected();
            list.Chosen += _ => _ = InstallAsync();
            list.ContextMenu = ChatWindow.MakeContextMenu(list, FillMenu);
        }

        _tabs.SelectedIndex = isAtScripts ? 1 : 0;
        _tabs.SelectionChanged += (_, e) =>
        {
            if (e.OriginalSource == _tabs)
            {
                ShowSelected();
            }
        };
        var form = new Form();
        _about = form.AddText("_Details", _state, hasLines: true);
        _about.IsReadOnly = true;
        _about.AcceptsReturn = false;
        _about.TextWrapping = TextWrapping.Wrap;
        _about.MaxWidth = 520;
        _install = MakeButton("_Install", () => _ = InstallAsync());
        _updateAll = MakeButton("Update _all", () => _ = UpdateAllAsync());
        _page = MakeButton("Open _web page", () => Outside.Browse(_app, Catalog.PageOf(Selected!.Item.Info).AbsoluteUri));
        Fill(new StackPanel { Children = { top, _tabs, form } }, _install, _updateAll, _page, MakeButton("Close", Close, isCancel: true));
        _search.TextChanged += (_, _) => Refresh();
        _category.SelectionChanged += (_, _) =>
        {
            Refresh();
            app.Announcer.Answer(Found());
        };
        WhenTypingPauses(_search, () => app.Announcer.Answer(Found()));
        Refresh();
        Loaded += (_, _) =>
        {
            _search.Focus();
            _ = LoadAsync();
        };
    }

    private RowList List => _lists[Math.Max(0, _tabs.SelectedIndex)];

    private Row? Selected => List.SelectedItem as Row;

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

    /// <summary>On each tab those to update first, then the rest by name. The tabs say how many there are of what was looked for.</summary>
    private void Refresh()
    {
        var text = _search.Text.Trim();
        var category = _category.SelectedIndex > 0 ? Categories.All[_category.SelectedIndex - 1] : null;
        var rows = _app.Catalog.Items.Where(i => Categories.IsListed(i.Info, category, text, _app.Catalog.IsUpdate(i)))
            .Select(i => new Row(i, _app.Catalog.VersionHere(i), _app.Catalog.IsUpdate(i))).OrderByDescending(r => r.IsUpdate).ToList();
        for (var i = 0; i < _lists.Length; i++)
        {
            List<Row> own = [.. rows.Where(r => r.Item.Info.IsPlugin == (i == 0))];
            _lists[i].Refill(own, r => r.Item.Info.Name);
            var updates = own.Count(r => r.IsUpdate);
            var title = (i == 0 ? "Plugins" : "Scripts") + (updates > 0 ? $" ({Wording.Count(updates, "update", "updates")})" : text.Length > 0 || category is not null ? $" ({own.Count} found)" : "");
            var tab = (TabItem)_tabs.Items[i];
            ((GroupTitle)tab.Header).Text = title;
            AutomationProperties.SetName(tab, title);
        }

        if ((text.Length > 0 || category is not null) && List.Items.Count == 0 && Array.FindIndex(_lists, l => l.Items.Count > 0) is >= 0 and var other)
        {
            // What was looked for is on the other tab only.
            _tabs.SelectedIndex = other;
        }

        ShowSelected();
    }

    /// <summary>How many there are on each tab of what was looked for.</summary>
    private string Found() => _state.Length > 0 && _app.Catalog.Items.IsEmpty ? _state
        : (_lists[0].Items.Count, _lists[1].Items.Count) switch
        {
            (0, 0) => "Nothing found",
            (var plugins, 0) => Wording.Count(plugins, "plugin", "plugins"),
            (0, var scripts) => Wording.Count(scripts, "script", "scripts"),
            var (plugins, scripts) => $"{Wording.Count(plugins, "plugin", "plugins")}, {Wording.Count(scripts, "script", "scripts")}",
        };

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

        menu.Items.Add(ChatWindow.Item("Open _web page", () => Outside.Browse(_app, Catalog.PageOf(row.Item.Info).AbsoluteUri)));
    }

    private string TextOf(Row row)
    {
        var info = row.Item.Info;
        List<string> lines =
        [
            info.About, "", $"Version: {info.Version}{(row.Here is { Length: > 0 } here && here != info.Version ? $" (you have {here})" : "")}",
            "Category: " + (info.Group.Length > 0 ? info.Group : "none"), "Author: " + info.Author, "License: " + info.License,
            "Uses: " + (info.IsPlugin ? "anything, as every plugin can" : row.Item.Uses.IsEmpty ? "nothing outside AppleCat" : string.Join(", ", row.Item.Uses)),
        ];
        if (info.Needs.Length > 0)
        {
            lines.Add($"Needs: AppleCat {info.NeedsInWords}");
        }

        if (info.Places.Length > 0)
        {
            lines.Add(info.Places);
        }

        if (info.IsLibrary)
        {
            lines.Add("A library: it does nothing by itself, and comes along with the scripts that need it");
        }

        lines.AddRange(info.Libraries.Select(l => $"Comes with the library {l.Name}"));
        lines.AddRange(info.Files.Select(f => $"Comes with {f}"));

        // Before an update only what it brings.
        IReadOnlyList<ExtensionChange> changes = row.IsUpdate ? _app.Catalog.News(row.Item) : ExtensionChange.For(info.Changes, _app.Kind);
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
    internal async Task WorkAsync(Func<Task<string?>> work)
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
            if (problem is not null)
            {
                _app.Announcer.Answer(problem);
            }

            return;
        }

        var focused = System.Windows.Input.Keyboard.FocusedElement as Button;
        Refresh();
        if (focused is { IsEnabled: false } && GetWindow(focused) == this)
        {
            List.FocusRow();
        }

        if (problem is not null)
        {
            MessageBox.Show(this, problem, Title, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private sealed record Row(CatalogItem Item, string? Here, bool IsUpdate)
    {
        public override string ToString() => $"{Item.Info.Name} {Item.Info.Version}{(IsUpdate ? $", update{(Here is { Length: > 0 } ? $", you have {Here}" : "")}" : Here is not null ? ", installed" : "")}";
    }
}
