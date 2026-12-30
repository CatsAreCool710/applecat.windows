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
using System.Collections.Specialized;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using AppleCat.Core;

namespace AppleCat;

/// <summary>
/// One row of a <see cref="RowList"/>. What it shows is drawn by the kind of row; what it is
/// called is the item's text, apart from any state that a screen reader reads separately.
/// </summary>
internal abstract class Row : ListBoxItem
{
    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    private sealed class Peer(Row owner) : ListBoxItemWrapperAutomationPeer(owner)
    {
        /// <summary>Its text is its name already.</summary>
        protected override List<AutomationPeer>? GetChildrenCore() => null;
    }

    private static readonly ControlTemplate Frame = MakeFrame();

    protected Row()
    {
        // The list's own look for selection, so that it is the same in every theme.
        OverridesDefaultStyle = true;
        Template = Frame;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        SetResourceReference(PaddingProperty, Theme.RowPadding);
        BorderThickness = new Thickness(4, 0, 0, 0);
        BorderBrush = System.Windows.Media.Brushes.Transparent;
        SetResourceReference(ForegroundProperty, Theme.Text);
        Background = System.Windows.Media.Brushes.Transparent;
    }

    public object? Item { get; private set; }

    public void Show(object item)
    {
        Hide();
        Item = item;
        if (item is INotifyPropertyChanged changing)
        {
            changing.PropertyChanged += OnItemChanged;
        }

        Update();
    }

    public void Hide()
    {
        if (Item is INotifyPropertyChanged changing)
        {
            changing.PropertyChanged -= OnItemChanged;
        }

        Item = null;
    }

    private static readonly ConditionalWeakTable<object, object> Reported = new();

    /// <summary>Draws the item again.</summary>
    public void Update()
    {
        if (Item is not null)
        {
            var text = Item.ToString() ?? "";
            AutomationProperties.SetName(this, ItemsControl.ItemsControlFromItemContainer(this) is RowList list ? list.SwitchName(Item) ?? text : text);
            try
            {
                Content = Draw(Item);
            }
#pragma warning disable CA1031 // Otherwise WPF tries to lay out the same row forever.
            catch (Exception error)
#pragma warning restore CA1031
            {
                if (Reported.TryAdd(Item, new object()))
                {
                    ErrorLog.Write(error);
                }

                Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap };
            }

            ShowSelection();
        }
    }

    /// <summary>What to show for an item.</summary>
    protected abstract UIElement Draw(object item);

    /// <summary>It has a bar at its side even when it isn't selected.</summary>
    protected virtual bool IsMarked => false;

    /// <summary>The background when it isn't selected, or null for none.</summary>
    protected virtual string? RestingBackground => null;

    /// <summary>Its parts have other colors when it is selected.</summary>
    protected virtual bool ChangesWhenSelected => false;

    protected override void OnSelected(RoutedEventArgs e)
    {
        base.OnSelected(e);
        ShowAgain();
    }

    protected override void OnUnselected(RoutedEventArgs e)
    {
        base.OnUnselected(e);
        ShowAgain();
    }

    private void ShowAgain()
    {
        if (ChangesWhenSelected && Item is not null)
        {
            Content = Draw(Item);
        }

        ShowSelection();
    }

    private void ShowSelection()
    {
        if (IsSelected)
        {
            SetResourceReference(BackgroundProperty, Theme.Selected);
        }
        else if (RestingBackground is { } name)
        {
            SetResourceReference(BackgroundProperty, name);
        }
        else
        {
            Background = System.Windows.Media.Brushes.Transparent;
        }

        // A bar at the side too, because the backgrounds alone are close to each other.
        if (IsSelected || IsMarked)
        {
            SetResourceReference(BorderBrushProperty, IsSelected && Theme.IsContrast ? Theme.SelectedText : IsSelected ? Theme.Accent : Theme.Text);
        }
        else
        {
            BorderBrush = System.Windows.Media.Brushes.Transparent;
        }

        // Contrast themes have a text colour of their own for what is selected.
        SetResourceReference(ForegroundProperty, IsSelected ? Theme.SelectedText : Theme.Text);
    }

    private void OnItemChanged(object? sender, PropertyChangedEventArgs e) => Update();

    private static ControlTemplate MakeFrame()
    {
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(BackgroundProperty));
        border.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(BorderBrushProperty));
        border.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(BorderThicknessProperty));
        border.SetValue(Border.PaddingProperty, new TemplateBindingExtension(PaddingProperty));
        var content = new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetValue(ContentPresenter.ContentProperty, new TemplateBindingExtension(ContentProperty));
        content.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        border.AppendChild(content);
        var template = new ControlTemplate(typeof(Row)) { VisualTree = border };
        template.Seal();
        return template;
    }
}

