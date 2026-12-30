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
using System.Windows.Threading;
using AppleCat.Core;

namespace AppleCat;

/// <summary>
/// What can come next, shown above the message box while someone types. The keyboard stays in the
/// box: arrows choose, Tab or Enter uses the choice, and Escape puts it away. The choice is spoken,
/// since a screen reader follows the keyboard.
/// </summary>
internal sealed class Suggestions
{
    private const int Most = 50;

    private readonly ChatApp _app;
    private readonly Popup _popup;
    private readonly DockPanel _inside;
    private readonly ListBox _list = new() { Focusable = false, MaxHeight = 220, MinWidth = 260 };
    private readonly TextBlock _keys = new() { Margin = new Thickness(6, 4, 6, 4) };
    private readonly DispatcherTimer _pause = new() { Interval = TimeSpan.FromMilliseconds(700) };

    public Suggestions(ChatApp app, UIElement box)
    {
        _app = app;
        AutomationProperties.SetName(_list, "Suggestions");

        // Only the rows that fit are made. All of them took a tenth of a second for each letter.
        VirtualizingPanel.SetIsVirtualizing(_list, true);
        VirtualizingPanel.SetVirtualizationMode(_list, VirtualizationMode.Recycling);
        VirtualizingPanel.SetScrollUnit(_list, ScrollUnit.Pixel);
        VirtualizingPanel.SetCacheLength(_list, new VirtualizationCacheLength(0));
        ScrollViewer.SetCanContentScroll(_list, true);
        _list.ItemContainerStyle = new Style(typeof(ListBoxItem)) { Setters = { new Setter(UIElement.FocusableProperty, false) } };
        _list.ItemTemplate = EmojiBlock.Template();
        _list.PreviewMouseLeftButtonUp += (_, e) =>
        {
            if (ItemsControl.ContainerFromElement(_list, (DependencyObject)e.OriginalSource) is ListBoxItem item)
            {
                e.Handled = true;
                Clicked?.Invoke(_list.ItemContainerGenerator.IndexFromContainer(item));
            }
        };
        var inside = new DockPanel();
        DockPanel.SetDock(_keys, Dock.Bottom);
        inside.Children.Add(_keys);
        inside.Children.Add(_list);
        _popup = new Popup { PlacementTarget = box, Placement = PlacementMode.Top, StaysOpen = true, Child = new Border { BorderThickness = new Thickness(1), Child = inside } };
        inside.SetResourceReference(Panel.BackgroundProperty, Theme.Back);
        _keys.SetResourceReference(TextBlock.ForegroundProperty, Theme.Text);
        ((Border)_popup.Child).SetResourceReference(Border.BorderBrushProperty, Theme.Line);
        _list.SetResourceReference(Control.BackgroundProperty, Theme.Back);
        _list.SetResourceReference(Control.ForegroundProperty, Theme.Text);
        _inside = inside;
        Theme.Size(_inside, _app.Preferences.BoxSize);
        _pause.Tick += (_, _) =>
        {
            _pause.Stop();
            if (IsOpen && Chosen < 0)
            {
                Draw();
                _app.Announcer.Hint(Said(0, Keys));
            }
        };
    }

    /// <summary>One was clicked.</summary>
    public event Action<int>? Clicked;

    public Completion? Shown { get; private set; }

    public bool IsOpen => Shown is not null;

    /// <summary>The choice that the arrows went to, or -1 while they weren't used.</summary>
    public int Chosen => _isWaiting ? -1 : _list.SelectedIndex;

    /// <summary>What is shown isn't drawn yet.</summary>
    private bool _isWaiting;

    public void Show(Completion? found)
    {
        _pause.Stop();
        Shown = found;
        if (found is null)
        {
            _isWaiting = false;
            _popup.IsOpen = false;
            return;
        }

        // Letters that come quickly go first, and only what fits the last of them is drawn.
        if (!_isWaiting)
        {
            _isWaiting = true;
            _popup.Dispatcher.BeginInvoke(DispatcherPriority.Background, Draw);
        }

        if (_app.Preferences.SpeaksSuggestions)
        {
            _pause.Start();
        }
    }

    /// <summary>Draws what waits for it, if anything does.</summary>
    private void Draw()
    {
        if (_isWaiting && Shown is { } found)
        {
            Fill(found);
            _popup.IsOpen = true;
        }
    }

    internal DockPanel Fill(Completion found)
    {
        (Shown, _isWaiting) = (found, false);
        Theme.Size(_inside, _app.Preferences.BoxSize);
        _list.ItemsSource = Enumerable.Range(0, Math.Min(Most, found.Count)).Select(i =>
            found.About(i) is { Length: > 0 } about ? $"{found.Choices[i]}   {Wording.Shorten(about, 80)}" : found.Choices[i]).ToList();
        _list.SelectedIndex = -1;
        ShowKeys();
        return _inside;
    }

    public bool Hide()
    {
        var wasOpen = IsOpen;
        Show(null);
        return wasOpen;
    }

    /// <summary>Goes to the next choice or the one before, round at the ends.</summary>
    public bool Move(int step)
    {
        if (!IsOpen)
        {
            return false;
        }

        _pause.Stop();
        Draw();
        var count = _list.Items.Count;
        var isFirst = Chosen < 0;
        _list.SelectedIndex = Chosen < 0 ? step > 0 ? 0 : count - 1 : (Chosen + step + count) % count;
        _list.ScrollIntoView(_list.SelectedItem);
        ShowKeys();
        _app.Announcer.Answer(Said(Chosen, isFirst ? Keys : ""));
        return true;
    }

    /// <summary>What to press now, or nothing if that isn't wanted.</summary>
    private string Keys => _app.Preferences.TellsSuggestionKeys ? Wording.SuggestionKeys(_list.Items.Count, Chosen >= 0, _app.Preferences.EnterTakesSuggestion) : "";

    private void ShowKeys()
    {
        _keys.Text = Keys;
        _keys.Visibility = _keys.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private string Said(int index, string keys) => Wording.Suggestion(Shown!.Spoken(index).TrimStart('/'), index, _list.Items.Count, keys);
}
