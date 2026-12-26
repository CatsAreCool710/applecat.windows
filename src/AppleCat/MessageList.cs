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

using System.Collections.Specialized;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using AppleCat.Irc.Text;
using AppleCat.Core;
using FormattedText = AppleCat.Irc.Text.FormattedText;

namespace AppleCat;

/// <summary>A line of a conversation, with its colours, links and reactions.</summary>
internal sealed class MessageRow(MessageList list) : Row
{
    protected override string? RestingBackground => Item is ChatLine { IsMention: true } ? Theme.Mention : null;

    protected override UIElement Draw(object item)
    {
        var line = (ChatLine)item;
        var preferences = list.Preferences;
        Padding = new Thickness(8, preferences.IsCompact ? 0 : 3, 8, preferences.IsCompact ? 0 : 3);
        var body = new TextBlock { TextWrapping = TextWrapping.Wrap };
        if (preferences.Font.Length > 0)
        {
            body.FontFamily = new FontFamily(preferences.Font + ", Segoe UI");
        }

        if (line.IsChat)
        {
            DrawChat(body, line, preferences);
        }
        else
        {
            DrawEvent(body, line);
        }

        var time = preferences.ShownTime == TimePlace.None || line.ShownTime is not { Length: > 0 } shownTime ? null
            : Part(shownTime, Theme.Dim, new Thickness(preferences.ShownTime == TimePlace.After ? 8 : 0, 0, preferences.ShownTime == TimePlace.Before ? 8 : 0, 0));
        var whole = new DockPanel { LastChildFill = true };
        if (line.IsFirstUnread)
        {
            var mark = Part("New messages", Theme.AccentText, new Thickness(0, 2, 0, 2));
            mark.Padding = new Thickness(6, 1, 6, 1);
            mark.HorizontalAlignment = HorizontalAlignment.Left;
            mark.SetResourceReference(TextBlock.BackgroundProperty, Theme.Accent);
            mark.SetResourceReference(TextBlock.ForegroundProperty, Theme.AccentText);
            DockPanel.SetDock(mark, Dock.Top);
            whole.Children.Add(mark);
        }

        if (!line.Reactions.IsEmpty)
        {
            var reactions = Part(
                string.Join("   ", line.Reactions.Select(r => $"{r.Text} {Wording.Names(r.Nicks)}")), Theme.Dim, new Thickness(16, 1, 0, 1));
            DockPanel.SetDock(reactions, Dock.Bottom);
            whole.Children.Add(reactions);
        }

        if (time is not null)
        {
            DockPanel.SetDock(time, preferences.ShownTime == TimePlace.After ? Dock.Right : Dock.Left);
            whole.Children.Add(time);
        }

        if (line.From.Length > 0)
        {
            var from = Part(line.From, Theme.Dim, new Thickness(0, 0, 8, 0));
            DockPanel.SetDock(from, Dock.Left);
            whole.Children.Add(from);
        }

        whole.Children.Add(body);
        return whole;
    }

    private static TextBlock Part(string text, string color, Thickness margin)
    {
        var part = new TextBlock { Text = text, Margin = margin, TextWrapping = TextWrapping.Wrap };
        Tint(part, color);
        return part;
    }

    private static void DrawEvent(TextBlock body, ChatLine line)
    {
        body.Text = line.PlainText;
        Tint(body, line.Kind == LineKind.Error ? Theme.Error : Theme.Dim);
        if (line.Kind == LineKind.Day)
        {
            body.TextAlignment = TextAlignment.Center;
            body.FontWeight = FontWeights.SemiBold;
        }
        else if (line.Kind == LineKind.Error)
        {
            // Not by colour alone.
            body.FontWeight = FontWeights.SemiBold;
        }
    }

