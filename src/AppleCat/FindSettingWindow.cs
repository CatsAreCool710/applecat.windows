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

namespace AppleCat;

/// <summary>Finds a setting by what it is called, wherever it is.</summary>
internal sealed class FindSettingWindow : Dialog
{
    private readonly TextBox _text;
    private readonly RowList _list = new("Settings") { Height = 260, MinWidth = 520 };
    private readonly Button _go;
    private readonly IReadOnlyList<FoundField> _all;

    internal FindSettingWindow(Window? owner, IReadOnlyList<FoundField> all, Action<string>? say = null)
        : base(owner, "Find a setting")
    {
        _all = all;
        var form = new Form();
        _text = form.AddText("_Find", "");
        form.Add("_Settings", _list);
        _go = MakeButton("_Go to setting", () => DialogResult = true, isDefault: true);
        Fill(form, _go, MakeButton("Cancel", () => { }, isCancel: true));

        // What was found is told once typing pauses, because the list isn't where focus is.
        var pause = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
        pause.Tick += (_, _) =>
        {
            pause.Stop();
            say?.Invoke(_list.Items.Count == 0 ? "Nothing found" : $"{_list.SelectedItem}{(_list.Items.Count > 1 ? $", and {_list.Items.Count - 1} more" : "")}");
        };
        Closed += (_, _) => pause.Stop();
        _text.TextChanged += (_, _) =>
        {
            Refresh();
            pause.Stop();
            pause.Start();
        };
        _text.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Down && _list.Items.Count > 0)
            {
                e.Handled = true;
                _list.FocusRow();
            }
        };
        _list.Chosen += _ => DialogResult = true;
        Refresh();
        Loaded += (_, _) => _text.Focus();
    }

    /// <summary>Those that have every word that was typed. The ones whose own name has them all come first.</summary>
    internal static IEnumerable<FoundField> Matching(IEnumerable<FoundField> all, string text)
    {
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        bool HasAll(string where) => words.All(w => where.Contains(w, StringComparison.CurrentCultureIgnoreCase));
        return all.Where(f => HasAll($"{f.Name} {f.Place}")).OrderByDescending(f => HasAll(f.Name));
    }

    private void Refresh()
    {
        _list.ItemsSource = Matching(_all, _text.Text).ToList();
        _list.SelectedIndex = _list.Items.Count > 0 ? 0 : -1;
        _go.IsEnabled = _list.Items.Count > 0;
    }

    public static FoundField? For(Window owner, IReadOnlyList<FoundField> all, Action<string> say)
    {
        var window = new FindSettingWindow(owner, all, say);
        return window.ShowDialog() == true ? window._list.SelectedItem as FoundField : null;
    }
}

/// <summary>A field on one of the pages, and what its page is called.</summary>
internal sealed record FoundField(string Name, string Place, Control Field)
{
    public override string ToString() => $"{Name}, in {Place}";
}
