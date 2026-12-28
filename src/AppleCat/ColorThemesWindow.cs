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

using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using AppleCat.Core;

namespace AppleCat;

/// <summary>The color themes there are: to use one, keep the colors of now as one, and give them to others.</summary>
internal sealed class ColorThemesWindow : Dialog
{
    private const string Files = "Color theme|*.json|All files|*.*";

    private readonly RowList _list = new("Color themes", () => new ThemeRow()) { Height = 220, MinWidth = 520 };
    private readonly ThemeExample _example = new();
    private readonly ObservableCollection<Entry> _all;
    private readonly string _folder;
    private readonly Preferences _now;
    private readonly string _author;
    private readonly bool _isSystemDark;
    private readonly Action<string>? _say;

    /// <param name="folder">That of the user's settings, where their own themes are kept.</param>
    /// <param name="preferences">Those with the colors there are. They are left as they are.</param>
    /// <param name="author">Who a theme that is saved is by.</param>
    /// <param name="say">Tells of changes that focus isn't on.</param>
    public ColorThemesWindow(Window? owner, string folder, Preferences preferences, string author = "", bool isSystemDark = false, Action<string>? say = null)
        : base(owner, "Color themes")
    {
        (_folder, _now, _author, _isSystemDark, _say) = (folder, preferences, author, isSystemDark, say);
        Chosen = preferences.ColorTheme;
        _all = [.. ColorThemes.List(folder).Select(t => new Entry(t, IsSame(t.Name, Chosen?.Name)))];
        _list.ItemsSource = _all;
        _list.SelectedItem = _all.FirstOrDefault(e => e.IsInUse) ?? _all.FirstOrDefault();
        _list.Chosen += _ => Use();
        _list.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Delete)
            {
                e.Handled = true;
                Remove();
            }
        };
        var remove = MakeButton("_Remove", Remove);
        void ShowRemove() => remove.IsEnabled = Selected is { } its && !ColorThemes.IsOurs(its.Name);
        _list.SelectionChanged += (_, _) => ShowRemove();
        ShowRemove();
        var form = new Form();
        form.Add("Color _themes", _list);
        var words = form.AddText("_What it looks like", "");
        (words.IsReadOnly, words.TextWrapping, words.MaxWidth, words.HorizontalAlignment) = (true, TextWrapping.Wrap, 520, HorizontalAlignment.Left);
        form.Children.Add(_example);
        void ShowSelected()
        {
            var look = LookOf(Selected);
            _example.Show(look);
            words.Text = ColorThemeExample.Words(look, _isSystemDark);
        }

        _list.SelectionChanged += (_, _) => ShowSelected();
        ShowSelected();
        form.Children.Add(new WrapPanel
        {
            Children = { MakeButton("_Use", Use), MakeButton("_Change colors…", Change), MakeButton("_Save current colors as…", Save), MakeButton("_Add from file…", Add), MakeButton("_Export…", Export), remove },
        });
        Fill(form, MakeButton("Close", Close, isCancel: true));
        Loaded += (_, _) => _list.FocusRow();
    }

    /// <summary>The theme to use, once it was closed. Null for the usual colors.</summary>
    public ColorTheme? Chosen { get; private set; }

    private ColorTheme? Selected => (_list.SelectedItem as Entry)?.Theme;

    private static bool IsSame(string name, string? other) => name.Equals(other, StringComparison.OrdinalIgnoreCase);

    /// <summary>The user's settings with this theme, and none of their own colors, which would hide some of its.</summary>
    private Preferences LookOf(ColorTheme? theme)
    {
        var look = new Settings { Preferences = _now }.Copy().Preferences;
        look.Colors.Clear();
        look.FollowsSystemAccent = false;
        look.ColorTheme = theme;
        return look;
    }

    /// <summary>Changes the colors of a theme of the user's, or makes a new one from one that comes with AppleCat.</summary>
    private void Change()
    {
        if (Selected is not { } theme)
        {
            return;
        }

        var look = LookOf(theme);
        var window = new ColorsWindow(this, look, _say, title: "Colors of " + theme.Name);
        if (window.ShowDialog() == true)
        {
            look.Colors = window.Colors;
            if (!ColorThemes.IsOurs(theme.Name))
            {
                Keep(look, theme.Name, theme.Author, theme.Description);
            }
            else if (AskName(this, "Save as a theme of your own", theme.Name + " 2") is { } name)
            {
                Keep(look, name, _author);
            }
        }
    }

    private string? AskName(Window owner, string title, string name = "") => AskName(owner, _all.Select(e => e.Theme.Name), title, name);

    private static string? AskName(Window owner, IEnumerable<string> there, string title, string name = "") =>
        AskWindow.For(owner, title, "_Name", name, ColorThemes.WhyNot)?.Trim() is { Length: > 0 } typed
            && (there.All(n => !IsSame(n, typed)) || MessageBox.Show(owner, $"There is a color theme {typed} already. Replace it?", title, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes)
            ? typed : null;

    /// <summary>Asks for a name and keeps the colors of some preferences as a theme. Null when it wasn't kept.</summary>
    public static ColorTheme? SaveAs(Window owner, string folder, Preferences look, string author, bool isSystemDark, Action<string>? say)
    {
        if (AskName(owner, ColorThemes.List(folder).Select(t => t.Name), "Save colors as a theme") is not { } name)
        {
            return null;
        }

        try
        {
            var theme = ColorThemes.Of(look, name, author, WindowColors.Of(look, isSystemDark).IsDark);
            ColorThemes.Save(folder, theme);
            say?.Invoke($"{name} saved");
            return theme;
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            MessageBox.Show(owner, e.Message, "Save colors as a theme", MessageBoxButton.OK, MessageBoxImage.Warning);
            return null;
        }
    }

    private void Keep(Preferences look, string name, string author, string description = "") => Try(() =>
    {
        var theme = ColorThemes.Of(look, name, author, WindowColors.Of(look, _isSystemDark).IsDark);
        theme.Description = description;
        ColorThemes.Save(_folder, theme);
        Put(theme);
        _say?.Invoke($"{name} saved");
    });

    private void Use()
    {
        if (Selected is { } theme)
        {
            Chosen = theme;
            Close();
        }
    }

    private void Save()
    {
        if (AskName(this, "Save colors as a theme") is { } name)
        {
            Keep(_now, name, _author);
        }
    }

    private void Add()
    {
        var picker = new Microsoft.Win32.OpenFileDialog { Title = "Add a color theme", Filter = Files };
        if (picker.ShowDialog(this) == true)
        {
            Try(() =>
            {
                var theme = ColorThemes.Add(_folder, picker.FileName);
                Put(theme);
                _say?.Invoke($"{theme.Name} added");
            });
        }
    }

    private void Export()
    {
        if (Selected is not { } theme)
        {
            return;
        }

        var picker = new Microsoft.Win32.SaveFileDialog { Title = "Export " + theme.Name, Filter = Files, FileName = string.Concat(theme.Name.Split(Path.GetInvalidFileNameChars())) + ".json" };
        if (picker.ShowDialog(this) == true)
        {
            Try(() =>
            {
                ColorThemes.Write(theme, picker.FileName);
                _say?.Invoke($"{theme.Name} exported");
            });
        }
    }

    private void Remove()
    {
        if (_list.SelectedItem is not Entry entry || ColorThemes.IsOurs(entry.Theme.Name) || !Agrees($"Remove the color theme {entry.Theme.Name}?", "Remove color theme"))
        {
            return;
        }

        Try(() =>
        {
            ColorThemes.Remove(_folder, entry.Theme.Name);
            var at = _all.IndexOf(entry);
            _all.Remove(entry);
            _list.SelectedIndex = Math.Min(at, _all.Count - 1);
            if (IsSame(entry.Theme.Name, Chosen?.Name))
            {
                Chosen = null;
            }

            _say?.Invoke($"{entry.Theme.Name} removed{(entry.IsInUse ? ". The usual colors" : "")}");

            // The button can't be used with what is selected now, so focus goes where it was used.
            _list.FocusRow();
        });
    }

    /// <summary>Puts a theme in the list, in the place of one with its name, and selects it.</summary>
    private void Put(ColorTheme theme)
    {
        var entry = new Entry(theme, IsSame(theme.Name, Chosen?.Name));
        if (entry.IsInUse)
        {
            // It is used as it is now.
            Chosen = theme;
        }

        var at = _all.ToList().FindIndex(e => IsSame(e.Theme.Name, theme.Name));
        if (at >= 0)
        {
            _all[at] = entry;
        }
        else
        {
            _all.Add(entry);
        }

        _list.SelectedItem = entry;
        _list.ScrollIntoView(entry);
    }

    private bool Agrees(string question, string title) =>
        MessageBox.Show(this, question, title, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;

    private void Try(Action change)
    {
        try
        {
            change();
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, e.Message, Title, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private sealed record Entry(ColorTheme Theme, bool IsInUse)
    {
        public override string ToString() => Theme.Spoken + (IsInUse ? ", in use" : "");
    }

    /// <summary>What it is called, after a piece of it: some text and its accent color on its background.</summary>
    private sealed class ThemeRow : Row
    {
        protected override UIElement Draw(object item)
        {
            var colors = WindowColors.Of(new Preferences { ColorTheme = ((Entry)item).Theme }, isSystemDark: false);
            var row = new DockPanel();
            row.Children.Add(Piece(colors));

            row.Children.Add(new TextBlock { Text = item.ToString(), TextWrapping = TextWrapping.Wrap });
            return row;
        }

        private static Border Piece(WindowColors colors)
        {
            static SolidColorBrush Brush(Rgb color)
            {
                var brush = new SolidColorBrush(Readable.From(color));
                brush.Freeze();
                return brush;
            }

            var accent = new Border { Width = 14, Height = 14, CornerRadius = new CornerRadius(7), Background = Brush(colors.Accent), Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            return new Border
            {
                Width = 76,
                Background = Brush(colors.Back),
                BorderBrush = Brush(colors.Line),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(8, 2, 8, 2),
                Margin = new Thickness(0, 1, 10, 1),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new StackPanel { Orientation = Orientation.Horizontal, Children = { new TextBlock { Text = "Text", Foreground = Brush(colors.Text) }, accent } },
            };
        }
    }
}
