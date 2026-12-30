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
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using AppleCat.Core;
using AppleCat.Core.Extensions;

namespace AppleCat;

/// <summary>
/// The scripts and plugins in their folders, on a tab each: which are loaded, what they do and use, and which have updates.
/// A third tab has what removed ones left behind.
/// </summary>
internal sealed class ScriptsWindow : Dialog
{
    private readonly ChatApp _app;
    private readonly Tabs _tabs = new() { Margin = new Thickness(8, 8, 8, 0) };
    private readonly RowList[] _lists = [new("Plugins") { Height = 220, Empty = NoneOf("plugins") }, new("Scripts") { Height = 220, Empty = NoneOf("scripts") }];
    private readonly LeftBehindPage _left;
    private readonly ExtensionWork _work;
    private readonly Form _form = new();
    private readonly TextBox _about;
    private readonly Button _load;
    private readonly Button _reload;
    private readonly Button _how;
    private readonly Button _update;
    private readonly Button _news;
    private readonly Action<string, Window>? _openSettings;
    private readonly Button _updateAll;
    private readonly Button _remove;
    private readonly Button _edit;
    private readonly Button _new;
    private readonly Button _folder;
    private readonly Button _cancel;

    /// <summary>What was said when one was removed, to read again until the user goes to another row.</summary>
    private (string Text, Row? At)? _farewell;

    /// <param name="openSettings">Opens the settings at a page.</param>
    public ScriptsWindow(Window owner, ChatApp app, Action<string, Window>? openSettings = null)
        : base(owner, "Scripts and plugins")
    {
        (_app, _openSettings) = (app, openSettings);
        _work = new ExtensionWork(this, app);
        AsksRemoval = question => RemoveExtensionWindow.For(this, question);
        AutomationProperties.SetName(_tabs, "Scripts and plugins");
        foreach (var list in _lists)
        {
            _tabs.Items.Add(new TabItem { Header = new GroupTitle(), Content = list });
            list.SelectionChanged += (_, _) => ShowSelected();
            list.Chosen += _ => Toggle();
            list.ContextMenu = ChatWindow.MakeContextMenu(list, FillMenu);
        }

        _left = new LeftBehindPage(app);
        var last = new TabItem { Header = new GroupTitle { Text = "Left behind" }, Content = _left };
        AutomationProperties.SetName(last, "Left behind");
        _tabs.Items.Add(last);
        _about = _form.AddText("_Details", "", hasLines: true);
        _about.IsReadOnly = true;
        _about.AcceptsReturn = false;
        _about.TextWrapping = TextWrapping.Wrap;
        _load = MakeButton("_Load", Toggle);
        _load.Margin = new Thickness(0);
        _reload = MakeButton("_Reload", () => Load(Selected!));
        _how = MakeButton("_How to use it…", () => ShowHelp(Selected!));
        _update = MakeButton("_Update", UpdateSelected);
        _news = MakeButton("What's _new…", ShowNews);
        _remove = MakeButton("Re_move…", Remove);
        _edit = MakeButton("_Edit…", Edit);
        _new = MakeButton("Ne_w script…", Make);
        _form.Children.Add(new WrapPanel { Children = { _load, _reload, _how, _update, _news, _edit, _remove, _new } });
        _updateAll = MakeButton("Update _all", () => _ = _work.UpdateAllAsync());
        _folder = MakeButton("Open _folder", OpenFolder);
        _cancel = MakeButton("Cancel", _work.Stop);
        var whole = new StackPanel { Children = { _tabs, _form } };
        Fill(whole, _updateAll, MakeButton("_Get more…", GetMore), MakeButton("_Install from file…", Install), _folder, _cancel, MakeButton("Close", Close, isCancel: true));
        _work.Changed += ShowSelected;
        _tabs.SelectionChanged += (_, e) =>
        {
            if (e.OriginalSource == _tabs)
            {
                if (IsAtLeft)
                {
                    _left.Refresh();
                }

                ShowSelected();
            }
        };
        app.Extensions.Changed += Refresh;
        app.Catalog.Changed += Refresh;
        Closed += (_, _) =>
        {
            app.Extensions.Changed -= Refresh;
            app.Catalog.Changed -= Refresh;
        };

        // Files can have come or gone while another program was in front.
        Activated += (_, _) => Refresh();
        Refresh();

        // Scripts are first to see only when there are no plugins.
        _tabs.SelectedIndex = _lists[0].Items.Count == 0 && _lists[1].Items.Count > 0 ? 1 : 0;
        Loaded += (_, _) =>
        {
            List.FocusRow();
            _ = LookForUpdatesAsync();
        };
    }