    private void DrawChat(TextBlock body, ChatLine line, Preferences preferences)
    {
        var inlines = body.Inlines;
        if (line.RepliesTo is { } original)
        {
            inlines.Add(Colored($"↪ {original.Sender}: {Wording.Shorten(original.PlainText)}", Theme.Dim));
            inlines.Add(new LineBreak());
        }

        var nick = new Run(line.Sender) { FontWeight = FontWeights.SemiBold };
        if (preferences.ColorsNicks && !Theme.IsContrast)
        {
            nick.Foreground = Brush(Readable.ForNick(line.Sender, Theme.TextBackground));
        }

        void AddBridge()
        {
            if (line.RelayedBy.Length > 0)
            {
                inlines.Add(Colored($" (via {line.RelayedBy})", Theme.Dim));
            }
        }

        if (line.Kind == LineKind.Action)
        {
            inlines.Add("• ");
            inlines.Add(nick);
            AddBridge();
            inlines.Add(" ");
        }
        else
        {
            if (line.Kind == LineKind.Notice)
            {
                inlines.Add(Colored("Notice from ", Theme.Dim));
            }

            inlines.Add(nick);
            AddBridge();
            if (line.OnlyFor.Length > 0 || line.IsPrivateInChannel)
            {
                inlines.Add(Colored(line.OnlyFor.Length > 0 ? $" (to {line.OnlyFor} only)" : " (to you only)", Theme.Dim));
            }

            if (line.IsNotEncrypted)
            {
                inlines.Add(Colored(" (not encrypted)", Theme.Dim));
            }

            inlines.Add(": ");
        }

        if (line.IsDeleted)
        {
            inlines.Add(new Run("deleted message") { FontStyle = FontStyles.Italic });
        }
        else
        {
            AddText(inlines, line, preferences);
        }

        var state = line.SendState switch
        {
            SendState.Sending => " (sending)",
            SendState.Failed => $" (not sent{(line.Trouble.Length > 0 ? ": " + line.Trouble : "")})",
            SendState.Unknown => " (may not have been sent)",
            _ => null,
        };
        if (state is not null)
        {
            inlines.Add(Colored(state, line.SendState == SendState.Sending ? Theme.Dim : Theme.Error));
        }
    }

    /// <summary>The text in pieces that look the same, cut again where links begin and end.</summary>
    private void AddText(InlineCollection inlines, ChatLine line, Preferences preferences)
    {
        var links = Links.Find(line.PlainText, list.Rules);
        var at = 0;
        var link = 0;
        Hyperlink? open = null;
        foreach (var span in FormattedText.Parse(line.Text))
        {
            var text = span.Text;
            while (text.Length > 0)
            {
                while (link < links.Length && links[link].Start + links[link].Length <= at)
                {
                    link++;
                    open = null;
                }

                var isInside = link < links.Length && links[link].Start <= at;
                var next = link >= links.Length ? int.MaxValue : isInside ? links[link].Start + links[link].Length : links[link].Start;
                var length = Math.Min(text.Length, next - at);
                var run = new Run(text[..length]);
                if (preferences.ShowsFormatting)
                {
                    Dress(run, span.Style);
                }

                if (isInside)
                {
                    if (open is null)
                    {
                        // Tab goes on to the message box. Links are in the menu of each message too.
                        open = new Hyperlink { Focusable = false, OverridesDefaultStyle = true, Cursor = Cursors.Hand };
                        open.TextDecorations = TextDecorations.Underline;
                        Tint(open, Theme.LinkText);
                        var target = links[link].Target;
                        open.Click += (_, _) => list.Open(target, line);
                        inlines.Add(open);
                    }

                    open.Inlines.Add(run);
                }
                else
                {
                    inlines.Add(run);
                }

                at += length;
                text = text[length..];
            }
        }
    }

    private static void Dress(Run run, TextStyle style)
    {
        if (style.Bold)
        {
            run.FontWeight = FontWeights.Bold;
        }

        if (style.Italic)
        {
            run.FontStyle = FontStyles.Italic;
        }

        if (style.Monospace)
        {
            run.FontFamily = new FontFamily("Cascadia Mono, Consolas");
        }

        if (style.Underline || style.Strikethrough)
        {
            var decorations = new TextDecorationCollection();
            if (style.Underline)
            {
                decorations.Add(TextDecorations.Underline);
            }

            if (style.Strikethrough)
            {
                decorations.Add(TextDecorations.Strikethrough);
            }

            run.TextDecorations = decorations;
        }

        if (Theme.IsContrast)
        {
            return;
        }

        var (front, back) = style.Reversed ? (style.Background, style.Foreground) : (style.Foreground, style.Background);
        if (style.Reversed && front is null && back is null)
        {
            run.SetResourceReference(TextElement.BackgroundProperty, Theme.Text);
            run.SetResourceReference(TextElement.ForegroundProperty, Theme.Back);
            return;
        }

        if (back is { } b)
        {
            var background = Readable.From(b);
            run.Background = Brush(background);
            run.Foreground = Brush(front is { } f ? Readable.From(f) : Readable.On(background, Theme.TextBackground));
        }
        else if (front is { } f)
        {
            run.Foreground = Brush(Readable.On(Theme.TextBackground, Readable.From(f)));
        }
    }

