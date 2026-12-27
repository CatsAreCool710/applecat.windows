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

using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using AppleCat.Core;
using AppleCat.Core.Extensions;

namespace AppleCat;

/// <summary>The scripts and plugins in their folders: which are loaded, and what they do and use.</summary>
internal sealed class ScriptsWindow : Dialog
{
    private readonly ChatApp _app;
    private readonly RowList _list = new("Scripts and plugins") { Height = 260 };
    private readonly TextBox _about;
    private readonly Button _load;
    private readonly Button _reload;
    private readonly Button _remove;

    public ScriptsWindow(Window owner, ChatApp app)
        : base(owner, "Scripts and plugins")
    {
        _app = app;
        var form = new Form();
        form.Add("_Scripts and plugins", _list);
        _about = form.AddText("_Details", "", hasLines: true);
        _about.IsReadOnly = true;
        _about.IsReadOnlyCaretVisible = true;
        _about.AcceptsReturn = false;
        _about.TextWrapping = TextWrapping.Wrap;
        _about.MaxWidth = 520;

        _load = MakeButton("_Load", Toggle);
        _reload = MakeButton("_Reload", () => Load(Selected!));
        _remove = MakeButton("Re_move…", Remove);
        Fill(form, _load, _reload, MakeButton("_Get more…", GetMore), MakeButton("_Install from file…", Install), _remove, MakeButton("Script _folder", () => Open(app.Extensions.ScriptFolder)),
            MakeButton("_Plugin folder", () => Open(app.Extensions.PluginFolder)), MakeButton("Close", Close, isCancel: true));
        _list.SelectionChanged += (_, _) => ShowSelected();
        _list.Chosen += _ => Toggle();
        app.Extensions.Changed += Refresh;
        Closed += (_, _) => app.Extensions.Changed -= Refresh;

        // Files can have come or gone while another program was in front.
        Activated += (_, _) => Refresh();
        Refresh();
        Loaded += (_, _) => _list.FocusRow();
    }

    private Row? Selected => _list.SelectedItem as Row;

    private void Refresh()
    {
        var before = Selected;
        IEnumerable<Row> Rows(bool isPlugin) => _app.Extensions.Available(isPlugin).Select(n =>
            new Row(n, isPlugin, _app.Extensions.Find(n) is { } found && found.IsPlugin == isPlugin));
        List<Row> rows = [.. Rows(isPlugin: false), .. Rows(isPlugin: true)];
        if (rows.SequenceEqual(_list.Items.OfType<Row>()) && _list.Items.Count > 0)
        {
            ShowSelected();
            return;
        }

        var hadFocus = _list.IsKeyboardFocusWithin;
        _list.ItemsSource = rows;
        _list.SelectedIndex = Math.Max(0, rows.FindIndex(r => r.Name == before?.Name && r.IsPlugin == before.IsPlugin));
        ShowSelected();
        if (hadFocus)
        {
            _list.FocusRow();
        }
    }

    private void ShowSelected()
    {
        var row = Selected;
        if ((_reload.IsKeyboardFocused && row?.IsLoaded != true) || ((_load.IsKeyboardFocused || _remove.IsKeyboardFocused) && row is null))
        {
            // Focus would be nowhere once the button is off.
            _list.FocusRow();
        }

        _load.IsEnabled = row is not null;
        _load.Content = row?.IsLoaded == true ? "Un_load" : "_Load";
        _reload.IsEnabled = row?.IsLoaded == true;
        _remove.IsEnabled = row is not null;
        _about.Text = row is null ? "No scripts or plugins yet. Get more has those on AppleCat's site" : _app.Extensions.Describe(row.Name, row.IsPlugin);
    }

    private void Toggle()
    {
        if (Selected is not { } row)
        {
            return;
        }

        if (row.IsLoaded)
        {
            _app.Extensions.TurnOff(row.Name);
            _app.Announcer.Answer($"{row.Name} unloaded");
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
        new CatalogWindow(this, _app).ShowDialog();
        Refresh();
    }

    private void Install()
    {
        var picker = new Microsoft.Win32.OpenFileDialog { Title = "Install a script or plugin", Filter = $"AppleCat packages|*{ExtensionPackage.Ending}|All files|*.*" };
        if (picker.ShowDialog(this) == true)
        {
            InstallWindow.Open(this, _app, picker.FileName);
        }
    }

    private void Remove()
    {
        if (Selected is { } row
            && MessageBox.Show(this, $"Delete {row.Name} from this computer? Its settings are kept.", "Remove", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes)
        {
            if (_app.Extensions.Remove(row.Name, row.IsPlugin) is { } problem)
            {
                MessageBox.Show(this, problem, row.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            else
            {
                _app.Announcer.Answer($"{row.Name} removed");
            }
        }
    }

    private static void Open(string folder)
    {
        Directory.CreateDirectory(folder);
        using var _ = Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
    }

    private sealed record Row(string Name, bool IsPlugin, bool IsLoaded)
    {
        public override string ToString() => $"{Name}, {(IsPlugin ? "plugin" : "script")}, {(IsLoaded ? "loaded" : "not loaded")}";
    }
}