    /// <summary>Asks before one is removed. Tests answer by themselves.</summary>
    internal Func<ExtensionQuestion, bool?> AsksRemoval { get; set; }

    internal ExtensionWork Work => _work;

    internal LeftBehindPage Leftovers => _left;

    /// <summary>Goes to the tab with what removed ones left behind.</summary>
    internal void ShowLeftovers() => _tabs.SelectedIndex = _lists.Length;

    private bool IsAtLeft => _tabs.SelectedIndex == _lists.Length;

    private RowList List => IsAtLeft ? _left.List : _lists[Math.Max(0, _tabs.SelectedIndex)];

    private Row? Selected => List.SelectedItem as Row;

    /// <summary>Opening this window is asking for what is new, unless the user wants no such checks.</summary>
    private async Task LookForUpdatesAsync()
    {
        if (_app.Preferences.ExtensionCheck == UpdateCheck.Never)
        {
            return;
        }

        var problem = await _app.Catalog.RefreshAsync(_work.WhileOpen);
        if (!IsLoaded)
        {
            return;
        }

        Refresh();
        if (problem is not null)
        {
            Hint(_app.Announcer, "Couldn't look for updates. " + problem);
        }
        else if (Found() is { Length: > 0 } found)
        {
            Hint(_app.Announcer, found);
        }
    }

    /// <summary>Which have updates, apart from each other those that Update all leaves alone.</summary>
    private string Found()
    {
        static string Names(IReadOnlyList<CatalogItem> all) => string.Join(", ", all.Select(u => $"{u.Info.Name} {u.Info.Version}"));
        var (updates, own) = (_app.Catalog.Updates, _app.Catalog.UpdatesToAsk);
        return string.Join(". ", new[]
        {
            updates.Count == 0 ? "" : $"{Wording.Count(updates.Count, "update", "updates")}: {Names(updates)}",
            own.Count == 0 ? "" : $"{Wording.Count(own.Count, "update", "updates")} for what you made or changed: {Names(own)}",
        }.Where(t => t.Length > 0));
    }

    private void Refresh()
    {
        if (IsAtLeft)
        {
            _left.Refresh();
        }

        var own = _app.Catalog.UpdatesToAsk;
        for (var i = 0; i < _lists.Length; i++)
        {
            var (list, isPlugin) = (_lists[i], i == 0);
            List<Row> rows = [.. _app.Extensions.Available(isPlugin).Select(n => new Row(n, isPlugin, _app.Extensions.InfoOf(n, isPlugin).Version,
                _app.Extensions.Find(n) is { } found && found.IsPlugin == isPlugin,
                _app.Extensions.Find(n) is null && _app.Settings.Extensions.GetValueOrDefault(n) is { IsOn: true },
                _app.Catalog.Find(n, isPlugin) is { } item && _app.Catalog.IsUpdate(item) ? item.Info.Version : null, own.Any(u => u.Info.IsPlugin == isPlugin && u.Info.Name.Equals(n, StringComparison.OrdinalIgnoreCase))))];
            var updates = rows.Count(r => r.Update is not null);
            var title = (isPlugin ? "Plugins" : "Scripts") + (updates > 0 ? $" ({Wording.Count(updates, "update", "updates")})" : "");
            var tab = (TabItem)_tabs.Items[i];
            ((GroupTitle)tab.Header).Text = title;
            AutomationProperties.SetName(tab, title);
            if (rows.SequenceEqual(list.Rows<Row>()))
            {
                continue;
            }

            list.Refill(rows, r => r.Name);
        }

        ShowSelected();
    }

