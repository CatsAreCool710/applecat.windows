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

/// <summary>What of a history to export, and how. Asks for the place, and stays open until everything is written.</summary>
internal sealed class ExportWindow : Dialog
{
    private readonly ChatApp _app;
    private readonly IReadOnlyList<SavedConversation> _which;
    private readonly string _name;
    private readonly Pages _pages = new("Export");
    private readonly ComboBox _range;
    private readonly TextBox _from;
    private readonly TextBox _to;
    private readonly List<(ExportKinds Kind, CheckBox Box)> _kinds;
    private readonly CheckBox _hidesNicks;
    private readonly CheckBox _hidesAddresses;
    private readonly ComboBox _format;
    private readonly ComboBox _time;
    private readonly TextBox _own;
    private readonly CheckBox _isUtc;
    private readonly CheckBox _keepsFormatting;
    private readonly CheckBox _hasHeader;
    private readonly CheckBox _marksDays;
    private readonly ComboBox _files;
    private readonly CheckBox _isZip;
    private readonly PasswordBox _password;
    private readonly Button _export;
    private readonly Button _cancel;
    private CancellationTokenSource? _running;

    /// <param name="which">The buffers to export.</param>
    /// <param name="name">What they are called together: a buffer, or how many there are.</param>
    public ExportWindow(Window? owner, ChatApp app, IReadOnlyList<SavedConversation> which, string name)
        : base(owner, $"Export history of {name}", canResize: true)
    {
        Size(640, 480);
        (_app, _which, _name) = (app, which, name);
        var last = app.LastExport;
        var what = new Form();
        _range = what.AddChoice("_From when", ExportTitles.Ranges, 0);
        var today = app.Clock.GetLocalNow().ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        _from = what.AddText("Fi_rst day (year-month-day)", today);
        _to = what.AddText("_Last day (year-month-day)", today);
        _kinds = [.. ExportTitles.Kinds.Select(k => (k.Kind, what.AddCheck(k.Kind switch
        {
            ExportKinds.Messages => "_Messages and notices",
            ExportKinds.Actions => "_Actions",
            ExportKinds.Joins => "_Joins and parts",
            ExportKinds.Quits => "_Quits",
            _ => "_Other events, such as topics and modes",
        }, last.Kinds.HasFlag(k.Kind))))];
        _hidesNicks = what.AddCheck("Write _nick1, nick2 and so on in place of the nicks", last.HidesNicks);
        _hidesAddresses = what.AddCheck("Leave out w_here people connect from", last.HidesAddresses);

        var look = new Form();
        _format = look.AddChoice("_Kind of file", ExportTitles.Formats, (int)last.Format);
        var now = app.Clock.GetUtcNow();
        var isListed = ExportChoice.Times.Contains(last.Time);
        _time = look.AddChoice("_Time before each line", [.. ExportChoice.Times.Select(t => ExportTitles.OfTime(t, now)), "A format of your own"], isListed ? ExportChoice.Times.IndexOf(last.Time) : ExportChoice.Times.Length);
        _own = look.AddText("Time _format, such as yyyy-MM-dd HH:mm", isListed ? LogStyle.UsualTime : last.Time);
        _isUtc = look.AddCheck("Times in _UTC", last.IsUtc);
        _keepsFormatting = look.AddCheck("Keep colors, _bold and the like", last.KeepsFormatting);
        _hasHeader = look.AddCheck("_Start with what it is from", last.HasHeader);
        _marksDays = look.AddCheck("A line where a new _day starts", last.MarksDays);

        var place = new Form();
        _files = place.AddChoice("F_iles", ExportTitles.Files, (int)last.Files);
        _isZip = place.AddCheck("Put everything in one _zip file", last.IsZip);
        _password = place.AddPassword("Pass_word for the zip file (blank for none)", null);
        place.AddNote("With a password, the zip file is encrypted. The names of the files in it can still be seen, and not every program can open it. 7-Zip can.");

        _pages.Add("What to export", what);
        _pages.Add("What it looks like", look);
        _pages.Add("Files", place);
        _export = MakeButton("_Export…", () => _ = ExportAsync(), isDefault: true);
        _cancel = MakeButton("Cancel", Cancel, isCancel: true);
        Fill(_pages, _export, _cancel);
        _range.SelectionChanged += (_, _) => ShowFields();
        _time.SelectionChanged += (_, _) => ShowFields();
        _isZip.Checked += (_, _) => ShowFields();
        _isZip.Unchecked += (_, _) => ShowFields();
        _hidesNicks.Checked += (_, _) => ShowFields();
        _hidesNicks.Unchecked += (_, _) => ShowFields();
        ShowFields();
        Loaded += (_, _) => _range.Focus();
        Closing += (_, e) => e.Cancel = _running is not null;
    }