    private static Run Colored(string text, string color)
    {
        var run = new Run(text);
        Tint(run, color);
        return run;
    }

    /// <summary>Gives a colour, except in contrast themes, where text keeps that of its row.</summary>
    private static void Tint(DependencyObject text, string color)
    {
        if (Theme.IsContrast)
        {
            return;
        }

        if (text is TextElement element)
        {
            element.SetResourceReference(TextElement.ForegroundProperty, color);
        }
        else if (text is FrameworkElement block)
        {
            block.SetResourceReference(TextElement.ForegroundProperty, color);
        }
    }

    private static SolidColorBrush Brush(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}

/// <summary>
/// The messages of the open conversation. It follows new ones only while the end is in view and
/// nobody is reading in it: whoever reads back is never moved.
/// </summary>
internal sealed class MessageList : RowList
{
    private readonly Dictionary<Conversation, ChatLine> _places = [];
    private Conversation? _conversation;
    private ScrollViewer? _scroller;
    private bool _isFollowing = true;
    private bool _isScrollWaiting;

    public MessageList()
        : base("Messages")
    {
        // Typing a nick goes to their lines, though the time comes first in what is read.
        TextSearch.SetTextPath(this, nameof(ChatLine.Searched));
        IsKeyboardFocusWithinChanged += (_, _) =>
        {
            if (!IsKeyboardFocusWithin)
            {
                Dispatcher.BeginInvoke(DispatcherPriority.Input, OnFocusGone);
            }
        };
        PreviewMouseWheel += (_, e) => _isFollowing &= e.Delta < 0 || _scroller is not { ScrollableHeight: > 0 };
    }

    public Preferences Preferences { get; set; } = new();

    public Irc.Protocol.ServerRules Rules => _conversation?.Network.Rules ?? Irc.Protocol.ServerRules.Default;

    /// <summary>A link was clicked.</summary>
    public event Action<string, ChatLine>? LinkOpened;

    /// <summary>The user went past the top. True when they used the keyboard.</summary>
    public event Action<bool>? OlderWanted;

    public ChatLine? Selected => SelectedItem as ChatLine;

    /// <summary>Someone reads further up, so the oldest lines have to stay.</summary>
    public bool IsReadingAbove => _conversation is not null && (!_isFollowing || (IsKeyboardFocusWithin && SelectedIndex < Items.Count - 1));

    protected override object? RowToFocus => SelectedItem ?? (Items.Count > 0 ? Items[^1] : null);

    public void Open(string target, ChatLine line) => LinkOpened?.Invoke(target, line);

    public void Show(Conversation? conversation)
    {
        if (_conversation is { } old)
        {
            old.Lines.CollectionChanged -= OnLinesChanged;
            _places.Remove(old);
            if (Selected is { } line && SelectedIndex < Items.Count - 1)
            {
                _places[old] = line;
            }
        }

        _conversation = conversation;
        ItemsSource = conversation?.Lines;
        if (conversation is null)
        {
            return;
        }

        ShowName();
        conversation.Lines.CollectionChanged += OnLinesChanged;
        if (_places.Remove(conversation, out var place) && conversation.Lines.Contains(place))
        {
            _isFollowing = false;
            SelectedItem = place;
            ScrollIntoView(place);
        }
        else
        {
            GoToEnd();
        }
    }

    /// <summary>Names the list after its conversation.</summary>
    public void ShowName() => AutomationProperties.SetName(this, $"{_conversation?.Title} messages");

    /// <summary>A conversation was closed, so its place needn't be kept.</summary>
    public void Forget(Conversation conversation) => _places.Remove(conversation);

    /// <summary>Goes to the newest line and follows new ones again.</summary>
    public void GoToEnd()
    {
        _isFollowing = true;
        SelectedItem = null;
        ScrollToEnd();
    }

    /// <summary>Selects a line and shows it, wherever focus is.</summary>
    public void GoTo(ChatLine line)
    {
        _isFollowing = false;
        SelectedItem = line;
        ScrollIntoView(line);
        if (IsKeyboardFocusWithin)
        {
            FocusRow(line);
        }
    }

