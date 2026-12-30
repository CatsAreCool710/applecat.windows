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

using System.Collections.Immutable;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using AppleCat.Core;

namespace AppleCat;

/// <summary>
/// Marks beside the scroll bar of the messages: a bar across for the first unread one, at the left a
/// dash for what was found, then a dot for a mention, and at the right a ribbon for a bookmark. The keyboard has commands for
/// all of them, so this is only for the mouse and the eyes: screen readers don't come across it.
/// </summary>
#pragma warning disable CA1001 // Showing nothing lets go of the marks, which a window does when it closes.
internal sealed class ScrollMarkBar : FrameworkElement
#pragma warning restore CA1001
{
    /// <summary>How far from a mark, up or down, the mouse still means it.</summary>
    private const double Near = 6;

    private readonly MessageList _messages;
    private readonly DispatcherTimer _pause = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(200) };
    private readonly ToolTip _tip = new() { Placement = PlacementMode.Left, StaysOpen = false };
    private readonly DispatcherTimer _leaving = new() { Interval = TimeSpan.FromMilliseconds(350) };
    private ScrollMarks? _marks;
    private ImmutableArray<ScrollMark> _shown = [];
    private Conversation? _where;
    private bool _isOn;

    internal Action<string>? Preview { get; set; }
    internal ToolTip Tip => _tip;

    public ScrollMarkBar(MessageList messages)
    {
        _messages = messages;
        Width = 16;
        Focusable = false;
        Visibility = Visibility.Collapsed;
        _tip.PlacementTarget = this;
        _tip.MouseEnter += (_, _) => _leaving.Stop();
        _tip.MouseLeave += (_, _) => _leaving.Start();
        _leaving.Tick += (_, _) =>
        {
            _leaving.Stop();
            if (!IsMouseOver && !_tip.IsMouseOver)
            {
                CloseTip();
            }
        };
        Unloaded += (_, _) => CloseTip();
        _pause.Tick += (_, _) => Look();
        messages.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler((_, e) =>
        {
            if (e.ExtentHeightChange != 0 || e.ViewportHeightChange != 0)
            {
                Soon();
            }
        }));
    }

    /// <summary>A mark was clicked.</summary>
    public event Action<ChatLine>? Wanted;

    /// <summary>The messages with these marks at their side.</summary>
    public DockPanel Beside()
    {
        DockPanel.SetDock(this, Dock.Right);
        return new DockPanel { Children = { this, _messages } };
    }

    public void Use(Preferences preferences)
    {
        if (_isOn != preferences.ShowsScrollMarks)
        {
            _isOn = !_isOn;
            Visibility = _isOn ? Visibility.Visible : Visibility.Collapsed;
            Show(_where);
        }

        InvalidateVisual();
    }

    public void Show(Conversation? where)
    {
        _marks?.Dispose();
        _marks = null;
        _where = where;
        CloseTip();
        if (where is not null && _isOn)
        {
            _marks = new ScrollMarks(where);
            _marks.Changed += Soon;
        }

        Look();
    }

    /// <summary>Once for however many messages come in a moment.</summary>
    private void Soon()
    {
        if (_isOn && !_pause.IsEnabled)
        {
            _pause.Start();
        }
    }

    internal void Look()
    {
        _pause.Stop();
        _shown = _marks?.List() ?? [];
        InvalidateVisual();
    }

    /// <summary>Where the scroll bar's own track begins and ends here. Null while everything is in view, when there is nothing to scroll to.</summary>
    private (double Top, double Height)? Track()
    {
        if (_messages.Scroller is not { ScrollableHeight: > 0 } scroller || PresentationSource.FromVisual(scroller) is not { } source || PresentationSource.FromVisual(this) != source)
        {
            return null;
        }

        if (scroller.Template?.FindName("PART_VerticalScrollBar", scroller) is ScrollBar { Track: { IsVisible: true, ActualHeight: > 0 } track })
        {
            var place = track.TransformToVisual(this).TransformBounds(new Rect(track.RenderSize));
            return (place.Top, place.Height);
        }

        return (0, ActualHeight);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        // Without a background the mouse would go through.
        drawingContext.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
        if (_shown.IsEmpty || Track() is not { } track)
        {
            return;
        }

        var brushes = Enum.GetValues<ScrollMarkKind>().ToDictionary(k => k, BrushOf);
        var last = new Dictionary<ScrollMarkKind, double>();
        foreach (var mark in _shown)
        {
            // Many can be in one place, where only one can be seen.
            var y = Math.Round(track.Top + (mark.At * track.Height));
            if (!last.TryGetValue(mark.Kind, out var before) || before != y)
            {
                last[mark.Kind] = y;
                Draw(drawingContext, mark.Kind, brushes[mark.Kind], y);
            }
        }
    }

    /// <summary>Each has a shape and a place of its own, for whoever can't tell the colors apart.</summary>
    private static void Draw(DrawingContext to, ScrollMarkKind kind, Brush brush, double y)
    {
        switch (kind)
        {
            case ScrollMarkKind.Unread:
                to.DrawRectangle(brush, null, new Rect(0, y - 1, 16, 2));
                break;
            case ScrollMarkKind.Mention:
                to.DrawEllipse(brush, null, new Point(8, y), 2.5, 2.5);
                break;
            case ScrollMarkKind.Found:
                to.DrawRectangle(brush, null, new Rect(0, y - 1.5, 4, 3));
                break;
            default:
                to.PushTransform(new TranslateTransform(0, y));
                to.DrawGeometry(brush, null, Ribbon);
                to.Pop();
                break;
        }
    }

    private static readonly Geometry Ribbon = MakeRibbon();

    private static Geometry MakeRibbon()
    {
        var ribbon = Geometry.Parse("M11.5,-4 H16 V4 L13.75,1.5 L11.5,4 Z");
        ribbon.Freeze();
        return ribbon;
    }

    /// <summary>The color of a kind of mark, as far from the background as one that isn't text has to be.</summary>
    private Brush BrushOf(ScrollMarkKind kind)
    {
        var name = ScrollMark.ColorOf(kind);
        name = name switch { "accent" => Theme.Accent, "found" => Theme.Found, _ => Theme.Chat(name) };
        if (Theme.IsContrast || TryFindResource(name) is not SolidColorBrush color || TryFindResource(Theme.Back) is not SolidColorBrush back)
        {
            return TryFindResource(Theme.Text) as Brush ?? Brushes.Gray;
        }

        var brush = new SolidColorBrush(Readable.On(back.Color, color.Color, 3));
        brush.Freeze();
        return brush;
    }

    /// <summary>The marks at a height, the nearest first.</summary>
    internal IReadOnlyList<ScrollMark> At(double y) => Track() is not { } track ? []
        : [.. _shown.Select(m => (Mark: m, Away: Math.Abs(track.Top + (m.At * track.Height) - y))).Where(m => m.Away <= Near).OrderBy(m => m.Away).Select(m => m.Mark)];

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        Point(e.GetPosition(this).Y);
    }

    internal void Point(double y)
    {
        const int most = 5;
        var near = At(y);
        Cursor = near.Count > 0 ? Cursors.Hand : null;
        var text = string.Join('\n', near.Take(most).Select(m => m.Text)) + (near.Count > most ? $"\nand {near.Count - most} more" : "");
        if (near.Count == 0)
        {
            CloseTip();
            return;
        }

        _leaving.Stop();
        if (text.Equals(_tip.Content) && (_tip.IsOpen || Preview is not null))
        {
            return;
        }

        _tip.IsOpen = false;
        _tip.PlacementRectangle = new Rect(0, y, ActualWidth, 1);
        _tip.Content = text;
        if (Preview is not null)
        {
            Preview(text);
        }
        else
        {
            _tip.IsOpen = true;
        }
    }

    public bool CloseTip()
    {
        _leaving.Stop();
        if (!_tip.IsOpen && (Preview is null || _tip.Content is null))
        {
            return false;
        }

        _tip.IsOpen = false;
        _tip.Content = null;
        Preview?.Invoke("");
        return true;
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        _leaving.Start();
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (!e.Handled)
        {
            e.Handled = Choose(e.GetPosition(this).Y);
        }
    }

    internal bool Choose(double y)
    {
        if (At(y) is not [var mark, ..])
        {
            return false;
        }

        CloseTip();
        if (_where?.Lines.Contains(mark.Line) == true)
        {
            Wanted?.Invoke(mark.Line);
        }

        return true;
    }
}
