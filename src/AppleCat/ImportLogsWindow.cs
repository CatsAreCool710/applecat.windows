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
using System.Windows.Input;
using AppleCat.Core;

namespace AppleCat;

/// <summary>Old text logs to put into the history: which, where each belongs, and what became of it.</summary>
internal sealed class ImportLogsWindow : Dialog
{
    private readonly ChatApp _app;
    private readonly LogList _logs;
    private readonly RowList _list = new("Logs") { Height = 280, MinWidth = 600, SelectionMode = SelectionMode.Extended };
    private readonly TextBlock _progress = new() { Margin = new Thickness(0, 6, 0, 0), MinHeight = 20 };
    private readonly Button _add;
    private readonly Button _change;
    private readonly Button _remove;
    private readonly Button _import;
    private readonly Button _stop;

    public ImportLogsWindow(Window? owner, ChatApp app)
        : base(owner, "Import old logs", canResize: true)
    {
        Size(760, 520);
        (_app, _logs) = (app, new LogList(app));
        var form = new Form();
        form.Add("_Logs", _list);
        form.Children.Add(_progress);
        form.AddNote("Text logs from other chat programs, and AppleCat's own logs and text exports, can be put into the history. What is there already isn't added again."
            + (_logs.Limits.Length > 0 ? " " + _logs.Limits : ""));
        _add = MakeButton("_Add files…", AddFiles);
        _change = MakeButton("_Change…", Change);
        _remove = MakeButton("_Remove", Remove);
        _import = MakeButton("_Import", () => _ = TellAsync(_logs.ImportAsync()), isDefault: true);
        _stop = MakeButton("_Stop", _logs.Stop);
        Fill(form, _add, MakeButton("Add _folder…", AddFolder), _change, _remove, _import, _stop, MakeButton("Close", Close, isCancel: true));
        _list.SelectionChanged += (_, _) => EnableButtons();
        _list.Chosen += _ => Change();
        _list.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Delete && Selected.Count > 0)
            {
                e.Handled = true;
                Remove();
            }
        };
        AllowDrop = true;
        Drop += (_, e) =>
        {
            if (e.Data.GetData(DataFormats.FileDrop) is string[] dropped)
            {
                e.Handled = true;
                Add(dropped);
            }
        };
        _logs.Changed += Refresh;
        Refresh();
        Loaded += (_, _) => _add.Focus();
        Closed += (_, _) =>
        {
            _logs.Changed -= Refresh;
            _logs.Clear();
        };
    }

    private IReadOnlyList<LogToImport> Selected => [.. _list.SelectedRows<Row>().Select(r => r.Log)];

    private void Refresh()
    {
        _list.Refill([.. _logs.Logs.Select(l => new Row(l, _logs.Describe(l)))], r => r.Log);
        _progress.Text = _logs.Progress;
        EnableButtons();
    }

    private void EnableButtons()
    {
        // A button that is turned off while it has focus would leave the user nowhere.
        if ((_import.IsKeyboardFocused && _logs.IsImporting) || (_stop.IsKeyboardFocused && !_logs.IsImporting))
        {
            _ = _list.Focus();
        }

        _change.IsEnabled = _remove.IsEnabled = !_logs.IsImporting && Selected.Count > 0;
        _import.IsEnabled = !_logs.IsImporting && _logs.Logs.Any(l => l.IsReady);
        _stop.IsEnabled = _logs.IsImporting;
    }

    private async Task TellAsync(Task<string> work)
    {
        var result = await work;
        if (IsLoaded)
        {
            _app.Announcer.Answer(result);
        }
    }

    private void Add(IEnumerable<string> paths)
    {
        _ = _list.Focus();
        _ = TellAsync(_logs.AddAsync(paths));
    }

    private void AddFiles()
    {
        var picker = new Microsoft.Win32.OpenFileDialog { Title = "Logs to import", Filter = "Text logs|*.*log;*.txt;*.text|All files|*.*", Multiselect = true };
        if (picker.ShowDialog(this) == true)
        {
            Add(picker.FileNames);
        }
    }

    private void AddFolder()
    {
        var picker = new Microsoft.Win32.OpenFolderDialog { Title = "Folder with logs", Multiselect = true };
        if (picker.ShowDialog(this) == true)
        {
            Add(picker.FolderNames);
        }
    }

    private void Remove()
    {
        if (!_logs.IsImporting)
        {
            _logs.Remove(Selected);
            _list.FocusRow();
        }
    }

    /// <summary>Asks where the selected logs belong. For several, what is left as it is stays different for each.</summary>
    private void Change()
    {
        if (_logs.IsImporting || Selected is not { Count: > 0 } chosen)
        {
            return;
        }

        var networks = _app.Networks.Where(n => n.IsShown).ToList();
        var its = chosen is [var one] ? one : null;
        var known = its?.Found?.Network ?? its?.Choice.Network;
        var fields = new List<Field>
        {
            new("_Network", (known is null ? 0 : networks.IndexOf(known) + 1).ToString(CultureInfo.InvariantCulture), FieldKind.Choice)
            {
                Choices = [its is null ? "As it is" : "Not chosen", .. networks.Select(n => n.Title)],
            },
            new("_Year of the first line, if the log doesn't say it", its?.Choice.Year?.ToString(CultureInfo.InvariantCulture) ?? "") { WhyNot = WhyNotYear },
        };
        if (its is not null)
        {
            fields.Insert(1, new("_Channel or nick", its.Found?.Buffer is { Length: > 0 } buffer ? buffer : its.Choice.Buffer ?? "") { WhyNot = t => t.Any(char.IsWhiteSpace) || t.Contains(',', StringComparison.Ordinal) ? "Type one channel or nick" : null });
        }

        var title = its is null ? Wording.Count(chosen.Count, "log", "logs") : Path.GetFileName(its.Path);
        if (FieldsWindow.For(this, $"Where {title} belongs", null, [.. fields]) is not { } said)
        {
            return;
        }

        var network = int.Parse(said[0], CultureInfo.InvariantCulture) is > 0 and var at ? networks[at - 1] : null;
        var name = its is null ? "" : said[1].Trim();
        var year = said[^1].Trim();
        _ = TellAsync(_logs.ChangeAsync(chosen, new LogChoice(network, name.Length > 0 ? name : null, year.Length > 0 ? int.Parse(year, CultureInfo.InvariantCulture) : null)));
        _list.FocusRow();
    }

    private string? WhyNotYear(string text) => text.Trim() is { Length: > 0 } typed
        && (!int.TryParse(typed, NumberStyles.None, CultureInfo.InvariantCulture, out var year) || year < 1980 || year > _app.Clock.GetLocalNow().Year)
        ? "Type a year with four digits, or nothing" : null;

    private sealed record Row(LogToImport Log, string About)
    {
        public override string ToString() => About;
    }
}