    /// <summary>
    /// Goes so many lines on without moving focus, and gives the line that is now selected. From
    /// nowhere it starts at the newest.
    /// </summary>
    public ChatLine? Step(int by)
    {
        if (Items.Count == 0)
        {
            return null;
        }

        var at = SelectedIndex < 0 ? Items.Count - 1 : Math.Clamp(SelectedIndex + by, 0, Items.Count - 1);
        var line = (ChatLine)Items[at]!;
        GoTo(line);
        _isFollowing = at == Items.Count - 1;
        return line;
    }

    /// <summary>Older lines came in above: what was on screen stays there.</summary>
    public void StayAt(ChatLine? line, int added)
    {
        if (line is null || added <= 0)
        {
            return;
        }

        if (IsKeyboardFocusWithin)
        {
            FocusRow(line);
        }
        else
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => _scroller?.ScrollToVerticalOffset(added));
        }
    }

    protected override DependencyObject GetContainerForItemOverride() => new MessageRow(this);

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        if (_scroller is not null)
        {
            _scroller.ScrollChanged -= OnScrolled;
        }

        _scroller = FindScroller(this);
        if (_scroller is not null)
        {
            _scroller.ScrollChanged += OnScrolled;
        }

        // A change of theme gives the list new parts, which start at the top.
        if (_isFollowing)
        {
            ScrollToEnd();
        }
        else if (SelectedItem is { } place)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => ScrollIntoView(place));
        }
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (!e.Handled && SelectedIndex <= 0 && Keyboard.Modifiers == ModifierKeys.None && e.Key is Key.Up or Key.PageUp)
        {
            e.Handled = true;
            OlderWanted?.Invoke(true);
        }
    }

    /// <summary>
    /// Focus went to another part of the window. Whoever was at the newest line comes back to what
    /// is newest then; whoever was further up comes back to where they were.
    /// </summary>
    private void OnFocusGone()
    {
        if (IsKeyboardFocusWithin || Keyboard.FocusedElement is not DependencyObject now || now is MenuItem or System.Windows.Controls.ContextMenu
            || Window.GetWindow(now) != Window.GetWindow(this))
        {
            return;
        }

        if (SelectedIndex == Items.Count - 1)
        {
            SelectedItem = null;
        }

        if (_isFollowing)
        {
            ScrollToEnd();
        }
    }

    private void OnLinesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Add && _isFollowing && e.NewStartingIndex >= Items.Count - 3 && MayScroll())
        {
            ScrollToEnd();
        }
    }

    /// <summary>With focus in the list, only as far as the focused row stays on screen.</summary>
    private bool MayScroll() =>
        !IsKeyboardFocusWithin || SelectedIndex < 0 || (_scroller is { } s && Items.Count - SelectedIndex < s.ViewportHeight - 2);

    private void ScrollToEnd()
    {
        if (_isScrollWaiting)
        {
            return;
        }

        // Once for however many lines came, after they were laid out.
        _isScrollWaiting = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            _isScrollWaiting = false;
            if (_isFollowing && Items.Count > 0 && MayScroll())
            {
                ScrollIntoView(Items[^1]);
            }
        });
    }

    private void OnScrolled(object sender, ScrollChangedEventArgs e)
    {
        // Lines being added isn't the user moving. How many rows fit changes all the time, as
        // rows differ in height, so that says nothing either.
        if (e.VerticalChange == 0 || e.ExtentHeightChange != 0)
        {
            if (_isFollowing && e.ViewportHeightChange < 0)
            {
                // There is less room now, for example because the message box grew.
                ScrollToEnd();
            }

            return;
        }

        _isFollowing = e.VerticalOffset + e.ViewportHeight >= e.ExtentHeight - 1;
        if (e.VerticalOffset == 0 && e.VerticalChange < 0 && e.ExtentHeight > e.ViewportHeight && !IsKeyboardFocusWithin)
        {
            OlderWanted?.Invoke(false);
        }
    }

    private static ScrollViewer? FindScroller(DependencyObject from)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(from); i++)
        {
            var child = VisualTreeHelper.GetChild(from, i);
            if ((child as ScrollViewer ?? FindScroller(child)) is { } found)
            {
                return found;
            }
        }

        return null;
    }
}
