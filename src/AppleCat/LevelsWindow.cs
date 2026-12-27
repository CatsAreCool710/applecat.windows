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

namespace AppleCat;

/// <summary>Asks for levels, as text or from a list with a check box for each.</summary>
internal sealed class LevelsWindow : Dialog
{
    /// <summary>A field for levels as text, with a button to choose them from a list.</summary>
    public static TextBox AddField(Window owner, Form form, string label, Levels value)
    {
        var text = form.AddText(label, LevelText.Write(value));
        var name = label.Replace("_", "", StringComparison.Ordinal);
        var choose = MakeButton("Choose…", () =>
        {
            var now = Levels.None;
            LevelText.Change(text.Text, ref now);
            if (For(owner, name, now) is { } levels)
            {
                text.Text = LevelText.Write(levels);
            }
        });
        AutomationProperties.SetName(choose, $"Choose {char.ToLowerInvariant(name[0])}{name[1..]}");
        choose.HorizontalAlignment = HorizontalAlignment.Left;
        choose.Margin = new Thickness(0, 0, 0, 8);
        form.Children.Add(choose);
        return text;
    }

    private readonly TextBox? _name;
    private readonly TextBox _text;
    private readonly RowList _list = new("Levels to choose") { Height = 300 };
    private Levels _levels;
    private bool _isFilling;

    internal LevelsWindow(Window owner, string title, Levels levels, bool asksName)
        : base(owner, title)
    {
        _levels = levels;
        var form = new Form();
        _name = asksName ? form.AddText("_Name", "") : null;
        _text = form.AddText("_Levels", LevelText.Write(levels));
        form.Add("L_evels to choose", _list);
        Fill(0);
        _list.Toggled += _ => Turn();
        _list.Chosen += _ => Turn();
        _text.TextChanged += (_, _) =>
        {
            var typed = Levels.None;
            if (!_isFilling && LevelText.Change(_text.Text, ref typed) is null)
            {
                _levels = typed;
                _isFilling = true;
                Fill(_list.SelectedIndex);
                _isFilling = false;
            }
        };
        Fill(form, MakeButton("OK", Accept, isDefault: true), MakeButton("Cancel", () => { }, isCancel: true));
        Loaded += (_, _) =>
        {
            var first = _name ?? _text;
            first.Focus();
            first.SelectAll();
        };
    }

    private void Fill(int at)
    {
        _list.ItemsSource = LevelText.Each.Select(l => new Entry(l, (_levels & l) != 0)).ToList();
        _list.SelectedIndex = Math.Max(0, at);
    }

    private void Turn()
    {
        if (_list.SelectedItem is Entry entry)
        {
            _levels = entry.IsOn ? _levels & ~entry.Level : _levels | entry.Level;
            _isFilling = true;
            _text.Text = LevelText.Write(_levels);
            _isFilling = false;
            Fill(_list.SelectedIndex);
            _list.FocusRow();
        }
    }

    private sealed record Entry(Levels Level, bool IsOn)
    {
        public override string ToString() => $"{LevelText.About(Level)} ({LevelText.Name(Level)}), {(IsOn ? "on" : "off")}";
    }

    /// <summary>The levels, or null when it was cancelled.</summary>
    public static Levels? For(Window owner, string title, Levels levels)
    {
        var window = new LevelsWindow(owner, title, levels, asksName: false);
        return window.ShowDialog() == true ? window._levels : null;
    }

    /// <summary>The name and levels of a new window, or null when it was cancelled.</summary>
    public static (string Name, Levels Levels)? ForNew(Window owner)
    {
        var window = new LevelsWindow(owner, "New window", Levels.None, asksName: true);
        return window.ShowDialog() == true ? (window._name!.Text.Trim(), window._levels) : null;
    }

    /// <summary>Says so when a word isn't a level, and goes back to it. True when all are.</summary>
    /// <summary>What is wrong with levels as they were typed, or null.</summary>
    public static string? WhyNot(string text)
    {
        var levels = Levels.None;
        return LevelText.Change(text, ref levels) is { } wrong ? $"There is no level {wrong}" : null;
    }

    public static bool Check(Window owner, TextBox text, out Levels levels)
    {
        levels = Levels.None;
        if (LevelText.Change(text.Text, ref levels) is not { } wrong)
        {
            return true;
        }

        MessageBox.Show(owner, $"There is no level {wrong}.", "Levels", MessageBoxButton.OK, MessageBoxImage.Warning);
        text.Focus();
        text.SelectAll();
        return false;
    }

    private void Accept()
    {
        if (_name is { } name && name.Text.Trim().Length == 0)
        {
            MessageBox.Show(this, "The window needs a name.", Title, MessageBoxButton.OK, MessageBoxImage.Warning);
            name.Focus();
        }
        else if (Check(this, _text, out _levels))
        {
            DialogResult = true;
        }
    }
}
