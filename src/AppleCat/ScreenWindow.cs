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
using System.Windows.Input;
using AppleCat.Core;

namespace AppleCat;

/// <summary>Texts and buttons as a plugin or a script describes them, which can change while they are shown.</summary>
internal sealed class ScreenWindow : Dialog
{
    private readonly StackPanel _parts = new() { Margin = new Thickness(8) };
    private readonly Dictionary<string, PartView> _shown = [];

    public ScreenWindow(Window? owner, ScreenContent screen)
        : base(owner, screen.Title, canResize: true)
    {
        Screen = screen;
        ShowInTaskbar = true;
        Fill(new ScrollViewer { Content = _parts, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false }, MakeButton("Close", Close, isCancel: true));
        Size(520, 420);
        screen.Changed += Refresh;
        screen.Closing += Close;
        Closed += (_, _) =>
        {
            screen.Changed -= Refresh;
            screen.Closing -= Close;
            screen.WasClosed();
        };
        Refresh();
        Loaded += (_, _) => MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
    }

    public ScreenContent Screen { get; }

    /// <summary>Shows the parts as they are now. What stays keeps its place and focus.</summary>
    private void Refresh()
    {
        var hadFocus = _parts.IsKeyboardFocusWithin;
        foreach (var gone in _shown.Keys.Except(Screen.Parts.Select(p => p.Key)).ToList())
        {
            _parts.Children.Remove(_shown[gone]);
            _shown.Remove(gone);
        }

        for (var i = 0; i < Screen.Parts.Count; i++)
        {
            var part = Screen.Parts[i];
            if (!_shown.TryGetValue(part.Key, out var view))
            {
                _shown[part.Key] = view = new PartView(this);
            }

            if (_parts.Children.IndexOf(view) != i)
            {
                _parts.Children.Remove(view);
                _parts.Children.Insert(i, view);
            }

            view.Show(part);
        }

        if (hadFocus && !_parts.IsKeyboardFocusWithin)
        {
            // The button that was used is gone or off now, and focus with it.
            MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
        }
    }

    /// <summary>One part: a group with its heading as the name, so that it is read on the way to its buttons.</summary>
    private sealed class PartView : GroupBox
    {
        private readonly ScreenWindow _window;
        private readonly TextBox _text = new FieldText { IsReadOnly = true, TextWrapping = TextWrapping.Wrap, BorderThickness = default, Background = System.Windows.Media.Brushes.Transparent };
        private readonly WrapPanel _buttons = new() { Margin = new Thickness(0, 4, 0, 0) };
        private string[] _titles = [];

        public PartView(ScreenWindow window)
        {
            _window = window;
            BorderThickness = default;
            Margin = new Thickness(0, 0, 0, 8);
            Content = new StackPanel { Children = { _text, _buttons } };
        }

        public void Show(ScreenPart part)
        {
            Header = part.Heading.Length > 0 ? new GroupTitle { Text = part.Heading, FontSize = 16, FontWeight = FontWeights.SemiBold } : null;

            AutomationProperties.SetName(this, part.Heading);
            AutomationProperties.SetName(_text, part.Heading.Length > 0 ? part.Heading : _window.Title);
            if (_text.Text != part.Text)
            {
                _text.Text = part.Text;
            }

            _text.Visibility = part.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            var titles = part.Buttons.Select(b => b.Title).ToArray();
            if (!titles.SequenceEqual(_titles))
            {
                var focused = _buttons.Children.OfType<Button>().ToList().FindIndex(b => b.IsKeyboardFocused);
                _titles = titles;
                _buttons.Children.Clear();
                foreach (var title in titles)
                {
                    var at = _buttons.Children.Count;
                    var button = MakeButton(title, () => _window.Use(Current(at)));
                    button.Margin = new Thickness(0, 0, 8, 8);
                    _buttons.Children.Add(button);
                }

                if (focused >= 0 && focused < titles.Length)
                {
                    _buttons.Children[focused].Focus();
                }
            }

            _part = part;
            for (var i = 0; i < part.Buttons.Count; i++)
            {
                _buttons.Children[i].IsEnabled = part.Buttons[i].IsEnabled;
            }

            _buttons.Visibility = titles.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private ScreenPart? _part;

        private ScreenButton? Current(int at) => _part is { } part && at < part.Buttons.Count ? part.Buttons[at] : null;
    }

    private void Use(ScreenButton? button)
    {
        if (button is not null)
        {
            Screen.Use(button);
        }
    }
}
