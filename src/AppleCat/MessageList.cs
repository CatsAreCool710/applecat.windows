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
using AppleCat.Core;
using AppleCat.Irc.Text;
using FormattedText = AppleCat.Irc.Text.FormattedText;

namespace AppleCat;

/// <summary>A line of a conversation, with its colours, links and reactions.</summary>
internal sealed class MessageRow(MessageList list) : Row
{
    protected override bool IsMarked => Item is ChatLine { IsMention: true };

    protected override string? RestingBackground => Item is ChatLine { IsMention: true } ? Theme.Mention : null;

    protected override UIElement Draw(object item)
    {
        var line = (ChatLine)item;
        var preferences = list.Preferences;
        var isGrouped = preferences.Layout == MessageLayout.Grouped && line.Kind is LineKind.Message or LineKind.Notice;
        var space = preferences.Spacing switch { MessageSpacing.Tight => 0, MessageSpacing.Relaxed => 7, _ => 3 };
        Padding = new Thickness(8, isGrouped && line.IsContinued ? 0 : space, 8, space);
        var body = new TextBlock { TextWrapping = TextWrapping.Wrap };
        if (preferences.Font.Length > 0)
        {
            body.FontFamily = Theme.Family(preferences.Font);
        }

        if (preferences.LineHeight > 100)
        {
            body.LineHeight = list.FontSize * body.FontFamily.LineSpacing * preferences.LineHeight / 100;
        }

        var nick = new TextBlock { TextWrapping = TextWrapping.Wrap, FontFamily = body.FontFamily };
        if (line.IsChat)
        {
            DrawChat(body, line, preferences, isGrouped || preferences.Layout == MessageLayout.Columns ? nick : body);
        }
        else
        {
            DrawEvent(body, line, preferences);
        }

        var whole = new DockPanel { LastChildFill = true };
        if (preferences.HasBoldText)
        {
            TextElement.SetFontWeight(whole, FontWeights.Bold);
        }

        void Dock(UIElement part, Dock side)
        {
            DockPanel.SetDock(part, side);
            whole.Children.Add(part);
        }

        if (line.IsFirstUnread)
        {
            var mark = Part("New messages", Theme.AccentText, new Thickness(0, 2, 0, 2));
            mark.Padding = new Thickness(6, 1, 6, 1);
            mark.HorizontalAlignment = HorizontalAlignment.Left;
            mark.SetResourceReference(TextBlock.BackgroundProperty, Theme.Accent);
            mark.SetResourceReference(TextBlock.ForegroundProperty, Theme.AccentText);
            Dock(mark, System.Windows.Controls.Dock.Top);
        }

        if (!line.Reactions.IsEmpty)
        {
            Dock(Part(
                string.Join("   ", line.Reactions.Select(r => $"{r.Text} {Wording.Names(r.Nicks)}")), Theme.Dim, new Thickness(16, 1, 0, 1)), System.Windows.Controls.Dock.Bottom);
        }

        var time = Time(line, preferences);
        if (isGrouped)
        {
            if (!line.IsContinued)
            {
                var head = new StackPanel { Orientation = Orientation.Horizontal, Children = { nick } };
                if (time is not null)
                {
                    time.Margin = new Thickness(preferences.ShownTime == TimePlace.After ? 8 : 0, 0, 8, 0);
                    head.Children.Insert(preferences.ShownTime == TimePlace.After ? 1 : 0, time);
                }

                Dock(head, System.Windows.Controls.Dock.Top);
            }
        }
        else if (time is not null)
        {
            Dock(time, preferences.ShownTime == TimePlace.After ? System.Windows.Controls.Dock.Right : System.Windows.Controls.Dock.Left);
        }

        if (line.From.Length > 0)
        {
            Dock(Part(line.From, Theme.Dim, new Thickness(0, 0, 8, 0)), System.Windows.Controls.Dock.Left);
        }

        if (preferences.Layout == MessageLayout.Columns)
        {
            // Events have the column too, or their text would start further left.
            nick.Width = 130;
            nick.TextAlignment = TextAlignment.Right;
            nick.Margin = new Thickness(0, 0, 10, 0);
            Dock(nick, System.Windows.Controls.Dock.Left);
        }

        whole.Children.Add(body);
        return whole;
    }

