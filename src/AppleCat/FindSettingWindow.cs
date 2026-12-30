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
using System.Windows.Threading;

namespace AppleCat;

/// <summary>Finds a setting by what it is called, wherever it is.</summary>
internal sealed class FindSettingWindow : Dialog
{
    private readonly TextBox _text;
    private readonly RowList _list = new("Settings") { Empty = "Nothing found", Height = 260, MinWidth = 520 };
    private readonly Button _go;
    private readonly Func<bool> _makeNext;
    private readonly Func<IReadOnlyList<FoundField>> _read;
    private readonly DispatcherTimer _collecting;
    private IReadOnlyList<FoundField>? _all;

    internal FindSettingWindow(Window? owner, IReadOnlyList<FoundField> all, Action<string>? say = null)
        : this(owner, static () => false, () => all, say) => Complete();

    /// <param name="makeNext">Makes one more page that has fields, if any is left.</param>
    /// <param name="read">All fields, when all pages are there.</param>
    internal FindSettingWindow(Window? owner, Func<bool> makeNext, Func<IReadOnlyList<FoundField>> read, Action<string>? say)
        : base(owner, "Find a setting")
    {
        (_makeNext, _read) = (makeNext, read);
        var form = new Form();
        _text = form.AddText("_Find", "");
        form.Add("_Settings", _list);
        _go = MakeButton("_Go to setting", () => DialogResult = true, isDefault: true);
        Fill(form, _go, MakeButton("Cancel", () => { }, isCancel: true));

        _text.TextChanged += (_, _) => Refresh();
        WhenTypingPauses(_text, () =>
        {
            Complete();
            say?.Invoke(_list.Items.Count == 0 ? "Nothing found" : $"{_list.SelectedItem}{(_list.Items.Count > 1 ? $", and {_list.Items.Count - 1} more" : "")}");
        });
        _text.PreviewKeyDown += (_, e) =>
        {
            if (e.Key is Key.Down or Key.Enter)
            {
                Complete();
            }

            if (e.Key == Key.Down && _list.Items.Count > 0)
            {
                e.Handled = true;
                _list.FocusRow();
            }
        };
        _list.Chosen += _ => DialogResult = true;
        Refresh();

        // Pages take a while to make. That goes on in small steps, with pauses in which a screen reader gets its answers.
        _collecting = new DispatcherTimer(DispatcherPriority.ApplicationIdle) { Interval = TimeSpan.FromMilliseconds(500) };
        _collecting.Tick += (_, _) =>
        {
            _collecting.Interval = TimeSpan.FromMilliseconds(20);
            if (!_makeNext())
            {
                Complete();
            }
        };
        Loaded += (_, _) =>
        {
            _text.Focus();
            _collecting.IsEnabled = _all is null;
        };
        Closed += (_, _) => _collecting.Stop();
    }

    /// <summary>Whether everything is in the list.</summary>
    internal bool IsComplete => _all is not null;

    /// <summary>Makes what is left at once, before anything is told or chosen.</summary>
    internal void Complete()
    {
        if (_all is not null)
        {
            return;
        }

        _collecting.Stop();
        while (_makeNext())
        {
        }

        _all = _read();
        Refresh();
    }

    /// <summary>Those that have every word that was typed. The ones whose own name has them all come first.</summary>
    internal static IEnumerable<FoundField> Matching(IEnumerable<FoundField> all, string text) => Matching(all, text, f => f.Name, f => f.Place);

    /// <inheritdoc cref="Matching(IEnumerable{FoundField}, string)"/>
    internal static IEnumerable<T> Matching<T>(IEnumerable<T> all, string text, Func<T, string> name, Func<T, string> place)
    {
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        bool HasAll(string where) => words.All(w => where.Contains(w, StringComparison.CurrentCultureIgnoreCase));
        return all.Where(f => HasAll($"{name(f)} {place(f)}")).OrderByDescending(f => HasAll(name(f)));
    }

    private void Refresh()
    {
        _list.ItemsSource = Matching(_all ?? [], _text.Text).ToList();
        _list.SelectedIndex = _list.Items.Count > 0 ? 0 : -1;
        _go.IsEnabled = _list.Items.Count > 0;
    }

    public static FoundField? For(Window owner, Func<bool> makeNext, Func<IReadOnlyList<FoundField>> read, Action<string> say)
    {
        var window = new FindSettingWindow(owner, makeNext, read, say);
        return window.ShowDialog() == true ? window._list.SelectedItem as FoundField : null;
    }
}

/// <summary>A field on one of the pages, and what its page is called.</summary>
internal sealed record FoundField(string Name, string Place, Control Field)
{
    public override string ToString() => $"{Name}, in {Place}";
}