/// <summary>A row that is only its text.</summary>
internal sealed class TextRow : Row
{
    protected override UIElement Draw(object item) => new EmojiBlock { Shown = item.ToString() ?? "", TextWrapping = TextWrapping.Wrap };
}

/// <summary>Someone in the nick list: what they are, the nick, and what else there is to know.</summary>
internal sealed class PersonRow : Row
{
    private readonly Func<Preferences> _preferences;
    private readonly Func<Conversation?> _where;

    /// <param name="where">The conversation whose people the list has.</param>
    public PersonRow(Func<Preferences> preferences, Func<Conversation?> where)
    {
        _preferences = preferences;
        _where = where;
        NickCards.AddTo(this, () => where() is { } here && Item is Person person ? (here, person.Nick) : null, preferences);
    }

    protected override bool ChangesWhenSelected => true;

    protected override UIElement Draw(object item)
    {
        var person = (Person)item;
        var user = person.Member.User;
        var preferences = _preferences();
        var text = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis };
        if (_where()?.Network is { } network && Avatar.Inline(network.App.Avatars.Of(network, person.Nick), Math.Round(FontSize * 1.4)) is { } avatar)
        {
            text.Inlines.Add(avatar);
        }

        var (style, isColored) = (preferences.NickListRoles, preferences.ColorsRoles);
        var roles = RoleMark.Of(person.Status, user.IsServerOperator, user.IsBot);
        if (style is RoleStyle.Icons or RoleStyle.Signs)
        {
            foreach (var role in roles)
            {
                var color = isColored ? Theme.Chat(role.Color) : null;
                if (style == RoleStyle.Icons)
                {
                    text.Inlines.Add(Icons.Inline(Icons.Of(role.Role), Math.Round(FontSize), color, role.Name));
                }
                else if (role.Sign.Length > 0)
                {
                    var sign = new System.Windows.Documents.Run(role.Sign);
                    if (color is not null && !Theme.IsContrast)
                    {
                        sign.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty, color);
                    }

                    text.Inlines.Add(sign);
                }
            }
        }

        if (preferences.ShowsNickShapes)
        {
            var shape = new System.Windows.Documents.Run(ReadableColors.ShapeOf(person.Nick) + " ");
            ConversationColors.TintOwn(shape, _where()?.Network, person.Nick, preferences);
            text.Inlines.Add(shape);
        }

        var nick = new System.Windows.Documents.Run(person.Nick);

        // Whoever is away is told in words too, so a color of their own stays.
        if (!ConversationColors.TintOwn(nick, _where()?.Network, person.Nick, preferences) && user.IsAway && preferences.DimsAway && !IsSelected && !Theme.IsContrast)
        {
            nick.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty, Theme.Dim);
        }

        text.Inlines.Add(nick);
        var words = style switch { RoleStyle.Words => roles.Select(r => r.Name), RoleStyle.Signs => roles.Where(r => r.Sign.Length == 0).Select(r => r.Name), _ => [] };
        var more = string.Join(", ", user.IsAway ? words.Append(person.Away) : words);
        if (more.Length > 0)
        {
            var run = new System.Windows.Documents.Run($" ({more})");
            run.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty, IsSelected ? Theme.SelectedText : Theme.Dim);
            text.Inlines.Add(run);
        }

        if (person.Heading.Length > 0)
        {
            // Only seen, as each is read with their role.
            var heading = new TextBlock { Text = person.Heading, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 4, 0, 1), TextTrimming = TextTrimming.CharacterEllipsis };
            heading.SetResourceReference(TextBlock.ForegroundProperty, IsSelected ? Theme.SelectedText : Theme.Dim);
            return new StackPanel { Children = { heading, text } };
        }

        return text;
    }
}

/// <summary>
/// A list that stays quick with thousands of rows, because only those on screen exist. Focus goes
/// to a row, never to the list around it, and coming in from outside goes to the selected one.
/// </summary>
internal class RowList : ListBox
{
    private readonly Func<Row> _makeRow;
    private bool _isPlacingFocus;
    private object? _focused;

