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
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using AppleCat.Core;

namespace AppleCat;

/// <summary>A control with conversations that can be dragged into another order.</summary>
internal interface IConversationPlaces
{
    /// <summary>The conversation that something in the control is part of, or null.</summary>
    Conversation? ConversationAt(object source);

    /// <summary>Where the row of a conversation is in the control, or null when it isn't shown.</summary>
    Rect? BoundsOf(Conversation conversation);

    /// <summary>Selects the open conversation again, unless the user is in the control.</summary>
    void SelectOpen();
}

/// <summary>
/// Dragging conversations with the mouse, in the list and in the tabs. Where they can go, and what
/// that does, is up to <see cref="ListOrder"/>, as with the keys. A line shows where one would land.
/// Escape, or letting go far from the list, leaves everything as it was.
/// </summary>
internal sealed class ConversationDrag<T>
    where T : ItemsControl, IConversationPlaces
{
    /// <summary>A hand that isn't steady moves this far in a click. Windows' own distance counts when it is more.</summary>
    internal const double LeastDistance = 8;

    /// <summary>So far beside the list, it is no longer meant.</summary>
    private const double Reach = 60;

    private readonly T _on;
    private readonly ChatApp _app;
    private readonly bool _isAcross;
    private readonly DispatcherTimer _scrolling = new() { Interval = TimeSpan.FromMilliseconds(100) };
    private Conversation? _pressed;
    private Point _start;
    private Point _now;
    private IInputElement? _focused;
    private DropLine? _line;
    private Window? _window;

    /// <param name="isAcross">They are beside each other, and not below each other.</param>
    public ConversationDrag(T on, ChatApp app, bool isAcross)
    {
        (_on, _app, _isAcross) = (on, app, isAcross);
        on.PreviewMouseLeftButtonDown += (_, e) =>
        {
            if (e.ClickCount == 1 && on.ConversationAt(e.OriginalSource) is { } pressed)
            {
                Press(pressed, e.GetPosition(on));
            }
        };
        on.PreviewMouseMove += (_, e) =>
        {
            if (e.LeftButton == MouseButtonState.Pressed)
            {
                e.Handled = MoveTo(e.GetPosition(on));
            }
            else
            {
                Cancel();
            }
        };
        on.PreviewMouseLeftButtonUp += (_, e) => e.Handled = Drop();
        on.LostMouseCapture += (_, _) =>
        {
            if (IsDragging && Mouse.Captured != on)
            {
                Cancel();
            }
        };
        _scrolling.Tick += (_, _) => Scroll();
    }

    /// <summary>One is being dragged, and not only pressed.</summary>
    public bool IsDragging { get; private set; }

    /// <summary>Where it would land now, or null.</summary>
    internal ListPlace? Place { get; private set; }

    internal void Press(Conversation conversation, Point at)
    {
        (_pressed, _start) = (conversation, at);

        // Pressing takes the focus along, and dragging isn't a reason to be somewhere else afterwards.
        _focused = Keyboard.FocusedElement;
    }

    /// <summary>The mouse is there now. True while one is dragged.</summary>
    internal bool MoveTo(Point at)
    {
        _now = at;
        if (_pressed is null)
        {
            return false;
        }

        if (!IsDragging)
        {
            if (Math.Abs(at.X - _start.X) < Math.Max(LeastDistance, SystemParameters.MinimumHorizontalDragDistance)
                && Math.Abs(at.Y - _start.Y) < Math.Max(LeastDistance, SystemParameters.MinimumVerticalDragDistance))
            {
                return false;
            }

            Begin();
        }

        ShowPlace();
        return true;
    }

    /// <summary>The button was let go. True when one was dragged, so that it isn't a click.</summary>
    internal bool Drop()
    {
        var (dragged, place, wasDragging) = (_pressed, Place, IsDragging);
        End();
        if (wasDragging && dragged is not null && place is not null && _app.ListOrder.Move(dragged, place.To))
        {
            _app.Announcer.Answer(_app.ListOrder.Describe(dragged));
        }

        return wasDragging;
    }

    internal void Cancel() => End();

    private void Begin()
    {
        IsDragging = true;
        if (Mouse.LeftButton == MouseButtonState.Pressed)
        {
            // Without what is in it, which would be selected as the mouse goes over it.
            Mouse.Capture(_on, CaptureMode.Element);
        }

        _window = Window.GetWindow(_on);
        if (_window is ChatWindow chat)
        {
            chat.IsDraggingBuffer = true;
        }

        _window?.AddHandler(UIElement.PreviewKeyDownEvent, new KeyEventHandler(OnKey), handledEventsToo: true);
        if (AdornerLayer.GetAdornerLayer(_on) is { } layer)
        {
            layer.Add(_line = new DropLine(_on));
        }

        _scrolling.Start();
    }

    private void End()
    {
        var wasDragging = IsDragging;
        (_pressed, Place, IsDragging) = (null, null, false);
        if (!wasDragging)
        {
            return;
        }

        _scrolling.Stop();
        if (_window is ChatWindow chat)
        {
            chat.IsDraggingBuffer = false;
        }

        _window?.RemoveHandler(UIElement.PreviewKeyDownEvent, new KeyEventHandler(OnKey));
        if (_line is not null)
        {
            AdornerLayer.GetAdornerLayer(_on)?.Remove(_line);
            _line = null;
        }

        if (Mouse.Captured == _on)
        {
            Mouse.Capture(null);
        }

        if (_on.IsKeyboardFocusWithin && _focused is UIElement { IsVisible: true } before && !_on.IsAncestorOf(before))
        {
            before.Focus();
        }

        _on.SelectOpen();
        _focused = null;
    }

    private void OnKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Cancel();
        }
    }

    private double Along(Point point) => _isAcross ? point.X : point.Y;

    private void ShowPlace()
    {
        Place = Find();
        var brush = _on.TryFindResource(Theme.Text) as Brush ?? SystemColors.WindowTextBrush;
        _line?.Show(Place is null ? null : LineAt(Place), brush);
    }

    private ListPlace? Find()
    {
        if (_pressed is not { } dragged || _now.X < -Reach || _now.Y < -Reach || _now.X > _on.ActualWidth + Reach || _now.Y > _on.ActualHeight + Reach)
        {
            return null;
        }

        var at = Along(_now);
        var nearest = _app.Conversations.Select(c => (Conversation: c, Bounds: _on.BoundsOf(c))).Where(c => c.Bounds is not null)
            .Select(c => (c.Conversation, From: Along(c.Bounds!.Value.TopLeft), To: Along(c.Bounds!.Value.BottomRight)))
            .OrderBy(c => at < c.From ? c.From - at : at > c.To ? at - c.To : 0).FirstOrDefault();
        return nearest.Conversation is null ? null : _app.ListOrder.PlaceAt(dragged, nearest.Conversation, at > (nearest.From + nearest.To) / 2);
    }

    /// <summary>The line, within what is seen of the control.</summary>
    internal Rect? LineAt(ListPlace place)
    {
        const double Width = 3;

        // Those of a closed branch aren't shown, and then the network stands for them.
        if ((_on.BoundsOf(place.Beside) ?? _on.BoundsOf(place.Beside.Network.Server)) is not { } bounds)
        {
            return null;
        }

        if (_isAcross)
        {
            var x = Math.Clamp((place.IsAfter ? bounds.Right : bounds.Left) - (Width / 2), 0, Math.Max(0, _on.ActualWidth - Width));
            return new Rect(x, Math.Max(0, bounds.Top), Width, bounds.Height);
        }

        var y = Math.Clamp((place.IsAfter ? bounds.Bottom : bounds.Top) - (Width / 2), 0, Math.Max(0, _on.ActualHeight - Width));
        var left = Math.Clamp(bounds.Left, 0, _on.ActualWidth);
        return new Rect(left, y, Math.Max(0, _on.ActualWidth - left), Width);
    }

    /// <summary>At the edge, the list goes on to what is out of sight.</summary>
    private void Scroll()
    {
        const double Edge = 16;
        var size = _isAcross ? _on.ActualWidth : _on.ActualHeight;
        var at = Along(_now);
        if (Scroller(_on) is not { } scroller || (at >= Edge && at <= size - Edge))
        {
            return;
        }

        var step = at < Edge ? -24 : 24;
        if (_isAcross)
        {
            scroller.ScrollToHorizontalOffset(scroller.HorizontalOffset + step);
        }
        else
        {
            scroller.ScrollToVerticalOffset(scroller.VerticalOffset + step);
        }

        _on.UpdateLayout();
        ShowPlace();
    }

    private static ScrollViewer? Scroller(DependencyObject parent)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if ((child as ScrollViewer ?? Scroller(child)) is { } found)
            {
                return found;
            }
        }

        return null;
    }
}

