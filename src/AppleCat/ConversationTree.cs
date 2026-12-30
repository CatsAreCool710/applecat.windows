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
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using AppleCat.Core;

namespace AppleCat;

/// <summary>A network or conversation in the tree. Its name says what is unread in it.</summary>
internal sealed class ConversationNode : TreeViewItem
{
    // The whole name, including the count, is on the tree item already.
    private sealed class Part : EmojiBlock
    {
        protected override AutomationPeer? OnCreateAutomationPeer() => null;
    }

    private readonly Part _name = new() { TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly Part _count = new() { Margin = new Thickness(0, 0, 6, 0), FontWeight = FontWeights.Bold };

    private readonly Border _mark = ConversationColors.MakeMark();
    private readonly Border _icon = new() { Margin = new Thickness(0, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center };

    /// <summary>An outline around the name alone. The usual one would go around everything below it too.</summary>
    private readonly Border _frame = new() { BorderThickness = new Thickness(2), BorderBrush = System.Windows.Media.Brushes.Transparent, Padding = new Thickness(2, 0, 2, 0) };

    public ConversationNode(Conversation conversation)
    {
        Conversation = conversation;
        SetResourceReference(StyleProperty, typeof(TreeViewItem));
        IsExpanded = true;
        // The count goes first, so that no name is too long for it.
        _frame.Child = new StackPanel { Orientation = Orientation.Horizontal, Children = { _mark, _count, _icon, _name } };
        _frame.SetResourceReference(MinHeightProperty, Theme.Target);
        Header = _frame;
        conversation.PropertyChanged += OnChanged;
        if (conversation.Kind != ConversationKind.Window)
        {
            conversation.Network.PropertyChanged += OnChanged;
        }

        Update();
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    private sealed class Peer(ConversationNode owner) : TreeViewItemAutomationPeer(owner)
    {
        // The item itself expands and collapses. Its arrow isn't another button to visit.
        protected override List<AutomationPeer>? GetChildrenCore() =>
            base.GetChildrenCore()?.FindAll(c => c.GetAutomationControlType() == AutomationControlType.TreeItem);
    }

    public Conversation Conversation { get; }

    /// <summary>How wide it is with all of its name.</summary>
    public double WidthOfName
    {
        get
        {
            _frame.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var width = _frame.DesiredSize.Width;
            _frame.InvalidateMeasure();
            return width;
        }
    }

    /// <summary>The settings or colors changed.</summary>
    public void Redraw() => Update();

    /// <summary>What is shown after the name of a conversation that one can't talk in, or whose other side isn't there: " (not joined)", or nothing.</summary>
    internal static string StateOf(Conversation c) => c.Kind == ConversationKind.Server
        ? c.Network.IsConnected ? "" : $" ({Wording.State(c.Network.State).ToLowerInvariant()})"
        : (c.Kind == ConversationKind.Channel && !c.IsIn ? " (not joined)" : c.IsOnline == false ? " (offline)" : c.Away is not null ? " (away)" : "") + (c.Encryption is { Length: > 0 } encryption ? $" ({encryption})" : "");

    protected override void OnExpanded(RoutedEventArgs e)
    {
        base.OnExpanded(e);
        Update();
    }

    protected override void OnCollapsed(RoutedEventArgs e)
    {
        base.OnCollapsed(e);
        Update();
    }

    protected override void OnItemsChanged(NotifyCollectionChangedEventArgs e)
    {
        base.OnItemsChanged(e);
        if (!IsExpanded)
        {
            Update();
        }
    }

    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnGotKeyboardFocus(e);
        if (e.NewFocus == this)
        {
            _frame.SetResourceReference(Border.BorderBrushProperty, Theme.Text);
        }
    }

    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnLostKeyboardFocus(e);
        _frame.BorderBrush = System.Windows.Media.Brushes.Transparent;
    }

    public void Release()
    {
        Conversation.PropertyChanged -= OnChanged;
        if (Conversation.Kind != ConversationKind.Window)
        {
            Conversation.Network.PropertyChanged -= OnChanged;
        }
    }

    private void OnChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is "" or nameof(Conversation.Spoken) or nameof(Conversation.IsMuted) or nameof(ChatNetwork.State) or nameof(ChatNetwork.Title))
        {
            Update();
        }
    }

    private void Update()
    {
        var c = Conversation;

        // While its buffers are put away, a network tells what is new in them.
        List<Conversation> away = IsExpanded ? [] : [.. Items.OfType<ConversationNode>().Select(n => n.Conversation)];
        var (unread, mentions) = (c.Unread + away.Sum(a => a.Unread), c.Mentions + away.Sum(a => a.Mentions));
        var activity = away.Select(a => a.Activity).Append(c.Activity).Max();
        var isMore = unread > c.Unread;
        AutomationProperties.SetName(this, c.Spoken + (isMore ? $", in its buffers {Wording.New(mentions - c.Mentions, unread - c.Unread)}" : ""));
        _name.Shown = (c.Kind == ConversationKind.Server ? c.Network.Title : c.Name) + StateOf(c);
        _name.ToolTip = _name.Shown;
        _name.FontWeight = unread > 0 ? FontWeights.Bold : FontWeights.Normal;
        _icon.Child = c.Kind == ConversationKind.Server ? Avatar.Of(c.Network.App.Avatars.OfNetwork(c.Network), Math.Round(FontSize * 1.2)) : null;
        _icon.Child ??= c.Network.App.Preferences.ShowsIcons ? Icons.Make(Icons.Of(c.Kind), Math.Round(FontSize * 0.9), Theme.Dim) : null;
        _icon.Visibility = _icon.Child is null ? Visibility.Collapsed : Visibility.Visible;
        _count.Text = unread == 0 ? "" : mentions > 0 ? $"{unread} @" : $"{unread}";
        ConversationColors.ShowMark(_mark, c);
        foreach (var text in new[] { _name, _count })
        {
            if (!ConversationColors.Tint(text, c, activity))
            {
                text.ClearValue(TextBlock.ForegroundProperty);
            }
        }

        if (Parent is ConversationNode { IsExpanded: false } network)
        {
            network.Update();
        }
    }
}