    public RowList(string name, Func<Row>? makeRow = null)
    {
        _makeRow = makeRow ?? (() => new TextRow());
        AutomationProperties.SetName(this, name);
        SetResourceReference(StyleProperty, typeof(ListBox));
        VirtualizingPanel.SetIsVirtualizing(this, true);
        VirtualizingPanel.SetScrollUnit(this, ScrollUnit.Pixel);
        VirtualizingPanel.SetVirtualizationMode(this, VirtualizationMode.Recycling);
        ScrollViewer.SetCanContentScroll(this, true);
        ScrollViewer.SetHorizontalScrollBarVisibility(this, ScrollBarVisibility.Disabled);
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        SetResourceReference(BackgroundProperty, Theme.Back);
        SetResourceReference(ForegroundProperty, Theme.Text);
        SetResourceReference(BorderBrushProperty, Theme.Line);
        PreviewGotKeyboardFocus += OnFocusComing;
    }

    /// <summary>
    /// Why there is nothing in it. While it has no rows, this is shown in the middle of it, and a
    /// screen reader has it with the name of the list, as there is no row to read.
    /// </summary>
    public string Empty
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                ShowWhyEmpty();
            }
        }
    }

    = "";

    private TextBlock? _why;

    private string WhyEmpty => Items.Count == 0 ? Empty : "";

    private void ShowWhyEmpty()
    {
        var why = WhyEmpty;
        if (why == (_why?.Text ?? ""))
        {
            return;
        }

        if (_why is null)
        {
            _why = new TextBlock { TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, IsHitTestVisible = false, Margin = new Thickness(12, 8, 12, 8) };
            _why.SetResourceReference(TextBlock.ForegroundProperty, Theme.Dim);
            AddVisualChild(_why);
        }

        _why.Text = why;
        _why.Visibility = why.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        InvalidateMeasure();
        UIElementAutomationPeer.FromElement(this)?.InvalidatePeer();
    }

    protected override int VisualChildrenCount => base.VisualChildrenCount + (_why is null ? 0 : 1);

    // The last one is on top.
    protected override System.Windows.Media.Visual GetVisualChild(int index) =>
        _why is not null && index == base.VisualChildrenCount ? _why : base.GetVisualChild(index);

    protected override Size MeasureOverride(Size constraint)
    {
        var size = base.MeasureOverride(constraint);
        if (_why is null)
        {
            return size;
        }

        _why.Measure(constraint);
        return new Size(Math.Max(size.Width, _why.DesiredSize.Width), Math.Max(size.Height, _why.DesiredSize.Height));
    }

    protected override Size ArrangeOverride(Size arrangeBounds)
    {
        var size = base.ArrangeOverride(arrangeBounds);
        if (_why is not null)
        {
            var height = Math.Min(_why.DesiredSize.Height, size.Height);
            _why.Arrange(new Rect(0, (size.Height - height) / 2, size.Width, height));
        }

        return size;
    }

    protected override void OnPreviewMouseWheel(MouseWheelEventArgs e)
    {
        base.OnPreviewMouseWheel(e);
        if (!e.Handled && ScrollViewer.GetCanContentScroll(this) && ChildOf<ScrollViewer>(this) is { ScrollableHeight: > 0 } scroll)
        {
            var lines = SystemParameters.WheelScrollLines;
            var step = lines < 0 ? scroll.ViewportHeight : lines * FontSize * FontFamily.LineSpacing;
            scroll.ScrollToVerticalOffset(scroll.VerticalOffset - (e.Delta / 120.0 * step));
            e.Handled = true;
        }
    }

    protected static T? ChildOf<T>(DependencyObject from)
        where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(from); i++)
        {
            var child = VisualTreeHelper.GetChild(from, i);
            if ((child as T ?? ChildOf<T>(child)) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    /// <summary>
    /// A place in a list that is filled with <see cref="Refill"/>. What it holds can change while it
    /// stays, and with it the row on screen, focus, and what a screen reader is at.
    /// </summary>
    private sealed class Holder(object key, object value) : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        public object Key { get; } = key;

        public WeakReference<ItemPeer>? Switch { get; set; }

        public object Value
        {
            get;
            set
            {
                if (!field.Equals(value))
                {
                    var previous = field;
                    field = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Value)));
                    if (Switch?.TryGetTarget(out var peer) == true)
                    {
                        peer.Changed(previous, value);
                    }
                }
            }
        }

        = value;

        public override string? ToString() => Value.ToString();
    }

    /// <summary>The selected one of what the list was given.</summary>
    public new object? SelectedItem
    {
        get => ValueOf(base.SelectedItem);
        set => base.SelectedItem = HolderOf(value);
    }

    /// <summary>Everything that is selected, in the order of the list.</summary>
    public IReadOnlyList<T> SelectedRows<T>() => SelectionMode == SelectionMode.Single || SelectedItems.Count < 2
        ? [.. new[] { SelectedItem }.OfType<T>()]
        : [.. SelectedItems.Cast<object>().ToHashSet() is var chosen ? Items.Cast<object>().Where(chosen.Contains).Select(ValueOf).OfType<T>() : []];

    /// <summary>The row with focus, which with several selected can be another than the first of them.</summary>
    protected object? FocusedItem => _focused is { } at && Items.Contains(at) ? ValueOf(at) : SelectedItem;

    /// <summary>What the list was given.</summary>
    public IEnumerable<T> Rows<T>() => Items.Cast<object>().Select(ValueOf).OfType<T>();

    /// <summary>
    /// Shows other rows, or the same ones changed. Those with the same key stay where the user may
    /// be, so focus never leaves them. When the row with focus is gone, focus goes to the next.
    /// Lists that change while they are shown are filled with this, and not with ItemsSource.
    /// </summary>
    public void Refill<T>(IReadOnlyList<T> rows, Func<T, object> keyOf)
        where T : class
    {
        var at = SelectedIndex;
        if (ItemsSource is not ObservableCollection<Holder> held)
        {
            ItemsSource = new ObservableCollection<Holder>(rows.Select(r => new Holder(keyOf(r), r)));
        }
        else
        {
            var keys = rows.Select(keyOf).ToHashSet();
            if (IsKeyboardFocusWithin && base.SelectedItem is Holder here && !keys.Contains(here.Key))
            {
                // Before it goes, or focus would be nowhere for a moment and a screen reader would tell of the window.
                FocusRow(held.Skip(at + 1).Concat(held.Take(at).Reverse()).FirstOrDefault(h => keys.Contains(h.Key)));
            }

            for (var i = held.Count - 1; i >= 0; i--)
            {
                if (!keys.Contains(held[i].Key))
                {
                    held.RemoveAt(i);
                }
            }

            for (var i = 0; i < rows.Count; i++)
            {
                var key = keyOf(rows[i]);
                var from = i;
                while (from < held.Count && !held[from].Key.Equals(key))
                {
                    from++;
                }

                if (from == held.Count)
                {
                    held.Insert(i, new Holder(key, rows[i]));
                    continue;
                }

                if (from != i)
                {
                    held.Move(from, i);
                }

                held[i].Value = rows[i];
            }

            while (held.Count > rows.Count)
            {
                held.RemoveAt(held.Count - 1);
            }
        }

        if (SelectedIndex < 0 && rows.Count > 0)
        {
            SelectedIndex = Math.Clamp(at, 0, rows.Count - 1);
        }
    }

    private static object? ValueOf(object? item) => item is Holder holder ? holder.Value : item;

    private object? HolderOf(object? value) =>
        value is not (null or Holder) && ItemsSource is ObservableCollection<Holder> held ? held.FirstOrDefault(h => h.Value.Equals(value)) : value;

    /// <summary>Enter was pressed on a row, or it was double-clicked.</summary>
    public event Action<object>? Chosen;

    private Func<object, (string Name, bool IsOn)>? _switch;
    private Action? _turn;

    /// <summary>Space and a screen reader's Toggle both turn the selected item on or off.</summary>
    public void Switches<T>(Func<T, (string Name, bool IsOn)> read, Action turn)
    {
        _switch = item => read((T)item);
        _turn = turn;
    }

    internal string? SwitchName(object item) => _switch?.Invoke(ValueOf(item)!).Name;

    internal Action<AutomationPeer, ToggleState, ToggleState> ReportSwitch { get; set; } =
        static (peer, before, after) => peer.RaisePropertyChangedEvent(TogglePatternIdentifiers.ToggleStateProperty, before, after);

    /// <summary>The row to go to when focus comes from outside.</summary>
    protected virtual object? RowToFocus => SelectedItem ?? (Items.Count > 0 ? Items[0] : null);

    /// <summary>Puts focus on the selected row, or on the list when it is empty.</summary>
    public void FocusRow() => FocusRow(RowToFocus);

    public void FocusRow(object? item)
    {
        _isPlacingFocus = true;
        try
        {
            if (item is null)
            {
                Focus();
                return;
            }

            item = HolderOf(item) ?? item;
            if (SelectedItems.Count > 1)
            {
                UnselectAll();
            }

            base.SelectedItem = item;

            // Right after rows came in, scrolling is put off until they are made. The row would be
            // missing then, and focus stay with one that is far away.
            UpdateLayout();
            var row = ItemContainerGenerator.ContainerFromItem(item) as Row;
            for (var i = 0; i < 3 && (i == 0 || row is null); i++)
            {
                ScrollIntoView(item);
                UpdateLayout();
                row = ItemContainerGenerator.ContainerFromItem(item) as Row;
            }

            if (row is not null)
            {
                if (SelectionMode != SelectionMode.Single)
                {
                    // Selecting on with Shift starts here, and not where the arrow keys last were.
                    AnchorItem = item;
                }

                row.Focus();
            }
            else
            {
                Focus();
            }
        }
        finally
        {
            _isPlacingFocus = false;
        }
    }

    /// <summary>Draws every row on screen again, after colours or sizes changed.</summary>
    public virtual void Redraw()
    {
        for (var i = 0; i < Items.Count; i++)
        {
            if (ItemContainerGenerator.ContainerFromIndex(i) is Row row)
            {
                row.Update();
            }
        }
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    protected override DependencyObject GetContainerForItemOverride()
    {
        var row = _makeRow();
        if (row is not MessageRow)
        {
            // Messages have a spacing of their own.
            row.SetResourceReference(MinHeightProperty, Theme.Target);
        }

        return row;
    }

    protected override bool IsItemItsOwnContainerOverride(object item) => item is Row;

    protected override void PrepareContainerForItemOverride(DependencyObject element, object item)
    {
        base.PrepareContainerForItemOverride(element, item);
        ((Row)element).Show(item);
    }

    protected override void ClearContainerForItemOverride(DependencyObject element, object item)
    {
        ((Row)element).Hide();
        base.ClearContainerForItemOverride(element, item);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Enter && e.KeyboardDevice.Modifiers == ModifierKeys.None && FocusedItem is { } item)
        {
            e.Handled = true;
            Choose(item);
            return;
        }

        if (e.Key == Key.Space && e.KeyboardDevice.Modifiers == ModifierKeys.None && _turn is not null && SelectedItem is not null)
        {
            e.Handled = true;
            _turn();
            return;
        }

        base.OnKeyDown(e);
    }

    protected override void OnMouseDoubleClick(MouseButtonEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        if (e.ChangedButton == MouseButton.Left && SelectedItem is { } item && RowAt(e.OriginalSource) is not null)
        {
            Choose(item);
        }
    }

    protected virtual void Choose(object item) => Chosen?.Invoke(item);

    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnGotKeyboardFocus(e);
        _focused = (e.NewFocus as Row)?.Item;
    }

    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnLostKeyboardFocus(e);

        // To nowhere means that another program came to the front, and focus will be back.
        if (e.NewFocus is not null && RowAt(e.NewFocus) is null)
        {
            _focused = null;
        }
    }

    /// <summary>
    /// When the row with focus goes away, focus goes to the one that took its place. WPF would
    /// drop it, and the keyboard would do nothing.
    /// </summary>
    protected override void OnItemsChanged(NotifyCollectionChangedEventArgs e)
    {
        base.OnItemsChanged(e);
        ShowWhyEmpty();
        if (_focused is not { } gone || !(e.Action == NotifyCollectionChangedAction.Reset || e.OldItems?.Contains(gone) == true))
        {
            return;
        }

        var index = e.OldStartingIndex;
        _focused = null;
        _isFocusOwed = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            var instead = _instead;
            (_isFocusOwed, _instead) = (false, null);
            if (!IsVisible || Window.GetWindow(this) is not { IsActive: true }
                || (instead is null && Keyboard.FocusedElement is Row { Item: { } now } && Items.Contains(now)))
            {
                return;
            }

            if (instead is not null && Items.Contains(instead))
            {
                FocusRow(instead);
                return;
            }

            // Someone whose place in the order changed was only taken out for a moment.
            FocusRow(Items.Contains(gone) ? gone : index >= 0 && Items.Count > 0 ? Items[Math.Min(index, Items.Count - 1)] : RowToFocus);
        });
    }

    private bool _isFocusOwed;
    private object? _instead;

    /// <summary>
    /// Keeps the user at an item after others came or went, if they are in the list. That is also
    /// so when the row they were at has just gone, and focus with it.
    /// </summary>
    protected bool KeepAt(object item)
    {
        if (_isFocusOwed)
        {
            _instead = item;
        }
        else if (IsKeyboardFocusWithin)
        {
            FocusRow(item);
        }
        else
        {
            return false;
        }

        return true;
    }

    /// <summary>The row that part of the screen belongs to.</summary>
    internal static Row? RowAt(object? source)
    {
        var at = source as DependencyObject;
        while (at is not null and not Row)
        {
            // Text inside a line isn't a visual, so its parent has to be found the other way.
            at = at is System.Windows.Media.Visual ? System.Windows.Media.VisualTreeHelper.GetParent(at) : LogicalTreeHelper.GetParent(at);
        }

        return at as Row;
    }

    private void OnFocusComing(object sender, KeyboardFocusChangedEventArgs e)
    {
        // A click goes where it was aimed, and coming back to the window goes where focus was.
        if (_isPlacingFocus || e.OldFocus is null || InputManager.Current.MostRecentInputDevice is not KeyboardDevice
            || (e.OldFocus is DependencyObject old && IsAncestorOfAny(old)))
        {
            return;
        }

        var wanted = RowToFocus;
        if (wanted is null)
        {
            return;
        }

        if (e.NewFocus is Row row && ReferenceEquals(ValueOf(row.Item), ValueOf(wanted)))
        {
            // Before it has focus, or a screen reader says that it isn't selected.
            SelectedItem = wanted;
            return;
        }

        e.Handled = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () => FocusRow(wanted));
    }

    private bool IsAncestorOfAny(DependencyObject element) =>
        ReferenceEquals(element, this) || (element is System.Windows.Media.Visual visual && IsAncestorOf(visual));

    private sealed class Peer(RowList owner) : ListBoxAutomationPeer(owner)
    {
        protected override string GetNameCore() => owner.WhyEmpty is { Length: > 0 } why ? $"{base.GetNameCore()}: {why}" : base.GetNameCore();

        protected override string GetAccessKeyCore() => Fields.Keys(base.GetAccessKeyCore());

        protected override ItemAutomationPeer CreateItemAutomationPeer(object item)
        {
            var peer = new ItemPeer(item, this, owner);
            if (owner._switch is not null && item is Holder held)
            {
                held.Switch = new WeakReference<ItemPeer>(peer);
            }

            return peer;
        }
    }

    /// <summary>
    /// What a row is to a screen reader: an item, or what divides them. The arrow keys go to both,
    /// but only items count when it says which one of how many it is.
    /// </summary>
    private sealed class ItemPeer(object item, Peer peer, RowList owner) : ListBoxItemAutomationPeer(item, peer), IToggleProvider
    {
        public override object? GetPattern(PatternInterface patternInterface) =>
            patternInterface == PatternInterface.Toggle && owner._switch is not null ? this : base.GetPattern(patternInterface);

        protected override string GetNameCore() => owner.SwitchName(Item) ?? base.GetNameCore();

        private ToggleState State(object value) => owner._switch!(value).IsOn ? ToggleState.On : ToggleState.Off;

        ToggleState IToggleProvider.ToggleState => State(ValueOf(Item) ?? throw new ElementNotAvailableException());

        void IToggleProvider.Toggle()
        {
            if (!owner.IsEnabled)
            {
                throw new ElementNotEnabledException();
            }

            var at = owner.Items.IndexOf(Item);
            if (at < 0 || owner._turn is null)
            {
                throw new ElementNotAvailableException();
            }

            owner.SelectedIndex = at;
            owner._turn();
        }

        public void Changed(object previous, object current)
        {
            var before = State(previous);
            var after = State(current);
            if (before != after)
            {
                owner.ReportSwitch(this, before, after);
            }
        }

        protected override AutomationControlType GetAutomationControlTypeCore() =>
            owner.IsSeparator(Item) ? AutomationControlType.Separator : base.GetAutomationControlTypeCore();

        protected override string GetClassNameCore() => owner.IsSeparator(Item) ? nameof(Separator) : base.GetClassNameCore();

        protected override int GetPositionInSetCore()
        {
            if (owner.IsSeparator(Item))
            {
                return -1;
            }

            var position = 0;
            foreach (var one in owner.Items)
            {
                position += owner.IsSeparator(one) ? 0 : 1;
                if (ReferenceEquals(one, Item))
                {
                    return position;
                }
            }

            return -1;
        }

        protected override int GetSizeOfSetCore() => owner.IsSeparator(Item) ? -1 : owner.Items.Cast<object>().Count(i => !owner.IsSeparator(i));
    }

    /// <summary>It only divides the rows around it, and is none that something can be done with.</summary>
    protected virtual bool IsSeparator(object item) => false;
}