/// <summary>The line between two conversations where a dragged one would land. It is only seen.</summary>
internal sealed class DropLine : Adorner
{
    private Rect? _where;
    private Brush _brush = Brushes.Transparent;

    public DropLine(UIElement on)
        : base(on) => IsHitTestVisible = false;

    public void Show(Rect? where, Brush brush)
    {
        (_where, _brush) = (where, brush);
        InvalidateVisual();
    }

    protected override AutomationPeer? OnCreateAutomationPeer() => null;

    protected override void OnRender(DrawingContext drawingContext)
    {
        if (_where is { } where)
        {
            drawingContext.DrawRectangle(_brush, null, where);
        }
    }
}

internal sealed partial class ConversationTree : IConversationPlaces
{
    Conversation? IConversationPlaces.ConversationAt(object source) => NodeAt(source)?.Conversation;

    Rect? IConversationPlaces.BoundsOf(Conversation conversation) =>
        _nodes.TryGetValue(conversation, out var node) && node is { IsVisible: true, Header: FrameworkElement line } && IsAncestorOf(line)
            ? line.TransformToAncestor(this).TransformBounds(new Rect(line.RenderSize)) : null;

    void IConversationPlaces.SelectOpen() => SelectCurrent();
}

internal sealed partial class ConversationTabs : IConversationPlaces
{
    Conversation? IConversationPlaces.ConversationAt(object source) => (RowAt(source)?.Item as ConversationTab)?.Conversation;

    Rect? IConversationPlaces.BoundsOf(Conversation conversation) =>
        _tabs.FirstOrDefault(t => t.Conversation == conversation) is { } tab && ItemContainerGenerator.ContainerFromItem(tab) is FrameworkElement row && IsAncestorOf(row)
            ? row.TransformToAncestor(this).TransformBounds(new Rect(row.RenderSize)) : null;

    void IConversationPlaces.SelectOpen() => SelectShown();
}
