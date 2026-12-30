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

/// <summary>Finds an emoji by its name. Those that were used last come first.</summary>
internal sealed class EmojiWindow : Dialog
{
    private const int MostRecent = 30;
    private static readonly List<string> _recent = [];

    private readonly SkinTone _tone;
    private readonly TextBox _find;
    private readonly RowList _list;

    internal EmojiWindow(Window? owner, string title, SkinTone tone, Action<string>? say = null)
        : base(owner, title)
    {
        _tone = tone;
        var form = new Form();
        _find = form.AddText("_Find", "");
        _list = form.Add("_Emoji", new RowList("Emoji", () => new EmojiRow()) { Empty = "Nothing found", Height = 320, MinWidth = 420 });
        _find.TextChanged += (_, _) => Refresh();
        _find.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Down && _list.Items.Count > 0)
            {
                e.Handled = true;
                _list.FocusRow();
            }
        };
        WhenTypingPauses(_find, () => say?.Invoke(_list.Items.Count == 0 ? "Nothing found" : $"{_list.SelectedItem}{(_list.Items.Count > 1 ? $", and {_list.Items.Count - 1} more" : "")}"));
        _list.Chosen += _ => Accept();
        Fill(form, MakeButton("OK", Accept, isDefault: true), MakeButton("Cancel", () => { }, isCancel: true));
        Refresh();
        Loaded += (_, _) => _find.Focus();
    }

    /// <summary>What was picked, with the user's skin tone, or null when it was cancelled.</summary>
    public static string? For(Window owner, string title, Preferences preferences, Action<string> say)
    {
        var window = new EmojiWindow(owner, title, preferences.SkinTone, say);
        return window.ShowDialog() == true ? window.Picked : null;
    }

    internal string? Picked { get; private set; }

    internal RowList Found => _list;

    internal void Find(string text) => _find.Text = text;

    private void Refresh()
    {
        var typed = _find.Text.Trim().Trim(':');
        IEnumerable<Emoji> found = typed.Length > 0 ? Emoji.Find(typed)
            : [.. _recent.Select(r => Emoji.All.FirstOrDefault(e => e.Text == r)).OfType<Emoji>(), .. Emoji.All.Where(e => !_recent.Contains(e.Text))];

        // An emoji that was typed or pasted itself is taken as it is.
        _list.ItemsSource = found.Select(e => new Choice(e.Text, SkinTones.Apply(e.Text, _tone), e.Name)).ToList() is { Count: > 0 } all ? all
            : typed.Length > 0 && !typed.Any(char.IsAsciiLetterOrDigit) ? new List<Choice> { new(typed, typed, "as you typed it") } : [];
        _list.SelectedIndex = _list.Items.Count > 0 ? 0 : -1;
    }

    private void Accept()
    {
        if (_list.SelectedItem is not Choice choice)
        {
            _find.Focus();
            return;
        }

        _recent.Remove(choice.Plain);
        _recent.Insert(0, choice.Plain);
        if (_recent.Count > MostRecent)
        {
            _recent.RemoveAt(MostRecent);
        }

        Picked = choice.Text;
        DialogResult = true;
    }

    /// <summary>The name alone is read, since screen readers have names of their own for the picture.</summary>
    private sealed record Choice(string Plain, string Text, string Name)
    {
        public override string ToString() => Name;
    }

    private sealed class EmojiRow : Row
    {
        protected override UIElement Draw(object item)
        {
            var choice = (Choice)item;
            return new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Children =
                {
                    new EmojiBlock { Shown = choice.Text, FontSize = FontSize * 1.5, FontFamily = new("Segoe UI Emoji"), Width = FontSize * 3, VerticalAlignment = VerticalAlignment.Center },
                    new TextBlock { Text = choice.Name, VerticalAlignment = VerticalAlignment.Center },
                },
            };
        }
    }
}
