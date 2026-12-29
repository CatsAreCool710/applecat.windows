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
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using AppleCat.Core;

namespace AppleCat;

/// <summary>
/// The panes of a window, beside each other or below each other, with something between them to move
/// with the mouse or the arrow keys. Where the window is too narrow for them, as with large text, they
/// are below each other after all, and where it is too low too, only the one that the user is at is seen.
/// </summary>
internal sealed class SplitArea : Grid
{
    /// <summary>Less than this isn't enough to read in. Zoom makes the room smaller, as it is counted in the units of text.</summary>
    internal const double LeastWidth = 240;
    internal const double LeastHeight = 180;

    /// <summary>With the keys one can be made smaller, and the size is told then.</summary>
    private const double LeastSeen = 60;

    private readonly Func<Splits> _splits;
    private readonly Action<string> _say;
    private readonly List<SplitSizer> _sizers = [];
    private IReadOnlyList<ChatPane> _panes = [];
    private ChatPane? _here;
    private bool _isBelow;
    private bool _isAlone;
    private bool _isGrid;

    public SplitArea(Func<Splits> splits, Action<string> say)
    {
        (_splits, _say) = (splits, say);
        KeyboardNavigation.SetTabNavigation(this, KeyboardNavigationMode.Local);
        SizeChanged += (_, _) =>
        {
            if (_panes.Count > 1 && Fit() != (_isBelow, _isAlone, _isGrid))
            {
                Lay();
            }
        };
    }

    /// <summary>Whether they are below each other now, and whether there is room for only one.</summary>
    internal (bool IsBelow, bool IsAlone) Now => (_isBelow, _isAlone);

    /// <summary>They are in two rows, which takes room for two of them each way.</summary>
    internal bool IsGrid => _isGrid;

    /// <summary>Shows these panes, in this order.</summary>
    public void Show(IReadOnlyList<ChatPane> panes, ChatPane here)
    {
        foreach (var gone in Children.OfType<ChatPane>().Except(panes).ToList())
        {
            Children.Remove(gone);
        }

        foreach (var added in panes.Except(Children.OfType<ChatPane>()).ToList())
        {
            Children.Add(added);
        }

        while (_sizers.Count > panes.Count - 1)
        {
            Children.Remove(_sizers[^1]);
            _sizers.RemoveAt(_sizers.Count - 1);
        }

        while (_sizers.Count < panes.Count - 1)
        {
            var at = _sizers.Count;
            var sizer = new SplitSizer();
            sizer.DragStarted += (_, _) => Limit(at, isDragging: true);
            sizer.DragCompleted += (_, _) =>
            {
                Limit(at, isDragging: false);
                Keep(at);
            };
            sizer.Stepped += by => Step(at, by);
            sizer.LostKeyboardFocus += (_, _) => NameSizers();
            _sizers.Add(sizer);
            Children.Add(sizer);
        }

        (_panes, _here) = (panes, here);
        Lay();
        NameSizers();
    }

    private (bool IsBelow, bool IsAlone, bool IsGrid) Fit()
    {
        if (_panes.Count < 2 || ActualWidth <= 0 || ActualHeight <= 0)
        {
            return (_splits().IsBelow, false, _splits().IsGrid);
        }

        if (_splits().IsGrid && ActualWidth >= LeastWidth * 2 && ActualHeight >= LeastHeight * 2)
        {
            return (false, false, true);
        }

        var (isWide, isHigh) = (ActualWidth >= LeastWidth * _panes.Count, ActualHeight >= LeastHeight * _panes.Count);
        var isBelow = _splits().IsBelow ? isHigh || !isWide : !isWide;
        return (isBelow, !(isBelow ? isHigh : isWide), false);
    }