    private void ShowSelected()
    {
        var row = Selected;
        var (hadFocus, isLoaded) = (new[] { _load, _reload, _how, _update, _news, _updateAll, _remove, _edit, _cancel }.Any(b => b.IsKeyboardFocused), row?.IsLoaded == true);
        _form.Visibility = _folder.Visibility = IsAtLeft ? Visibility.Collapsed : Visibility.Visible;
        _cancel.Visibility = _work.IsBusy ? Visibility.Visible : Visibility.Collapsed;
        _load.IsEnabled = row is not null;
        _load.Content = row?.Action ?? "_Load";
        _reload.IsEnabled = isLoaded || row?.IsOn == true;
        _how.IsEnabled = isLoaded;
        _update.IsEnabled = row?.Update is not null;
        _updateAll.IsEnabled = _app.Catalog.Updates.Count > 0;
        _news.IsEnabled = row is not null && (row.Update is not null || !_app.Extensions.InfoOf(row.Name, row.IsPlugin).Changes.IsEmpty);
        _remove.IsEnabled = row is not null;
        _edit.IsEnabled = row is { IsPlugin: false };
        _edit.Visibility = _new.Visibility = _tabs.SelectedIndex == 1 ? Visibility.Visible : Visibility.Collapsed;
        if (hadFocus && Keyboard.FocusedElement is not Button { IsEnabled: true, Visibility: Visibility.Visible })
        {
            // Focus would be nowhere once the button is off.
            List.FocusRow();
        }

        if (_farewell is { } said && said.At?.Name != row?.Name)
        {
            _farewell = null;
        }

        _about.Text = (_farewell is { } last ? last.Text + ".\n" : "") + (row is null ? List.Empty
            : (row.Update is { } update ? $"Update to {update} available{(row.IsOwn ? ". It takes the place of what you made or changed" : "")}\n{Changes(row)}\n" : "") + _app.Extensions.Describe(row.Name, row.IsPlugin));
    }

    private static string NoneOf(string kind) => $"No {kind} yet. Get more has those on AppleCat's site";

    private CatalogItem ItemOf(Row row) => _app.Catalog.Find(row.Name, row.IsPlugin)!;

    private string Changes(Row row) => _app.Catalog.News(ItemOf(row)) is { Count: > 0 } news ? ExtensionChange.TextOf(news) + "\n" : "";

    private void UpdateSelected()
    {
        if (Selected is { Update: not null } row)
        {
            _ = _work.GetAsync(ItemOf(row));
        }
    }

    /// <summary>What an update brings, or without one, what changed until now.</summary>
    private void ShowNews()
    {
        if (Selected is not { } row)
        {
            return;
        }

        var has = $"You have {(row.Version.Length > 0 ? row.Version : "a version without a number")}.";
        var window = row.Update is { } update ? new NewsWindow(this, row.Name, $"{has} {update} is available.", _app.Catalog.News(ItemOf(row)), canUpdate: true, l => Outside.Browse(_app, l))
            : new NewsWindow(this, row.Name, has, ExtensionChange.For(_app.Extensions.InfoOf(row.Name, row.IsPlugin).Changes, _app.Kind), canUpdate: false, l => Outside.Browse(_app, l));
        if (window.ShowDialog() == true)
        {
            UpdateSelected();
        }
    }

