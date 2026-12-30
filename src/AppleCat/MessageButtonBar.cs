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
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using AppleCat.Core;

namespace AppleCat;

/// <summary>
/// The buttons on the message under the mouse. They lie over the list and not in its rows, so they
/// move nothing, and go where that message has no words. They are made of shapes only: nothing here
/// takes focus or is there for screen readers, which have the menu of the message.
/// </summary>
internal sealed class MessageButtonBar : Border
{
    /// <summary>How large a button is. The smaller ones fit beside a single line of a longer message.</summary>
    private static readonly double[] _sizes = [26, 22, 19, 16];
    private const double Space = 6;

    private readonly MessageList _list;
    private UIElement? _beside;
    private readonly StackPanel _buttons = new() { Orientation = Orientation.Horizontal };
    private Func<ChatLine, IReadOnlyList<MessageButton>>? _of;
    private Row? _row;
    private object? _content;
    private Rect _place;

    public MessageButtonBar(MessageList list)
    {
        _list = list;
        Child = _buttons;
        Visibility = Visibility.Collapsed;
        HorizontalAlignment = HorizontalAlignment.Left;
        VerticalAlignment = VerticalAlignment.Top;
        SnapsToDevicePixels = true;
        SetResourceReference(BackgroundProperty, Theme.Back);
        SetResourceReference(TextElement.ForegroundProperty, Theme.Text);

        // What goes on in the list goes on here too.
        MouseWheel += (_, e) =>
        {
            Hide();
            _list.RaiseEvent(new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta) { RoutedEvent = PreviewMouseWheelEvent });
            e.Handled = true;
        };
        MouseRightButtonUp += (_, e) =>
        {
            e.Handled = true;
            Press(MessageButton.More);
        };
    }

    /// <summary>One was clicked.</summary>
    public event Action<MessageButton, ChatLine>? Pressed;

    /// <summary>The message they are on, or null while there are none.</summary>
    public ChatLine? Line => _row?.Item as ChatLine;

    /// <summary>Puts them into the panel that the list is in, and has them follow the mouse there.</summary>
    /// <param name="of">Which buttons a message has.</param>
    public void Follow(Panel around, Func<ChatLine, IReadOnlyList<MessageButton>> of)
    {
        _of = of;
        _beside = around.Children.OfType<UIElement>().First(c => c == _list || c.IsAncestorOf(_list));
        around.Children.Insert(around.Children.IndexOf(_beside) + 1, this);
        around.MouseLeave += (_, _) => Hide();
        around.PreviewMouseMove += (_, e) =>
        {
            if (!IsMouseOver && e is { LeftButton: MouseButtonState.Released, RightButton: MouseButtonState.Released })
            {
                Point(RowList.RowAt(e.OriginalSource));
            }
        };

        // Scrolling, a reaction that comes in or a window that gets another size puts something else there.
        LayoutUpdated += (_, _) =>
        {
            if (_row is not null && (_row.Content != _content || PlaceOf(_row) != _place))
            {
                Hide();
            }
        };
    }

    /// <summary>The mouse is over a row, or over none.</summary>
    internal void Point(Row? row)
    {
        if (row == _row && (row is null || row.Content == _content))
        {
            return;
        }

        Hide();
        if (_list.Preferences.HasMessageButtons && row is { Item: ChatLine line, IsVisible: true } && _of?.Invoke(line) is { Count: > 0 } all)
        {
            Show(row, all);
        }
    }

    public void Hide()
    {
        if (_row is not null)
        {
            (_row, _content) = (null, null);
            Visibility = Visibility.Collapsed;
            _buttons.Children.Clear();
        }
    }

    private void Show(Row row, IReadOnlyList<MessageButton> all)
    {
        var place = PlaceOf(row);
        var taken = Taken(row);
        foreach (var (some, size) in new[] { all, [MessageButton.More] }.SelectMany(a => _sizes.Select(s => (a, s))))
        {
            if (Room(place, new Size((some.Count * size) + 2, size), taken) is not { } at)
            {
                continue;
            }

            foreach (var button in some)
            {
                _buttons.Children.Add(Make(button, size));
            }

            (_row, _content, _place) = (row, row.Content, place);
            Margin = new Thickness(at.X, at.Y, 0, 0);
            Visibility = Visibility.Visible;
            return;
        }
    }

    /// <summary>
    /// Where something fits into a row, as high as it can be, or null when words are everywhere. It
    /// is at the right side, or at the left when the words begin at the right.
    /// </summary>
    internal static Point? Room(Rect row, Size size, IReadOnlyCollection<Rect> taken) =>
        size.Width + Space > row.Width || size.Height > row.Height + 0.5 ? null
            : Room(row, size, taken, row.Right - Space - size.Width) ?? Room(row, size, taken, row.Left + Space);

    private static Point? Room(Rect row, Size size, IReadOnlyCollection<Rect> taken, double left)
    {
        foreach (var top in taken.Select(t => t.Bottom).Append(row.Top).Where(t => t >= row.Top && t + size.Height <= row.Bottom + 0.5).Order())
        {
            // Not right beside the last word either.
            var there = new Rect(left - Space, top, size.Width + (2 * Space), size.Height);
            there.Inflate(0, -0.5);
            if (!taken.Any(there.IntersectsWith))
            {
                return new(left, top);
            }
        }

        return null;
    }

    private Rect PlaceOf(Row row) => Parent is Visual parent && row.IsDescendantOf(parent)
        ? Rect.Intersect(row.TransformToAncestor(parent).TransformBounds(new Rect(row.RenderSize)), InsideOf(parent)) : Rect.Empty;

    /// <summary>Where the rows of the list are, without its scroll bar.</summary>
    private Rect InsideOf(Visual parent)
    {
        var inside = _list.TransformToAncestor(parent).TransformBounds(new Rect(_list.RenderSize));
        inside.Width = Math.Max(0, inside.Width - SystemParameters.VerticalScrollBarWidth);
        return inside;
    }

    /// <summary>Where a row has words or pictures, and where something else lies over the list.</summary>
    private List<Rect> Taken(Row row)
    {
        List<Rect> all = [];
        var parent = (Panel)Parent;
        void Add(Visual visual, Rect bounds)
        {
            if (!bounds.IsEmpty && bounds is { Width: > 0, Height: > 0 })
            {
                all.Add(visual.TransformToAncestor(parent).TransformBounds(bounds));
            }
        }

        void Words(Visual of, Drawing? drawing)
        {
            if (drawing is DrawingGroup group)
            {
                foreach (var part in group.Children)
                {
                    Words(of, part);
                }
            }
            else if (drawing is GlyphRunDrawing { GlyphRun: { } run })
            {
                // Its line, and not only the ink, which is lower for some letters.
                var box = run.ComputeAlignmentBox();
                box.Offset(run.BaselineOrigin.X, run.BaselineOrigin.Y);
                Add(of, box);
            }
            else if (drawing is ImageDrawing picture)
            {
                Add(of, picture.Bounds);
            }
        }

        void Walk(DependencyObject at)
        {
            if (at is UIElement { IsVisible: false })
            {
                return;
            }

            if (at is Shape or Image or System.Windows.Controls.Primitives.ButtonBase)
            {
                Add((Visual)at, new Rect(((UIElement)at).RenderSize));
                return;
            }

            if (at is Visual visual)
            {
                Words(visual, VisualTreeHelper.GetDrawing(visual));
            }

            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(at); i++)
            {
                Walk(VisualTreeHelper.GetChild(at, i));
            }
        }

        Walk(row);
        foreach (var other in parent.Children.OfType<UIElement>().Where(c => c != _beside && c != this && c.IsVisible))
        {
            Add(other, new Rect(other.RenderSize));
        }

        return all;
    }

    private Border Make(MessageButton button, double size)
    {
        var icon = Icons.Make(MessageButtonShapes.NameOf(button), Math.Round(size * 0.55), null);
        icon.HorizontalAlignment = HorizontalAlignment.Center;
        var whole = new Border { Width = size, Height = size, Background = Brushes.Transparent, Child = icon, ToolTip = MessageButtons.NameOf(button), Cursor = Cursors.Hand };
        var isPressed = false;
        whole.MouseEnter += (_, _) =>
        {
            whole.SetResourceReference(BackgroundProperty, Theme.Selected);
            whole.SetResourceReference(TextElement.ForegroundProperty, Theme.SelectedText);
        };
        whole.MouseLeave += (_, _) =>
        {
            isPressed = false;
            whole.Background = Brushes.Transparent;
            whole.ClearValue(TextElement.ForegroundProperty);
        };
        whole.MouseLeftButtonDown += (_, e) => e.Handled = isPressed = true;
        whole.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            if (isPressed)
            {
                isPressed = false;
                Press(button);
            }
        };
        return whole;
    }

    internal void Press(MessageButton button)
    {
        if (Line is { } line)
        {
            Pressed?.Invoke(button, line);
            Hide();
        }
    }
}

/// <summary>The icons of the buttons, among the others.</summary>
internal static class MessageButtonShapes
{
    public static string NameOf(MessageButton button) => button switch
    {
        MessageButton.Reply => "reply",
        MessageButton.React => "react",
        MessageButton.Copy => "copy",
        _ => "more",
    };
}
