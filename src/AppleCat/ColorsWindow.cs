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
using System.Windows.Media;
using AppleCat.Core;

namespace AppleCat;

/// <summary>The colors of each part of chat, by name or number, or picked from Windows' own dialog.</summary>
internal sealed class ColorsWindow : Dialog
{
    private readonly Dictionary<string, string> _texts;
    private readonly RowList _list = new("Colors", () => new ColorRow()) { Height = 300 };
    private readonly TextBox _text;
    private bool _isFilling;

    public ColorsWindow(Window? owner, IReadOnlyDictionary<string, string> colors)
        : base(owner, "Message colors")
    {
        _texts = new(colors);
        foreach (var color in ChatColors.All)
        {
            _list.Items.Add(new Entry(color, _texts));
        }

        var form = new Form();
        form.Add("_Colors", _list);
        _text = form.AddText("Color _name or number, such as orange or #FF8800 (blank for default)", "");
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
        buttons.Children.Add(MakeButton("C_hoose…", Choose));
        buttons.Children.Add(MakeButton("Reset to _default", () => _text.Text = ""));
        buttons.Children.Add(MakeButton("Reset _all", () =>
        {
            _texts.Clear();
            Fill();
            _list.Redraw();
        }));
        form.Children.Add(buttons);
        _list.SelectionChanged += (_, _) => Fill();
        _text.TextChanged += (_, _) =>
        {
            if (!_isFilling && Selected is { } entry)
            {
                if (_text.Text.Trim() is { Length: > 0 } typed)
                {
                    _texts[entry.Color.Name] = typed;
                }
                else
                {
                    _texts.Remove(entry.Color.Name);
                }

                _list.Redraw();
            }
        };
        Fill(form, MakeButton("OK", Accept, isDefault: true), MakeButton("Cancel", () => { }, isCancel: true));
        _list.SelectedIndex = 0;
        Loaded += (_, _) => _list.FocusRow();
    }

    /// <summary>What was chosen, once it was closed with OK.</summary>
    public Dictionary<string, string> Colors { get; private set; } = [];

    private Entry? Selected => _list.SelectedItem as Entry;

    private void Fill()
    {
        _isFilling = true;
        _text.Text = Selected is { } entry ? _texts.GetValueOrDefault(entry.Color.Name, "") : "";
        _isFilling = false;
    }

    private void Choose()
    {
        if (Selected is not { } entry)
        {
            return;
        }

        var now = entry.Now;
        using var dialog = new System.Windows.Forms.ColorDialog { FullOpen = true, Color = System.Drawing.Color.FromArgb(now.R, now.G, now.B) };
        if (dialog.ShowDialog(new Handle(new System.Windows.Interop.WindowInteropHelper(this).Handle)) == System.Windows.Forms.DialogResult.OK)
        {
            _text.Text = ChatColors.Write(new Rgb(dialog.Color.R, dialog.Color.G, dialog.Color.B));
        }
    }

    private void Accept()
    {
        var chosen = new Preferences();
        foreach (var (name, text) in _texts)
        {
            if (ChatColors.Set(chosen, name, text) is { } problem)
            {
                _list.SelectedItem = _list.Items.Cast<Entry>().FirstOrDefault(e => e.Color.Name == name);
                MessageBox.Show(this, problem + ".", Title, MessageBoxButton.OK, MessageBoxImage.Warning);
                _text.Focus();
                _text.SelectAll();
                return;
            }
        }

        Colors = chosen.Colors;
        DialogResult = true;
    }

    private sealed record Handle(IntPtr Value) : System.Windows.Forms.IWin32Window
    {
        IntPtr System.Windows.Forms.IWin32Window.Handle => Value;
    }

    private sealed record Entry(ChatColor Color, Dictionary<string, string> Texts)
    {
        /// <summary>The color in use, on the background there is now.</summary>
        public Rgb Now => ChatColors.Parse(Texts.GetValueOrDefault(Color.Name, "")) ?? Theme.DefaultOf(Color);

        public override string ToString() => $"{Color.Label}: {(Texts.TryGetValue(Color.Name, out var text) ? ChatColors.Parse(text) is null ? "not a color" : text : "default")}";
    }

    private sealed class ColorRow : Row
    {
        protected override UIElement Draw(object item)
        {
            var now = ((Entry)item).Now;
            var brush = new SolidColorBrush(Color.FromRgb(now.R, now.G, now.B));
            brush.Freeze();
            var swatch = new Border { Width = 28, Height = 16, Background = brush, BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 8, 0) };
            swatch.SetResourceReference(Border.BorderBrushProperty, Theme.Line);
            return new StackPanel { Orientation = Orientation.Horizontal, Children = { swatch, new TextBlock { Text = item.ToString() } } };
        }
    }
}