    private void Lay()
    {
        (_isBelow, _isAlone, _isGrid) = Fit();
        RowDefinitions.Clear();
        ColumnDefinitions.Clear();
        foreach (UIElement part in Children)
        {
            SetColumnSpan(part, 1);
            SetRowSpan(part, 1);
        }

        if (_isGrid)
        {
            LayGrid();
            return;
        }

        foreach (var (index, pane) in _panes.Index())
        {
            if (index > 0)
            {
                var sizer = _sizers[index - 1];
                sizer.Turn(_isBelow);
                sizer.Visibility = _isAlone ? Visibility.Collapsed : Visibility.Visible;
                Place(sizer, (2 * index) - 1, GridLength.Auto, 0);
            }

            // One that has focus stays seen until focus has moved on.
            pane.Visibility = _isAlone && pane != _here ? Visibility.Collapsed : Visibility.Visible;
            var isSeen = pane.Visibility == Visibility.Visible;
            Place(pane, 2 * index, isSeen ? new GridLength(pane.Split?.Share ?? 1, GridUnitType.Star) : new GridLength(0), isSeen && _panes.Count > 1 ? LeastSeen : 0);
        }
    }

    /// <summary>Two beside each other in each row. The last of three has its row for itself. One sizer is between the columns, and one between the rows.</summary>
    private void LayGrid()
    {
        var splits = _splits();
        void Column(double share) => ColumnDefinitions.Add(new ColumnDefinition { Width = share > 0 ? new GridLength(share, GridUnitType.Star) : GridLength.Auto, MinWidth = share > 0 ? LeastSeen : 0 });
        void Row(double share) => RowDefinitions.Add(new RowDefinition { Height = share > 0 ? new GridLength(share, GridUnitType.Star) : GridLength.Auto, MinHeight = share > 0 ? LeastSeen : 0 });
        Column(splits.All[0].Share);
        Column(0);
        Column(splits.All[1].Share);
        Row(splits.FirstRow);
        Row(0);
        Row(100 - splits.FirstRow);
        foreach (var (index, pane) in _panes.Index())
        {
            pane.Visibility = Visibility.Visible;
            SetColumn(pane, 2 * (index % 2));
            SetRow(pane, 2 * (index / 2));
            Order(pane, 2 * index);
        }

        if (_panes.Count == 3)
        {
            SetColumnSpan(_panes[2], 3);
        }

        foreach (var (index, sizer) in _sizers.Index())
        {
            sizer.Visibility = index < 2 ? Visibility.Visible : Visibility.Collapsed;
            sizer.Turn(isBelow: index == 1);
            Order(sizer, (2 * index) + 1);
        }

        SetColumn(_sizers[0], 1);
        SetRow(_sizers[0], 0);
        SetRowSpan(_sizers[0], _panes.Count == 3 ? 1 : 3);
        SetColumn(_sizers[1], 0);
        SetRow(_sizers[1], 1);
        SetColumnSpan(_sizers[1], 3);
    }

    /// <summary>Tab and screen readers go through them as they are on screen, also once they were swapped.</summary>
    private static void Order(UIElement part, int at)
    {
        KeyboardNavigation.SetTabIndex(part, at);
        SetZIndex(part, at);
    }

    private void Place(UIElement part, int at, GridLength size, double least)
    {
        Order(part, at);
        SetColumn(part, _isBelow ? 0 : at);
        SetRow(part, _isBelow ? at : 0);
        if (_isBelow)
        {
            RowDefinitions.Add(new RowDefinition { Height = size, MinHeight = least });
        }
        else
        {
            ColumnDefinitions.Add(new ColumnDefinition { Width = size, MinWidth = least });
        }
    }

    /// <summary>The mouse can't make those at both sides too small to read in. One that is smaller already doesn't grow by that.</summary>
    internal void Limit(int at, bool isDragging)
    {
        var isRows = _isGrid ? at == 1 : _isBelow;
        foreach (var index in _isGrid ? [0, 2] : new[] { 2 * at, (2 * at) + 2 })
        {
            if (isRows)
            {
                RowDefinitions[index].MinHeight = isDragging ? Math.Min(LeastHeight, RowDefinitions[index].ActualHeight) : LeastSeen;
            }
            else
            {
                ColumnDefinitions[index].MinWidth = isDragging ? Math.Min(LeastWidth, ColumnDefinitions[index].ActualWidth) : LeastSeen;
            }
        }
    }