    /// <summary>What can be done with the selected one, for Shift+F10.</summary>
    private void FillMenu(ContextMenu menu)
    {
        if (Selected is not { } row)
        {
            return;
        }

        void Add(string title, Action run) => menu.Items.Add(ChatWindow.Item(title, run));
        if (row.Update is { } update)
        {
            Add($"_Update to {ChatWindow.Plain(update)}", UpdateSelected);
        }

        if (_news.IsEnabled)
        {
            Add("What's _new…", ShowNews);
        }

        Add(row.Action, Toggle);
        if (row.IsLoaded || row.IsOn)
        {
            Add("_Reload", () => Load(row));
        }

        if (row.IsLoaded)
        {
            Add("_How to use it…", () => ShowHelp(row));
        }

        if (_openSettings is not null && _app.Extensions.Find(row.Name) is { OwnSettings.Count: > 0 } loaded && loaded.IsPlugin == row.IsPlugin)
        {
            Add("_Settings…", () => _openSettings(loaded.Title, this));
        }

        if (_app.Catalog.Find(row.Name, row.IsPlugin) is { } item)
        {
            Add("Open _web page", () => Outside.Browse(_app, Catalog.PageOf(item.Info).AbsoluteUri));
        }

        if (!row.IsPlugin)
        {
            Add("_Edit…", Edit);
        }

        Add("Chec_k for mistakes…", () => Check(row));
        if (!row.IsPlugin)
        {
            Add("_Test in a pretend channel…", () => Test(row));
        }

        var isWatched = _app.Extensions.Watched(row.IsPlugin).Contains(row.Name);
        var watch = ChatWindow.Item("Reload when sa_ved", () => Watch(row, !isWatched));
        (watch.IsCheckable, watch.IsChecked) = (true, isWatched);
        menu.Items.Add(watch);
        Add("Re_move…", Remove);
    }

    /// <summary>What /help plugin NAME tells, as a page.</summary>
    private void ShowHelp(Row row)
    {
        if (_app.Extensions.Find(row.Name) is { } loaded && loaded.IsPlugin == row.IsPlugin)
        {
            HelpWindow.Show(this, $"How to use {loaded.Title}", HelpPage.Of(loaded, _app.Current), l => Outside.Browse(_app, l));
        }
    }

    /// <summary>For whoever makes it: what to mend before others get it.</summary>
    private void Check(Row row)
    {
        var found = _app.Extensions.Check(row.Name, row.IsPlugin);
        new TextWindow(this, $"Check of {row.Name}", found.Count == 0 ? "Nothing to mend." : string.Join(Environment.NewLine, found.Select(f => f + ".")), false).ShowDialog();
    }

    private async void Test(Row row)
    {
        if (_app.Extensions.WhyNoTrial(row.Name) is { } why)
        {
            _app.Announcer.Answer(why);
            return;
        }

        _app.Announcer.Answer($"Trying out {row.Name}. This can take a minute");
        string text;
        try
        {
            text = string.Join(Environment.NewLine, (await _app.Extensions.TryOutAsync(row.Name)).Select(l => l + "."));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            text = $"{row.Name} couldn't be tried out: {e.Message}";
        }

        // The window may be closed by now, and then the answer is only spoken.
        if (IsLoaded)
        {
            new TextWindow(this, $"Test of {row.Name}", text, false).ShowDialog();
        }
        else
        {
            _app.Announcer.Answer(text);
        }
    }

    private void Watch(Row row, bool isOn) => Watch(row.Name, row.IsPlugin, isOn);

    internal void Watch(string name, bool isPlugin, bool isOn)
    {
        if (!isOn)
        {
            _app.Extensions.Unwatch(name, isPlugin);
            _app.Announcer.Answer($"{name} isn't watched any more");
        }
        else if (_app.Current is not { } where)
        {
            _app.Announcer.Answer("Open a buffer first");
        }
        else if (_app.Extensions.Watch(name, isPlugin, where) is { } watched)
        {
            _app.Announcer.Answer($"{watched} is loaded again each time that its file changes, until AppleCat closes");
        }
        else
        {
            _app.Announcer.Answer($"There is no {(isPlugin ? "plugin" : "script")} {name}");
        }
    }