    private void ShowFields()
    {
        var isBetween = _range.SelectedIndex == (int)ExportRange.Between;
        Form.Show(_from, isBetween);
        Form.Show(_to, isBetween);
        Form.Show(_own, _time.SelectedIndex == ExportChoice.Times.Length);
        Form.Show(_password, _isZip.IsChecked == true);

        // Without nicks there are no addresses either.
        _hidesAddresses.IsEnabled = _hidesNicks.IsChecked != true;
    }

    /// <summary>What was chosen, or what is wrong and where.</summary>
    internal (ExportChoice Choice, string? Problem, Control? Where) Read()
    {
        var kinds = _kinds.Where(k => k.Box.IsChecked == true).Aggregate(ExportKinds.None, (all, k) => all | k.Kind);
        var time = _time.SelectedIndex < ExportChoice.Times.Length ? ExportChoice.Times[_time.SelectedIndex] : _own.Text.Trim();
        var choice = new ExportChoice
        {
            Kinds = kinds,
            HidesNicks = _hidesNicks.IsChecked == true,
            HidesAddresses = _hidesAddresses.IsChecked == true || _hidesNicks.IsChecked == true,
            Format = (ExportFormat)_format.SelectedIndex,
            Time = time,
            IsUtc = _isUtc.IsChecked == true,
            KeepsFormatting = _keepsFormatting.IsChecked == true,
            HasHeader = _hasHeader.IsChecked == true,
            MarksDays = _marksDays.IsChecked == true,
            Files = (ExportFiles)_files.SelectedIndex,
            IsZip = _isZip.IsChecked == true,
            Password = _isZip.IsChecked == true ? _password.Password : "",
        };
        if (kinds == ExportKinds.None)
        {
            return (choice, "Choose at least one kind of line.", _kinds[0].Box);
        }

        if (ExportChoice.WhyNotTime(time) is { } wrong)
        {
            return (choice, wrong.TrimEnd('.') + ".", _own);
        }

        var (ranged, problem, isEnd) = choice.In((ExportRange)_range.SelectedIndex, _from.Text, _to.Text, _app.Clock.GetUtcNow());
        return (ranged, problem, isEnd ? _to : _from);
    }

    private async Task ExportAsync()
    {
        if (_running is not null)
        {
            return;
        }

        var (choice, problem, where) = Read();
        if (problem is not null)
        {
            _pages.Select(where == _own ? 1 : 0);
            Refuse(problem, where!);
            return;
        }

        if (AskForPlace(choice) is not { } path)
        {
            return;
        }

        _app.LastExport = choice;
        using var running = new CancellationTokenSource();
        _running = running;
        BeginExport(button => button.Focus());
        _app.Announcer.Answer("Exporting. Cancel stops it");
        ExportResult result;
        try
        {
            result = await _app.ExportAsync(_which, path, choice, stop: running.Token);
        }
        finally
        {
            _running = null;
            _export.IsEnabled = _pages.IsEnabled = true;
        }

        if (result.Problem is null)
        {
            _app.Announcer.Answer($"{Wording.Count(result.Lines, "line", "lines")} exported");
            Close();
            return;
        }

        var written = result.Files > 0 ? $" {Wording.Count(result.Lines, "line", "lines")} in {Wording.Count(result.Files, "file", "files")} were written." : "";
        MessageBox.Show(this, result.Problem.TrimEnd('.') + "." + written, Title, MessageBoxButton.OK, MessageBoxImage.Warning);
        _export.Focus();
    }

    internal void BeginExport(Action<Button> focus)
    {
        focus(_cancel);
        _export.IsEnabled = _pages.IsEnabled = false;
    }

    private void Cancel()
    {
        if (_running is { } running)
        {
            running.Cancel();
        }
        else
        {
            Close();
        }
    }

    /// <summary>A file when it is one, or else a folder. Null when the user changed their mind.</summary>
    private string? AskForPlace(ExportChoice choice)
    {
        var usual = _app.ExportPath(_which, choice);
        if (!choice.MakesZip && (_which.Count > 1 || choice.Files != ExportFiles.One))
        {
            // Many files go in a folder of their own, so that they aren't among others.
            var folder = new Microsoft.Win32.OpenFolderDialog { Title = "Where to put the folder with the files" };
            return folder.ShowDialog(this) == true ? Path.Combine(folder.FolderName, Path.GetFileName(usual)) : null;
        }

        var ending = Path.GetExtension(usual);
        var picker = new Microsoft.Win32.SaveFileDialog { Title = $"Export history of {_name}", FileName = Path.GetFileName(usual), DefaultExt = ending, Filter = $"{ending[1..].ToUpperInvariant()} files|*{ending}|All files|*.*" };
        return picker.ShowDialog(this) == true ? picker.FileName : null;
    }
}
