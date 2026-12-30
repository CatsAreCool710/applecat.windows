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
using System.Windows.Threading;
using AppleCat.Core;

namespace AppleCat;

/// <summary>
/// Draws the emoji of a text field in color over the ones that the field draws. The field itself,
/// its caret, copying and what screen readers get stay as they are.
/// </summary>
internal sealed class EmojiOver : Adorner
{
    /// <summary>In a longer text, such as a log, looking for them after each letter would be slow.</summary>
    private const int LongestText = 20_000;

    private readonly TextBox _box;
    private List<TextPart> _parts = [];
    private List<(ColorEmoji.Picture Picture, Rect Place, bool IsSelected)> _shown = [];
    private bool _isWaiting;

    private EmojiOver(TextBox box)
        : base(box)
    {
        _box = box;
        IsHitTestVisible = false;
        Focusable = false;
        ClipToBounds = true;
        box.SizeChanged += (_, _) => Soon();
        box.SelectionChanged += (_, _) => Soon();
        box.IsVisibleChanged += (_, _) => Soon();
        box.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler((_, _) => Soon()));

        // The field has other backgrounds then.
        box.MouseEnter += (_, _) => InvalidateVisual();
        box.MouseLeave += (_, _) => InvalidateVisual();
        box.IsKeyboardFocusWithinChanged += (_, _) => InvalidateVisual();
    }

    /// <summary>Does it for a field, from the first emoji on.</summary>
    public static void Watch(TextBox box)
    {
        EmojiOver? over = null;
        void Look()
        {
            var text = box.IsLoaded && ColorEmoji.IsOn(Theme.Preferences) ? box.Text : "";
            var parts = text.Length is 0 or > LongestText ? [] : EmojiText.Find(text);
            if (!parts.IsEmpty && AdornerLayer.GetAdornerLayer(box) is { } layer && (over is null || VisualTreeHelper.GetParent(over) != layer))
            {
                layer.Add(over ??= new EmojiOver(box));
            }

            if (over is not null)
            {
                over._parts = [.. parts];
                over.Soon();
            }
        }

        void Leave()
        {
            if (over is not null)
            {
                (VisualTreeHelper.GetParent(over) as AdornerLayer)?.Remove(over);
                over._parts.Clear();
                over._shown.Clear();
            }
        }

        box.TextChanged += (_, _) => Look();
        box.Loaded += (_, _) =>
        {
            Theme.Changed -= Look;
            Theme.Changed += Look;
            Leave();
            Look();
        };
        box.Unloaded += (_, _) =>
        {
            Theme.Changed -= Look;
            Leave();
        };
    }

    /// <summary>Once the field has laid out its text.</summary>
    private void Soon()
    {
        if (!_isWaiting)
        {
            _isWaiting = true;
            Dispatcher.BeginInvoke(DispatcherPriority.Render, () =>
            {
                _isWaiting = false;
                Place();
            });
        }
    }

    internal void Place()
    {
        var before = _shown;
        _shown = [];
        if (_box.IsVisible && _parts.Count > 0 && _box.Text.Length >= _parts[^1].End)
        {
            var (first, last) = (_box.GetFirstVisibleLineIndex(), _box.GetLastVisibleLineIndex());
            var from = first < 0 ? 0 : _box.GetCharacterIndexFromLineIndex(first);
            var to = last < 0 ? int.MaxValue : _box.GetCharacterIndexFromLineIndex(last) + _box.GetLineLength(last);
            foreach (var part in _parts.Where(p => p.Start < to && p.End > from))
            {
                var (start, end) = (_box.GetRectFromCharacterIndex(part.Start), _box.GetRectFromCharacterIndex(part.End - 1, trailingEdge: true));
                if (start.IsEmpty || end.IsEmpty || start.Top != end.Top || ColorEmoji.Of(_box.Text.Substring(part.Start, part.Length), Theme.Background) is not { } picture)
                {
                    continue;
                }

                // The caret can stand before it, and must be seen.
                var isBehindCaret = _box.IsKeyboardFocused && _box.SelectionLength == 0 && _box.CaretIndex == part.Start;
                var place = new Rect(new Point(start.X, start.Top), new Point(end.X, start.Bottom));
                if (isBehindCaret && place.Width > SystemParameters.CaretWidth)
                {
                    place = new Rect(place.X + (start.X <= end.X ? SystemParameters.CaretWidth : 0), place.Y, place.Width - SystemParameters.CaretWidth, place.Height);
                }

                _shown.Add((picture, place, part.Start >= _box.SelectionStart && part.End <= _box.SelectionStart + _box.SelectionLength));
            }
        }

        if (!_shown.SequenceEqual(before))
        {
            InvalidateVisual();
        }
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        if (_shown.Count == 0 || Theme.IsContrast)
        {
            return;
        }

        var behind = new SolidColorBrush(Behind());
        drawingContext.PushClip(new RectangleGeometry(Inside()));
        foreach (var (picture, place, isSelected) in _shown)
        {
            // The one that the field drew goes away under the field's own background.
            drawingContext.DrawRectangle(behind, null, place);
            if (isSelected && _box.SelectionBrush is { } selected)
            {
                drawingContext.PushOpacity(_box.SelectionOpacity);
                drawingContext.DrawRectangle(selected, null, place);
                drawingContext.Pop();
            }

            // As large as the letters, and on the same line as they are.
            var size = _box.FontSize;
            var isTurned = _box.FlowDirection == FlowDirection.RightToLeft;
            var line = place.Top + (Math.Max(_box.FontFamily.Baseline, picture.Baseline) * size);
            drawingContext.PushTransform(new MatrixTransform(isTurned ? -size : size, 0, 0, size, isTurned ? place.Right : place.Right - (picture.Size.Width * size), line - (picture.Baseline * size)));
            drawingContext.DrawDrawing(picture.Drawing);
            drawingContext.Pop();
        }

        drawingContext.Pop();
    }

    /// <summary>Where the field shows its text.</summary>
    private Rect Inside() => _box.Template?.FindName("PART_ContentHost", _box) is FrameworkElement host && _box.IsAncestorOf(host)
        ? host.TransformToAncestor(_box).TransformBounds(new Rect(host.RenderSize)) : new Rect(_box.RenderSize);

    /// <summary>What the field has behind its text now: its backgrounds can let through what is under them.</summary>
    private Color Behind()
    {
        List<SolidColorBrush> over = [];
        for (DependencyObject? at = _box; at is not null; at = VisualTreeHelper.GetParent(at))
        {
            // The field's own is drawn by a part of it, which has another color under the mouse and with focus.
            var brush = at switch
            {
                TextBox box => (box.Template?.FindName("ContentBorder", box) as Border)?.Background ?? box.Background,
                Border border => border.Background,
                Panel panel => panel.Background,
                Window window => window.Background,
                _ => null,
            };
            if (brush is SolidColorBrush { Color.A: > 0, Opacity: > 0 } its)
            {
                over.Add(its);
                if (its is { Color.A: 255, Opacity: >= 1 })
                {
                    break;
                }
            }
        }

        var color = (TryFindResource(Theme.Back) as SolidColorBrush)?.Color ?? SystemColors.WindowColor;
        foreach (var brush in over.AsEnumerable().Reverse())
        {
            var part = brush.Color.A / 255.0 * Math.Clamp(brush.Opacity, 0, 1);
            byte Mix(byte under, byte its) => (byte)Math.Round(under + ((its - under) * part));
            color = Color.FromRgb(Mix(color.R, brush.Color.R), Mix(color.G, brush.Color.G), Mix(color.B, brush.Color.B));
        }

        return color;
    }
}