    private void Edit()
    {
        if (Selected is { IsPlugin: false } row)
        {
            Edit(row.Name, editor => Dispatcher.BeginInvoke(() => BringUp(editor)), editor => editor.ShowDialog());
        }
    }

    internal void Edit(string name, Action<ScriptEditor> bringUp, Action<ScriptEditor> show)
    {
        if (ScriptEditor.Editing(_app, name) is { } open)
        {
            Close();
            bringUp(open);
            return;
        }

        show(new ScriptEditor(this, _app, name));
        Refresh();
    }

    private void Make()
    {
        if (FieldsWindow.For(this, "New script", null, new Field("_Name") { WhyNot = n => ExtensionInfo.IsName(n) ? null : "Use letters, digits, - and _" }) is not [var name])
        {
            return;
        }

        if (_app.Extensions.Make(name) is { } problem)
        {
            MessageBox.Show(this, problem, Title, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        Refresh();
        List.SelectedItem = List.Rows<Row>().FirstOrDefault(r => r.Name == name);
        Edit();
    }

    private void OpenFolder() => Open(_tabs.SelectedIndex == 1 ? _app.Extensions.ScriptFolder : _app.Extensions.PluginFolder);

    private void Toggle()
    {
        if (Selected is not { } row)
        {
            return;
        }

        if (row.IsLoaded || row.IsOn)
        {
            _app.Extensions.TurnOff(row.Name);
            _app.Announcer.Answer(row.IsLoaded ? $"{row.Name} unloaded" : $"{row.Name} turned off");
        }
        else
        {
            Load(row);
        }
    }

    private void Load(Row row)
    {
        if (_app.Extensions.Load(row.Name, row.IsPlugin) is { } problem)
        {
            MessageBox.Show(this, problem, row.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        else
        {
            _app.Announcer.Answer(_app.Extensions.Greeting(row.Name));
        }
    }

    private void GetMore()
    {
        new CatalogWindow(this, _app, isAtScripts: _tabs.SelectedIndex == 1).ShowDialog();
        Refresh();
    }

    private void Install()
    {
        var picker = new Microsoft.Win32.OpenFileDialog { Title = "Install a script or plugin", Filter = $"AppleCat packages|*{ExtensionPackage.Ending}|All files|*.*" };
        if (picker.Ask(this))
        {
            InstallWindow.Open(this, _app, picker.FileName);
        }
    }

    private void Remove()
    {
        if (Selected is not { } row || AsksRemoval(_app.Extensions.AskRemoval(row.Name, row.IsPlugin)) is not { } deletesData)
        {
            return;
        }

        var gone = _app.Extensions.InfoOf(row.Name, row.IsPlugin);
        var problem = _app.Extensions.Remove(row.Name, row.IsPlugin, deletesData);
        Refresh();
        if (problem is not null)
        {
            _work.Warns(problem);
            return;
        }

        var farewell = _app.Extensions.Farewell(gone);
        _farewell = (farewell, Selected);
        ShowSelected();
        _app.Announcer.Answer(farewell);
    }

    private void Open(string folder)
    {
        Directory.CreateDirectory(folder);
        if (Folders.Open(folder) is { } problem)
        {
            _app.Announcer.Answer(problem);
        }
    }

    private sealed record Row(string Name, bool IsPlugin, string Version, bool IsLoaded, bool IsOn, string? Update, bool IsOwn)
    {
        public string Action => IsLoaded ? "Un_load" : IsOn ? "_Turn off" : "_Load";

        public override string ToString() => $"{Name}{(Version.Length > 0 ? " " + Version : "")}, {(IsLoaded ? "loaded" : IsOn ? "not loaded, on at startup" : "not loaded")}{(Update is null ? "" : $", update to {Update} available{(IsOwn ? ", made or changed by you" : "")}")}";
    }
}
