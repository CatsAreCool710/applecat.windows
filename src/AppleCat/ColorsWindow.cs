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

/// <summary>
/// The colors of messages, of windows and of what people color, by name or number, or picked from
/// Windows' own dialog, with an example of what they look like together.
/// </summary>
internal sealed class ColorsWindow : Dialog
{
    /// <summary>What is shown. All goes by it, so that a color comes from the theme when the user has none.</summary>
    private readonly Preferences _now;
    private readonly Dictionary<string, string> _texts;
    private readonly ComboBox _group;
    private readonly RowList _list = new("Colors", () => new ColorRow()) { Empty = "Nothing found", Height = 200 };
    private readonly TextBox _text;
    private readonly TextBox _about;
    private readonly ThemeExample _example = new();
    private readonly Action<string>? _say;
    private bool _isFilling;

    /// <param name="preferences">Those with the colors there are. They are left as they are.</param>
    /// <param name="say">Tells of changes that focus isn't on.</param>
    /// <param name="save">Keeps the colors as a theme, given the preferences that have them. Without it there is no button for that.</param>
    /// <param name="title">What the window is called, when these are the colors of a theme.</param>
    public ColorsWindow(Window? owner, Preferences preferences, Action<string>? say = null, Action<Window, Preferences>? save = null, string? title = null)
        : base(owner, title ?? "Color manager")
    {
        _say = say;
        _now = new Settings { Preferences = preferences }.Copy().Preferences;
        _texts = _now.Colors;
        var form = new Form();
        form.Children.Add(_example);
        _group = form.AddChoice("_Show", [.. Groups.Select(g => g.Name)], 0);
        _group.SelectionChanged += (_, _) => List();
        form.Add("_Colors", _list);
        _text = form.AddText("Color _name or number, such as orange or #FF8800 (blank for default)", "");
        var buttons = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
        buttons.Children.Add(MakeButton("C_hoose…", Choose));
        buttons.Children.Add(MakeButton("_Lighter", () => Mix(Rgb.White)));
        buttons.Children.Add(MakeButton("_Darker", () => Mix(Rgb.Black)));
        buttons.Children.Add(MakeButton("_Reset to default", () =>
        {
            if (_text.Text.Length == 0)
            {
                TakeColor();
            }
            else
            {
                _text.Text = "";
            }

            _say?.Invoke(Selected?.ToString() ?? "");
        }));
        buttons.Children.Add(MakeButton("Reset _all", () =>
        {
            _texts.Clear();
            _now.FollowsSystemAccent = false;
            Fill();
            _list.Redraw();
            ShowNow();
            _say?.Invoke(ChatColors.WhichAreAll(_now));
        }));
        if (save is not null)
        {
            buttons.Children.Add(MakeButton("Save as a _theme…", () =>
            {
                if (Checked() is not null)
                {
                    save(this, _now);
                }
            }));
        }

        form.Children.Add(buttons);
        _about = form.AddText("The selected color, in _words", "");
        (_about.IsReadOnly, _about.TextWrapping, _about.MaxWidth, _about.HorizontalAlignment) = (true, TextWrapping.Wrap, 480, HorizontalAlignment.Left);
        List();
        _list.SelectionChanged += (_, _) =>
        {
            Fill();
            ShowNow();
        };
        _text.TextChanged += (_, _) => TakeColor();
        void TakeColor()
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

                // Resetting the accent color gives the theme's, whatever it was before.
                _now.FollowsSystemAccent &= entry.Color.Name != "accent";
                _list.Redraw();
                ShowNow();
            }
        }

        Fill(form, MakeButton("OK", Accept, isDefault: true), MakeButton("Cancel", () => { }, isCancel: true));
        Loaded += (_, _) => _list.FocusRow();
        Fill();
        ShowNow();
    }

    /// <summary>What was chosen, once it was closed with OK.</summary>
    public Dictionary<string, string> Colors { get; private set; } = [];

    /// <summary>Whether the accent color still is that of Windows.</summary>
    public bool FollowsSystemAccent => _now.FollowsSystemAccent;

    /// <summary>What the selected color looks like, in words, beside the example of all of them.</summary>
    private void ShowNow()
    {
        _example.Show(_now);
        _about.Text = Selected is not { } entry ? "" : $"{entry.Color.Label}: {ColorWords.Of(entry.Now)}, {ChatColors.Write(entry.Now)}"
            + (ChatColors.All.Contains(entry.Color) || entry.Color.Name == "window_text" ? $". It stands out {ColorWords.Contrast(entry.Now, WindowColors.Of(_now, Theme.IsWindowsDark()).Back)} from the background"
                + (ReadableColors.Contrast(entry.Now, WindowColors.Of(_now, Theme.IsWindowsDark()).Back) < ReadableColors.Enough ? ", which is too little to read, so AppleCat shows it lighter or darker" : "") : "");
    }

    /// <summary>Brings the selected color a step nearer to white or black.</summary>
    private void Mix(Rgb towards)
    {
        if (Selected is { } entry)
        {
            _text.Text = ChatColors.Write(ReadableColors.Mix(entry.Now, towards, 0.12));
            _say?.Invoke($"{ColorWords.Of(entry.Now)}, {_text.Text}");
        }
    }

    private static readonly (string Name, IReadOnlyList<ChatColor> Colors)[] Groups =
    [
        ("All", ChatColors.Every),
        ("Messages", ChatColors.All),
        ("Windows", ChatColors.Window),
        ("Colors in messages", ChatColors.Numbered),
    ];

    private Entry? Selected => _list.SelectedItem as Entry;

    /// <summary>Shows those of one group, and stays at the same color when it is among them.</summary>
    private void List()
    {
        var at = Selected?.Color.Name;
        var entries = Groups[Math.Max(0, _group.SelectedIndex)].Colors.Select(c => new Entry(c, _now)).ToList();
        _list.ItemsSource = entries;
        _list.SelectedIndex = Math.Max(0, entries.FindIndex(e => e.Color.Name == at));
    }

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

        if (ColorPicker.Ask(new System.Windows.Interop.WindowInteropHelper(this).Handle, new Rgb(entry.Now.R, entry.Now.G, entry.Now.B)) is { } chosen)
        {
            _text.Text = ChatColors.Write(chosen);
            _say?.Invoke($"{entry.Color.Label}, {ColorWords.Of(chosen)}, {_text.Text}");
        }
    }

    private void Accept()
    {
        if (Checked() is { } colors)
        {
            Colors = colors;
            DialogResult = true;
        }
    }

    /// <summary>All that was typed, or null when something isn't a color, which is said and selected.</summary>
    private Dictionary<string, string>? Checked()
    {
        var chosen = new Preferences();
        foreach (var (name, text) in _texts)
        {
            if (ChatColors.Set(chosen, name, text) is { } problem)
            {
                // It can be in a group that isn't shown.
                _group.SelectedIndex = 0;
                _list.SelectedItem = _list.Items.Cast<Entry>().FirstOrDefault(e => e.Color.Name == name);
                MessageBox.Show(this, problem + ".", Title, MessageBoxButton.OK, MessageBoxImage.Warning);
                _text.Focus();
                _text.SelectAll();
                return null;
            }
        }

        return chosen.Colors;
    }

    /// <summary>A small field of a color, for a row that tells its name too.</summary>
    internal static Border Swatch(Rgb color)
    {
        var brush = new SolidColorBrush(Readable.From(color));
        brush.Freeze();
        var swatch = new Border { Width = 28, Height = 16, Background = brush, BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 8, 0) };
        swatch.SetResourceReference(Border.BorderBrushProperty, Theme.Line);
        return swatch;
    }

    private sealed record Entry(ChatColor Color, Preferences Preferences)
    {
        /// <summary>The color in use, on the background there is now.</summary>
        public Rgb Now => Theme.NowOf(Color, Preferences);

        public override string ToString() => Color.Label + ": " + (Preferences.Colors.TryGetValue(Color.Name, out var text) ? ChatColors.Parse(text) is null ? "not a color" : $"{text}, {ColorWords.Of(Now)}"
            : Color.Name == "accent" && Preferences.FollowsSystemAccent ? $"that of Windows, {ColorWords.Of(Now)}"
            : Preferences.ColorTheme?.Colors.ContainsKey(Color.Name) == true ? $"{ColorWords.Of(Now)}, from the color theme" : $"{ColorWords.Of(Now)}, default");
    }

    private sealed class ColorRow : Row
    {
        protected override UIElement Draw(object item) =>
            new StackPanel { Orientation = Orientation.Horizontal, Children = { Swatch(((Entry)item).Now), new TextBlock { Text = item.ToString() } } };
    }
}
