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
using System.Windows.Documents;
using System.Windows.Media;
using AppleCat.Core;
using AppleCat.Irc.Text;

namespace AppleCat;

/// <summary>A color for what is written, and one for what is behind it: one of the 99 that all have, or any other.</summary>
internal sealed class TextColorWindow : Dialog
{
    /// <summary>What was chosen last is where the next one starts.</summary>
    private static (int Text, int Back) _last;

    /// <summary>The user's own, but with colors, as the sample is about them.</summary>
    private readonly Preferences _sampled;
    private readonly RowList _text;
    private readonly ComboBox _back;
    private readonly TextBlock _sample = new() { Padding = new Thickness(6, 2, 6, 2), HorizontalAlignment = HorizontalAlignment.Left };

    internal TextColorWindow(Window? owner, Preferences preferences)
        : base(owner, "Color")
    {
        _sampled = new Settings { Preferences = preferences }.Copy().Preferences;
        _sampled.ShowsColors = true;
        var form = new Form();
        _text = form.Add("_Text color", new RowList("Text color", () => new ColorRow(preferences)) { Height = 300, ItemsSource = Enumerable.Range(0, ColorNames.All.Length).Select(i => new Numbered(i)).ToList() });
        _back = form.AddChoice("_Background", ColorNames.All.Prepend("None"), _last.Back);
        form.Children.Add(_sample);
        var other = MakeButton("E_xact color…", () =>
        {
            var now = ChatColors.Of(preferences, TextColor.Numbered(Math.Max(0, _text.SelectedIndex)));
            if (ColorPicker.Ask(new System.Windows.Interop.WindowInteropHelper(this).Handle, now) is { } exact)
            {
                Rgb? back = _back.SelectedIndex > 0 ? ReadableColors.From(TextColor.Numbered(_back.SelectedIndex - 1)) : null;
                (Code, Value, Said) = ('\u0004', ColorNames.Code(exact, back), ChatColors.Write(exact) + Behind);
                DialogResult = true;
            }
        });
        other.HorizontalAlignment = HorizontalAlignment.Left;
        other.Margin = new Thickness(0, 8, 0, 0);
        form.Children.Add(other);
        _text.SelectionChanged += (_, _) => ShowSample();
        _back.SelectionChanged += (_, _) => ShowSample();
        _text.Chosen += _ => Accept();
        Fill(form, MakeButton("OK", Accept, isDefault: true), MakeButton("Cancel", () => { }, isCancel: true));
        _text.SelectedIndex = _last.Text;
        ShowSample();
        Loaded += (_, _) => _text.FocusRow();
    }

    /// <summary>The character that begins the color.</summary>
    public char Code { get; private set; }

    /// <summary>What comes after it.</summary>
    public string Value { get; private set; } = "";

    /// <summary>The color in words.</summary>
    public string Said { get; private set; } = "";

    private string Behind => _back.SelectedIndex > 0 ? " on " + ColorNames.All[_back.SelectedIndex - 1].ToLowerInvariant() : "";

    private void Accept()
    {
        var text = Math.Max(0, _text.SelectedIndex);
        _last = (text, Math.Max(0, _back.SelectedIndex));
        (Code, Value, Said) = ('\u0003', ColorNames.Code(text, _last.Back > 0 ? _last.Back - 1 : null), ColorNames.All[text] + Behind);
        DialogResult = true;
    }

    private void ShowSample()
    {
        var run = new Run("What it looks like");
        var style = new TextStyle { Foreground = TextColor.Numbered(Math.Max(0, _text.SelectedIndex)), Background = _back.SelectedIndex > 0 ? TextColor.Numbered(_back.SelectedIndex - 1) : null };
        MessageRow.Dress(run, style, _sampled);
        _sample.Inlines.Clear();
        _sample.Inlines.Add(run);
    }

    private sealed record Numbered(int Number)
    {
        public override string ToString() => $"{ColorNames.All[Number]}, {Number}";
    }

    private sealed class ColorRow(Preferences preferences) : Row
    {
        protected override UIElement Draw(object item)
        {
            var its = Readable.From(ChatColors.Of(preferences, TextColor.Numbered(((Numbered)item).Number)));
            var brush = new SolidColorBrush(its);
            brush.Freeze();
            var swatch = new Border { Width = 28, Height = 16, Background = brush, BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 8, 0) };
            swatch.SetResourceReference(Border.BorderBrushProperty, Theme.Line);
            return new StackPanel { Orientation = Orientation.Horizontal, Children = { swatch, new TextBlock { Text = item.ToString() } } };
        }
    }
}