    private static TextBlock? Time(ChatLine line, Preferences preferences)
    {
        if (preferences.ShownTime == TimePlace.None || line.ShownTime is not { Length: > 0 } text)
        {
            return null;
        }

        var isAfter = preferences.ShownTime == TimePlace.After;
        var time = Part(
            preferences.TimeBrackets switch { Brackets.Square => $"[{text}]", Brackets.Round => $"({text})", Brackets.Angle => $"<{text}>", _ => text },
            preferences.TimeColor switch { TimeColor.Text => Theme.Text, TimeColor.Accent => Theme.LinkText, _ => Theme.Dim },
            new Thickness(isAfter ? 8 : 0, 0, isAfter ? 0 : 8, 0));

        // It still takes its room, so that the lines stay in line.
        time.Visibility = preferences.ShowsTimeOnce && line.HasTimeOfPrevious ? Visibility.Hidden : Visibility.Visible;
        return time;
    }

    private static TextBlock Part(string text, string color, Thickness margin)
    {
        var part = new TextBlock { Text = text, Margin = margin, TextWrapping = TextWrapping.Wrap };
        Tint(part, color);
        return part;
    }

    private static void DrawEvent(TextBlock body, ChatLine line, Preferences preferences)
    {
        body.Text = line.PlainText;
        Tint(body, line.Kind == LineKind.Error ? Theme.Error
            : !preferences.ColorsEvents ? Theme.Dim
            : (line.Level & Levels.Joins) != 0 ? Theme.Came
            : (line.Level & (Levels.Parts | Levels.Quits | Levels.Kicks)) != 0 ? Theme.Went : Theme.Dim);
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

    /// <summary>Who says it goes in <paramref name="head"/>, which is the body itself when all is in one line.</summary>
    private void DrawChat(TextBlock body, ChatLine line, Preferences preferences, TextBlock head)
    {
        var isApart = head != body;
        var inlines = body.Inlines;
        if (line.RepliesTo is { } original)
        {
            inlines.Add(Colored($"↪ {original.Sender}: {Wording.Shorten(original.ShownPlainText)}", Theme.Dim));
            inlines.Add(new LineBreak());
        }

        var nick = new Run((preferences.ShowsNickModes ? line.SenderStatus : "") + line.Sender) { FontWeight = FontWeights.SemiBold };
        if (preferences.ColorsNicks && !Theme.IsContrast)
        {
            nick.Foreground = Brush(Readable.ForNick(line.Sender, Theme.TextBackground));
        }

        void AddBridge(InlineCollection to)
        {
            if (line.IsFromBot || line.IsFromServerOperator)
            {
                to.Add(Colored(line.IsFromBot ? " (bot)" : " (server operator)", Theme.Dim));
            }

            if (line.RelayedBy.Length > 0)
            {
                to.Add(Colored($" (via {line.RelayedBy})", Theme.Dim));
            }
        }

        if (line.Kind == LineKind.Action)
        {
            if (isApart)
            {
                head.Inlines.Add("•");
            }
            else
            {
                inlines.Add("• ");
            }

            inlines.Add(nick);
            AddBridge(inlines);
            inlines.Add(" ");
        }
        else
        {
            var to = head.Inlines;
            var (before, after) = preferences.NickMarks switch
            {
                NickMarks.Angle => ("<", ">"),
                NickMarks.Square => ("[", "]"),
                NickMarks.Colon when !isApart => ("", ":"),
                _ => ("", ""),
            };
            if (line.Kind == LineKind.Notice)
            {
                to.Add(Colored("Notice from ", Theme.Dim));
            }

            to.Add(before);
            to.Add(nick);
            AddBridge(to);
            if (line.OnlyFor.Length > 0 || line.IsPrivateInChannel)
            {
                to.Add(Colored(line.OnlyFor.Length > 0 ? $" (to {line.OnlyFor} only)" : " (to you only)", Theme.Dim));
            }

            if (line.IsNotEncrypted)
            {
                to.Add(Colored(" (not encrypted)", Theme.Dim));
            }

            to.Add(after + (isApart ? "" : " "));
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
        var links = Links.Find(FormattedText.Strip(line.ShownText), list.Rules);
        var at = 0;
        var link = 0;
        Hyperlink? open = null;
        foreach (var span in FormattedText.Parse(line.ShownText))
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

                if (preferences.ShowsColors && !Theme.IsContrast)
                {
                    Color(run, span.Style);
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
    }

    private static void Color(Run run, TextStyle style)
    {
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
            run.Foreground = Brush(front is not { } f ? Readable.On(background, Theme.TextBackground)
                : f == b ? background : Readable.On(background, Readable.From(f)));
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
    /// <summary>Those that were left while reading further up.</summary>
    private readonly HashSet<Conversation> _above = [];
    private Conversation? _conversation;
    private ScrollViewer? _scroller;
    private bool _isFollowing = true;

    /// <summary>
    /// The selected line is one that the user went to, and so what commands are about. Otherwise it
    /// is only where they were, and commands are about the newest.
    /// </summary>
    private bool _isReading;
    private bool _isShowing;
    private bool _isScrollWaiting;

    public MessageList()
        : base("Messages")
    {
        // Typing a nick goes to their lines, though the time comes first in what is read.
        TextSearch.SetTextPath(this, nameof(ChatLine.Searched));
        IsKeyboardFocusWithinChanged += (_, _) =>
        {
            if (IsKeyboardFocusWithin)
            {
                _isReading = true;
            }
            else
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

    public ChatLine? Selected => _isReading ? SelectedItem as ChatLine : null;

    /// <summary>Someone reads further up, so the oldest lines have to stay.</summary>
    public bool IsReadingAbove => _conversation is not null && (!_isFollowing || (IsKeyboardFocusWithin && SelectedIndex < Items.Count - 1));

    protected override object? RowToFocus
    {
        get
        {
            var newest = Items.Count > 0 ? Items[^1] : null;
            if (Preferences.ListStartsAtNewest && !_isReading)
            {
                return newest;
            }

            return SelectedItem ?? (_conversation?.Place is { } place && Items.Contains(place) ? place : newest);
        }
    }

    public void Open(string target, ChatLine line) => LinkOpened?.Invoke(target, line);

    public void Show(Conversation? conversation)
    {
        if (_conversation is { } old)
        {
            old.Lines.CollectionChanged -= OnLinesChanged;
            _above.Remove(old);
            if (Selected is not null && SelectedIndex < Items.Count - 1)
            {
                _above.Add(old);
            }
        }

        _conversation = conversation;
        _isReading = false;
        _isShowing = true;
        ItemsSource = conversation?.Lines;
        var place = conversation?.Place;
        SelectedItem = place;
        _isShowing = false;
        if (conversation is null)
        {
            return;
        }

        ShowName();
        conversation.Lines.CollectionChanged += OnLinesChanged;
        if (_above.Remove(conversation) && place is not null)
        {
            _isReading = true;
            _isFollowing = false;
            ScrollIntoView(place);
        }
        else
        {
            GoToEnd();
        }
    }

    protected override void OnSelectionChanged(SelectionChangedEventArgs e)
    {
        base.OnSelectionChanged(e);
        if (!_isShowing && _conversation is not null && SelectedItem is ChatLine line)
        {
            _conversation.Place = line;
        }
    }

    /// <summary>Names the list after its conversation.</summary>
    public void ShowName() => AutomationProperties.SetName(this, $"{_conversation?.Title} messages");

    /// <summary>A conversation was closed, so its place needn't be kept.</summary>
    public void Forget(Conversation conversation) => _above.Remove(conversation);

    /// <summary>Shows the newest line and follows new ones again. The selected line stays selected.</summary>
    public void GoToEnd()
    {
        _isFollowing = true;
        _isReading = false;
        ScrollToEnd();
    }

    /// <summary>Selects a line and shows it, wherever focus is.</summary>
    public void GoTo(ChatLine line)
    {
        _isFollowing = false;
        _isReading = true;
        SelectedItem = line;
        ScrollIntoView(line);
        if (IsKeyboardFocusWithin)
        {
            FocusRow(line);
        }
    }

    /// <summary>
    /// Goes so many lines on without moving focus, and gives the line that is now selected. From
    /// nowhere, one step is to the newest.
    /// </summary>
    public ChatLine? Step(int by)
    {
        if (Items.Count == 0)
        {
            return null;
        }

        var isNowhere = !_isReading || SelectedIndex < 0;
        var at = isNowhere && Math.Abs(by) == 1 ? Items.Count - 1 : Math.Clamp((isNowhere ? Items.Count - 1 : SelectedIndex) + by, 0, Items.Count - 1);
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

        if (!KeepAt(line))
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
            if (SelectedIndex < 0 && RowToFocus is { } start)
            {
                // Nothing is selected, which isn't the same as being at the top.
                FocusRow(start);
                return;
            }

            OlderWanted?.Invoke(true);
        }
    }

    /// <summary>
    /// Focus went to another part of the window. The line stays selected, to come back to. Commands
    /// go on being about it only if it isn't the newest.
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
            _isReading = false;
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