    private void Keep(int at)
    {
        if (_isGrid)
        {
            var (first, second) = at == 1 ? (RowDefinitions[0].Height, RowDefinitions[2].Height) : (ColumnDefinitions[0].Width, ColumnDefinitions[2].Width);
            SizeGrid(at, 100 * first.Value / (first.Value + second.Value));
            NameSizers();
            return;
        }

        var sizes = _isBelow ? RowDefinitions.Select(r => r.Height) : ColumnDefinitions.Select(c => c.Width);
        _splits().Resize([.. sizes.Where((_, i) => i % 2 == 0).Select(s => s.Value)]);
        NameSizers();
    }

    /// <summary>Gives the first row, or those on the left, so many percent. What they have then.</summary>
    private int SizeGrid(int at, double percent)
    {
        var splits = _splits();
        if (at == 1)
        {
            splits.ResizeRows(percent);
            return (int)Math.Round(splits.FirstRow);
        }

        return splits.Resize(splits.All[0], (int)Math.Round(percent));
    }

    /// <summary>Gives the one before it five percent more or less, and takes them from the one after it.</summary>
    private void Step(int at, int by)
    {
        var splits = _splits();
        if (_isGrid)
        {
            _say($"{SizeGrid(at, (at == 1 ? splits.FirstRow : splits.PercentOf(splits.All[0])) + (5 * by))}%");
            Lay();
            return;
        }

        var sum = splits.All.Sum(s => s.Share);
        var shares = splits.All.Select(s => 100 * s.Share / sum).ToList();
        var both = shares[at] + shares[at + 1];
        if (both > 20)
        {
            shares[at] = Math.Clamp(Math.Round(shares[at]) + (5 * by), 10, both - 10);
            shares[at + 1] = both - shares[at];
            splits.Resize(shares);
            Lay();
        }

        _say($"{splits.PercentOf(splits.All[at])}%");
    }

    /// <summary>Their size is in the name for whoever comes to them. While one has focus, only what changes is said.</summary>
    private void NameSizers()
    {
        var splits = _splits();
        foreach (var (index, sizer) in _sizers.Index())
        {
            if (sizer.IsKeyboardFocused || index >= splits.All.Count)
            {
                continue;
            }

            if (_isGrid)
            {
                AutomationProperties.SetName(sizer, index == 1 ? $"Height of the first row, {Math.Round(splits.FirstRow)}%" : $"Width of the buffers on the left, {splits.PercentOf(splits.All[0])}%");
            }
            else
            {
                AutomationProperties.SetName(sizer, $"Size of {splits.All[index].Shown?.Title}, {splits.PercentOf(splits.All[index])}%");
            }
        }
    }
}

/// <summary>What is between two panes. Up and Left make the first one smaller, and Down and Right make it larger.</summary>
internal sealed class SplitSizer : GridSplitter
{
    public SplitSizer()
    {
        ResizeBehavior = GridResizeBehavior.PreviousAndNext;
        SetResourceReference(BackgroundProperty, Theme.Line);
        IsKeyboardFocusedChanged += (_, _) => SetResourceReference(BackgroundProperty, IsKeyboardFocused ? Theme.Text : Theme.Line);
    }

    /// <summary>The arrow keys want it so many steps on.</summary>
    public event Action<int>? Stepped;

    /// <summary>Enter was pressed on it.</summary>
    public event Action? Entered;

    public void Turn(bool isBelow)
    {
        ResizeDirection = isBelow ? GridResizeDirection.Rows : GridResizeDirection.Columns;
        (Width, Height) = isBelow ? (double.NaN, 6d) : (6d, double.NaN);
        (HorizontalAlignment, VerticalAlignment) = (HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        Cursor = isBelow ? Cursors.SizeNS : Cursors.SizeWE;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        var by = e.KeyboardDevice.Modifiers != ModifierKeys.None ? 0 : e.Key switch { Key.Left or Key.Up => -1, Key.Right or Key.Down => 1, _ => 0 };
        if (by != 0)
        {
            e.Handled = true;
            Stepped?.Invoke(by);
        }
        else if (e.Key == Key.Enter && Entered is not null)
        {
            e.Handled = true;
            Entered();
        }
    }
}
