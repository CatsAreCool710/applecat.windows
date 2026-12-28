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
using System.Windows.Documents;
using AppleCat.Core;
using AppleCat.Irc.Text;

namespace AppleCat;

/// <summary>What is around the message box: buttons for the mouse, and a line that shows how the message will look.</summary>
internal sealed partial class ChatWindow
{
    private readonly TextBlock _look = new() { TextWrapping = TextWrapping.Wrap, MaxHeight = 80 };
    private readonly Border _lookBar = new() { Margin = new Thickness(8, 2, 8, 0), Padding = new Thickness(6, 2, 6, 2), BorderThickness = new Thickness(1), Visibility = Visibility.Collapsed };
    private readonly StackPanel _formatBar = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 0, 4, 0) };

    /// <summary>For the tests.</summary>
    internal (WriteBox Box, Border Look, StackPanel Buttons) Writing => (_box, _lookBar, _formatBar);

    private void MakeWritingBars()
    {
        AutomationProperties.SetName(_lookBar, "Preview");
        _lookBar.SetResourceReference(Border.BackgroundProperty, Theme.Shade);
        _lookBar.SetResourceReference(Border.BorderBrushProperty, Theme.Line);
        _lookBar.Child = _look;
        _box.TextChanged += (_, _) => ShowLook();

        // The keys do the same, so these take no place in the way of Tab, nor the focus from the text.
        AutomationProperties.SetName(_formatBar, "Formatting");
        foreach (var (id, sign, style) in new (string, string, TextStyle)[]
        {
            ("bold", "B", new() { Bold = true }), ("italic", "I", new() { Italic = true }), ("underline", "U", new() { Underline = true }),
            ("strikethrough", "S", new() { Strikethrough = true }), ("color", "A", new()), ("emoji", "\u263A", new()),
        })
        {
            var text = new Run(sign);
            MessageRow.Dress(text, style, new Preferences());
            var letter = new TextBlock { TextAlignment = TextAlignment.Center, Inlines = { text } };
            UIElement content = letter;
            if (id == "color")
            {
                var line = new Border { Height = 3 };
                line.SetResourceReference(Border.BackgroundProperty, Theme.Accent);
                content = new StackPanel { Children = { letter, line } };
            }

            var button = new FieldButton { Content = content, Tag = id, Focusable = false, IsTabStop = false, MinWidth = 28, Padding = new Thickness(6, 1, 6, 1), Margin = new Thickness(0, 0, 2, 0) };
            button.Click += (_, _) =>
            {
                if (_actions.Find(a => a.Id == id) is { } action && action.CanRun())
                {
                    action.Run();
                }
            };
            _formatBar.Children.Add(button);
        }
    }

    /// <summary>The names and keys that the actions have now.</summary>
    private void NameFormatBar()
    {
        Show(_formatBar, _app.Preferences.ShowsFormatBar);
        foreach (var button in _formatBar.Children.OfType<FieldButton>())
        {
            if (_actions.Find(a => a.Id == (string)button.Tag) is { } action)
            {
                AutomationProperties.SetName(button, action.Name);
                button.ToolTip = _keys.KeysOf(action) is { Length: > 0 } keys ? $"{action.Name} ({keys})" : action.Name;
            }
        }
    }

    /// <summary>
    /// How the text will look, while something in it looks other than plain text. It never has
    /// focus and says nothing by itself: what is written is in the message box.
    /// </summary>
    private void ShowLook()
    {
        var preferences = _app.Preferences;
        var text = _box.Text;
        var spans = preferences.ShowsFormatPreview && text.Length > 0 && (!Commands.IsCommand(text, preferences) || Commands.Meant(text, preferences).StartsWith("/me ", StringComparison.OrdinalIgnoreCase)) ? FormattedText.Parse(Emphasis.Apply(text, preferences)) : [];

        var hasLook = spans.Any(s => s.Style != default);
        if (hasLook)
        {
            _look.FlowDirection = Fields.DirectionOf(string.Concat(spans.Select(s => s.Text)));
            _look.Inlines.Clear();
            foreach (var span in spans)
            {
                ColorEmoji.Add(_look.Inlines, span.Text, preferences, t =>
                {
                    var run = new Run(t);
                    MessageRow.Dress(run, span.Style, preferences);
                    return run;
                });
            }
        }

        _lookBar.Visibility = hasLook ? Visibility.Visible : Visibility.Collapsed;
    }

    private void PickColor()
    {
        var window = new TextColorWindow(this, _app.Preferences);
        if (window.ShowDialog() == true)
        {
            _box.Format(window.Code, window.Said, window.Value);
        }
    }

    private void PickEmoji()
    {
        if (EmojiWindow.For(this, "Emoji", _app.Preferences, Announce) is { } emoji)
        {
            _box.GoOnWith(emoji);
        }
    }
}