/// <summary>
/// Every network with its conversations. Moving through it only looks: Enter or a click opens,
/// so passing a conversation doesn't mark it as read.
/// </summary>
internal sealed partial class ConversationTree : TreeView
{
    private readonly Dictionary<Conversation, ConversationNode> _nodes = [];
    private readonly ChatApp _app;

    public ConversationTree(ChatApp app)
    {
        _app = app;
        AutomationProperties.SetName(this, "Buffers");
        SetResourceReference(StyleProperty, typeof(TreeView));
        foreach (var network in app.Networks)
        {
            Add(network);
        }

        foreach (var window in app.Windows)
        {
            Items.Add(Make(window));
        }

        app.Networks.CollectionChanged += OnNetworksChanged;
        app.Windows.CollectionChanged += OnWindowsChanged;
        IsKeyboardFocusWithinChanged += (_, _) =>
        {
            if (!IsKeyboardFocusWithin)
            {
                Filter();
                SelectCurrent();
            }
        };
        Loaded += (_, _) => SelectCurrent();
    }

    /// <summary>How wide the list has to be for the longest name that is open in it.</summary>
    public double WidestName
    {
        get
        {
            static double Of(ItemsControl items, double indent) => items.Items.OfType<ConversationNode>()
                .Select(n => Math.Max(n.WidthOfName + indent, n.IsExpanded ? Of(n, indent + 19) : 0)).DefaultIfEmpty().Max();
            return Of(this, 19) + 30;
        }
    }

    /// <summary>Conversations were added or removed.</summary>
    public event Action? Changed;

