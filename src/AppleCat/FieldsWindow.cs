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

/// <summary>Something for the user to fill in: a text, a password, several lines, or something that is on or off.</summary>
internal sealed record Field(string Label, string Value = "", FieldKind Kind = FieldKind.Text)
{
    public InputScopeNameValue? Purpose { get; init; }

    /// <summary>What is wrong with what was typed, or null.</summary>
    public Func<string, string?>? WhyNot { get; init; }

    /// <summary>What there is to choose from, for a choice. Its value is the number of the one chosen.</summary>
    public string[] Choices { get; init; } = [];

    /// <summary>For something that can't be left empty.</summary>
    public static string? Needed(string text) => text.Length == 0 ? "This can't be empty" : null;

    /// <summary>For one word, which can't be left empty either.</summary>
    public static string? Word(string text) => text.Length == 0 || text.Any(char.IsWhiteSpace) ? "Type one word, without spaces" : null;
}

internal enum FieldKind
{
    Text,
    Password,
    Lines,
    Check,
    Choice,
}

/// <summary>Asks for a few things at once.</summary>
internal sealed class FieldsWindow : Dialog
{
    private readonly List<(Field Field, Control Control)> _all = [];

    internal FieldsWindow(Window owner, string title, string? note, params Field[] fields)
        : base(owner, title)
    {
        var form = new Form();
        if (note is not null)
        {
            form.AddNote(note);
        }

        foreach (var field in fields)
        {
            _all.Add((field, field.Kind switch
            {
                FieldKind.Password => form.AddPassword(field.Label, field.Value),
                FieldKind.Check => form.AddCheck(field.Label, field.Value == "on"),
                FieldKind.Choice => form.AddChoice(field.Label, field.Choices, int.Parse(field.Value, System.Globalization.CultureInfo.InvariantCulture)),
                _ => form.AddText(field.Label, field.Value, field.Kind == FieldKind.Lines, field.Purpose),
            }));
        }

        Fill(form, MakeButton("OK", Accept, isDefault: true), MakeButton("Cancel", () => { }, isCancel: true));
        Loaded += (_, _) => _all[0].Control.Focus();
    }

    private static string Read(Control control) => control switch
    {
        PasswordBox password => password.Password,
        CheckBox check => check.IsChecked == true ? "on" : "off",
        ComboBox choice => $"{Math.Max(0, choice.SelectedIndex)}",
        _ => ((TextBox)control).Text.Trim(),
    };

    private void Accept()
    {
        foreach (var (field, control) in _all)
        {
            if (field.WhyNot?.Invoke(Read(control)) is { } problem)
            {
                Refuse(problem + ".", control);
                return;
            }
        }

        DialogResult = true;
    }

    /// <summary>What was filled in, in order, or null when it was cancelled. What is on or off is "on" or "off".</summary>
    public static string[]? For(Window owner, string title, string? note, params Field[] fields)
    {
        var window = new FieldsWindow(owner, title, note, fields);
        return window.ShowDialog() == true ? [.. window._all.Select(a => Read(a.Control))] : null;
    }
}