    /// <summary>The conversation that is in the window with the tree.</summary>
    public Conversation? Shown
    {
        get;
        set
        {
            field = value;
            Filter();
            SelectCurrent();
        }
    }

    /// <summary>A conversation was chosen, with Enter or a click.</summary>
    public event Action<Conversation>? Chosen;

    /// <summary>The settings or colors changed.</summary>
    public void Redraw()
    {
        Filter();
        foreach (var node in _nodes.Values)
        {
            node.Redraw();
        }
    }

    /// <summary>Whether it is in the list: what the user wants to see there.</summary>
    private static bool Has(Conversation conversation) => conversation is { IsListed: true, IsInList: true };

    /// <summary>
    /// Quiet ones go, and those with something new come, when the user wants only them. While the
    /// keyboard is in the list, nothing goes from under it.
    /// </summary>
    public void Filter()
    {
        foreach (var network in _app.Networks)
        {
            if (!_nodes.TryGetValue(network.Server, out var top))
            {
                continue;
            }

            foreach (var conversation in network.Conversations.Skip(1).ToList())
            {
                Filter(top, conversation);
            }
        }
    }

    private void Filter(ConversationNode top, Conversation conversation)
    {
        var isWanted = Has(conversation);
        if (isWanted == _nodes.ContainsKey(conversation))
        {
            return;
        }

        if (isWanted)
        {
            Insert(top, conversation);
        }
        else if (!conversation.IsListed || !IsKeyboardFocusWithin)
        {
            Remove(top, conversation, movesFocus: true);
        }
    }

    public Conversation? Selected => (SelectedItem as ConversationNode)?.Conversation;

    public void FocusSelected()
    {
        if (SelectedItem is ConversationNode node)
        {
            node.Focus();
        }
        else if (Items.Count > 0)
        {
            ((ConversationNode)Items[0]!).Focus();
        }
        else
        {
            Focus();
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key is Key.Enter or Key.Space && e.KeyboardDevice.Modifiers == ModifierKeys.None && Selected is { } chosen)
        {
            e.Handled = true;
            Chosen?.Invoke(chosen);
            return;
        }

        base.OnKeyDown(e);
    }

    private readonly FirstLetters _letters = new();

    /// <summary>The first letters of a name go to it, among all that are open in the tree.</summary>
    protected override void OnTextInput(TextCompositionEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnTextInput(e);
        if (e.Handled || string.IsNullOrWhiteSpace(e.Text) || e.Text.Any(char.IsControl))
        {
            return;
        }

        static IEnumerable<ConversationNode> Open(ItemsControl of) =>
            of.Items.OfType<ConversationNode>().SelectMany(n => n.IsExpanded ? Open(n).Prepend(n) : [n]);
        List<ConversationNode> all = [.. Open(this)];
        var at = _letters.Find(e.Text, [.. all.Select(n => n.Conversation.Title)], all.FindIndex(n => n.IsSelected), Environment.TickCount64);
        e.Handled = true;
        if (at >= 0)
        {
            all[at].Focus();
            all[at].BringIntoView();
        }
    }

    /// <summary>The middle button was clicked on a conversation. The user can choose what that does.</summary>
    public event Action<Conversation>? MiddleClicked;

    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.ChangedButton == MouseButton.Middle && NodeAt(e.OriginalSource) is { Conversation: { } conversation })
        {
            e.Handled = true;
            MiddleClicked?.Invoke(conversation);
        }
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (NodeAt(e.OriginalSource) is { } node)
        {
            Chosen?.Invoke(node.Conversation);
        }
    }

    protected override void OnPreviewMouseRightButtonDown(MouseButtonEventArgs e)
    {
        base.OnPreviewMouseRightButtonDown(e);
        if (NodeAt(e.OriginalSource) is { } node)
        {
            node.IsSelected = true;
        }
    }

    private static ConversationNode? NodeAt(object source)
    {
        var at = source as DependencyObject;
        while (at is not null and not ConversationNode)
        {
            if (at is ToggleButton)
            {
                // The arrow that opens and closes the branch.
                return null;
            }

            at = at is System.Windows.Media.Visual ? System.Windows.Media.VisualTreeHelper.GetParent(at) : LogicalTreeHelper.GetParent(at);
        }

        return at as ConversationNode;
    }

    private void SelectCurrent()
    {
        // Whoever moves through the tree keeps their place in it.
        if (!IsKeyboardFocusWithin && Shown is { } current && _nodes.TryGetValue(current, out var node))
        {
            // Bringing a child into view would unfold its network.
            var visible = node.Parent is ConversationNode { IsExpanded: false } network ? network : node;
            visible.IsSelected = true;
            visible.BringIntoView();
        }
    }

    private void OnNetworksChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Move)
        {
            foreach (var moved in e.NewItems!.OfType<ChatNetwork>())
            {
                if (_nodes.TryGetValue(moved.Server, out var node))
                {
                    var focused = node.IsKeyboardFocusWithin ? Keyboard.FocusedElement : null;
                    Items.Remove(node);
                    Items.Insert(_app.Networks.TakeWhile(n => n != moved).Count(n => _nodes.ContainsKey(n.Server)), node);
                    focused?.Focus();
                }
            }

            SelectCurrent();
            Changed?.Invoke();
            return;
        }

        foreach (var network in e.OldItems?.OfType<ChatNetwork>() ?? [])
        {
            network.PropertyChanged -= OnNetworkChanged;
            Hide(network);
        }

        foreach (var network in e.NewItems?.OfType<ChatNetwork>() ?? [])
        {
            Add(network);
        }
    }

    /// <summary>The user's own windows come after the networks.</summary>
    private void OnWindowsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Move)
        {
            var moved = _nodes[(Conversation)e.NewItems![0]!];
            var isFocused = moved.IsKeyboardFocusWithin;
            Items.Remove(moved);
            Items.Insert(Items.Count - _app.Windows.Count + 1 + e.NewStartingIndex, moved);
            if (isFocused)
            {
                moved.Focus();
            }

            SelectCurrent();
            Changed?.Invoke();
            return;
        }

        foreach (var window in e.OldItems?.OfType<Conversation>() ?? [])
        {
            var node = _nodes[window];
            var hadFocus = node.IsKeyboardFocusWithin;
            var index = Items.IndexOf(node);
            Items.Remove(node);
            Forget(window);
            if (hadFocus)
            {
                if (Items.Count > 0)
                {
                    ((ConversationNode)Items[Math.Min(index, Items.Count - 1)]!).Focus();
                }
                else
                {
                    Focus();
                }
            }
        }

        foreach (var window in e.NewItems?.OfType<Conversation>() ?? [])
        {
            Items.Add(Make(window));
        }
    }

    private void Add(ChatNetwork network)
    {
        network.PropertyChanged += OnNetworkChanged;
        if (network.IsListed)
        {
            Show(network);
        }
    }

    private void OnNetworkChanged(object? sender, PropertyChangedEventArgs e)
    {
        var network = (ChatNetwork)sender!;
        if (e.PropertyName != nameof(ChatNetwork.IsListed) || network.IsListed == _nodes.ContainsKey(network.Server))
        {
            return;
        }

        if (network.IsListed)
        {
            Show(network);
        }
        else
        {
            Hide(network);
        }
    }

    /// <summary>One of a network's own came into the list or left it, while the network stays.</summary>
    private void OnConversationChanged(object? sender, PropertyChangedEventArgs e)
    {
        var conversation = (Conversation)sender!;
        if (e.PropertyName is nameof(Conversation.IsListed) or nameof(Conversation.Spoken) or nameof(Conversation.Unread) or nameof(Conversation.IsPinned) or ""
            && conversation.Kind != ConversationKind.Server && _nodes.TryGetValue(conversation.Network.Server, out var top))
        {
            Filter(top, conversation);
        }
    }

    private void Hide(ChatNetwork network)
    {
        if (!_nodes.TryGetValue(network.Server, out var top))
        {
            return;
        }

        network.Conversations.CollectionChanged -= OnConversationsChanged;
        var hadFocus = top.IsKeyboardFocusWithin;
        var index = Items.IndexOf(top);
        Items.Remove(top);
        foreach (var conversation in network.Conversations)
        {
            conversation.PropertyChanged -= OnConversationChanged;
            Forget(conversation);
        }

        if (hadFocus)
        {
            ((UIElement?)(Items.Count > 0 ? (ConversationNode)Items[Math.Min(index, Items.Count - 1)]! : null) ?? this).Focus();
        }
    }

    /// <summary>In the order of the network's conversations. The network itself is the first, but isn't among its own children.</summary>
    private ConversationNode Insert(ConversationNode top, Conversation conversation, bool tells = true)
    {
        var made = Make(conversation, tells);
        top.Items.Insert(conversation.Network.Conversations.Skip(1).TakeWhile(c => c != conversation).Count(_nodes.ContainsKey), made);
        return made;
    }

    /// <summary>Takes one away, and gives whether the keyboard was at it.</summary>
    private bool Remove(ConversationNode top, Conversation conversation, bool movesFocus, bool tells = true)
    {
        if (!_nodes.TryGetValue(conversation, out var node))
        {
            return false;
        }

        var hadFocus = node.IsKeyboardFocusWithin;
        var index = top.Items.IndexOf(node);
        top.Items.Remove(node);
        Forget(conversation, tells);
        if (hadFocus && movesFocus)
        {
            // To its neighbor, so that focus doesn't fall out of the tree.
            (top.Items.Count > 0 ? (ConversationNode)top.Items[Math.Min(index, top.Items.Count - 1)]! : top).Focus();
        }

        return hadFocus;
    }

    private void Show(ChatNetwork network)
    {
        var top = Make(network.Server);
        foreach (var conversation in network.Conversations.Skip(1))
        {
            conversation.PropertyChanged += OnConversationChanged;
            if (Has(conversation))
            {
                top.Items.Add(Make(conversation));
            }
        }

        // In the order of the list of networks, whenever it comes up.
        Items.Insert(_app.Networks.TakeWhile(n => n != network).Count(n => _nodes.ContainsKey(n.Server)), top);
        network.Conversations.CollectionChanged += OnConversationsChanged;
    }

    private void OnConversationsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        var all = (ObservableCollection<Conversation>)sender!;
        var top = _nodes[all[0]];
        var isMove = e.Action == NotifyCollectionChangedAction.Move;
        var wasFocused = false;
        foreach (var conversation in e.OldItems?.OfType<Conversation>() ?? [])
        {
            conversation.PropertyChanged -= OnConversationChanged;
            wasFocused |= Remove(top, conversation, movesFocus: !isMove, tells: false);
        }

        foreach (var conversation in e.NewItems?.OfType<Conversation>() ?? [])
        {
            conversation.PropertyChanged += OnConversationChanged;
            if (!Has(conversation))
            {
                continue;
            }

            var made = Insert(top, conversation, tells: false);
            if (isMove && (wasFocused || (top.IsKeyboardFocusWithin && Shown == conversation)))
            {
                made.Focus();
            }
        }

        if (isMove)
        {
            SelectCurrent();
        }

        // Tabs and separate windows also need to know about buffers hidden by the filter.
        Changed?.Invoke();
    }

    private ConversationNode Make(Conversation conversation, bool tells = true)
    {
        if (tells)
        {
            Changed?.Invoke();
        }

        return _nodes[conversation] = new ConversationNode(conversation);
    }

    private void Forget(Conversation conversation, bool tells = true)
    {
        if (_nodes.Remove(conversation, out var node))
        {
            node.Release();
            if (tells)
            {
                Changed?.Invoke();
            }
        }
    }
}
