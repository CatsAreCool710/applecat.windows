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
using System.ComponentModel;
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

    protected override string? RestingBackground => Item is not ChatLine { IsSeparator: false } line ? null
        : line.IsMention ? Theme.Mention : line.IsShaded && list.Preferences.ShadesRows ? Theme.Shade : null;

    protected override UIElement Draw(object item)
    {
        var line = (ChatLine)item;
        var preferences = list.Preferences;
        if (line.IsSeparator)
        {
            return DrawSeparator(line, preferences);
        }

        var whole = DrawLine(line, preferences);
        if (preferences.MessageWidth == 0)
        {
            return whole;
        }

        // The second column takes what the first one may not have.
        return new Grid
        {
            ColumnDefinitions = { new() { MaxWidth = list.WidthOf(preferences.MessageWidth) }, new() { Width = new GridLength(0.001, GridUnitType.Star) } },
            Children = { whole },
        };
    }

    private FrameworkElement DrawLine(ChatLine line, Preferences preferences)
    {

        var isGrouped = preferences.Layout == MessageLayout.Grouped && line.Kind is LineKind.Message or LineKind.Notice;
        var isCustom = preferences.Layout == MessageLayout.Custom;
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
        if (isCustom)
        {
            DrawCustom(body, line, preferences);
        }
        else if (line.IsChat)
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

        if (!line.Reactions.IsEmpty || line.Preview is not null)
        {
            var under = new StackPanel { Margin = new Thickness(16, 1, 0, 1) };
            if (line is { Preview: { } preview, IsDeleted: false })
            {
                if (preview.Title.Length > 0)
                {
                    under.Children.Add(Part(preview.Site.Length > 0 && !preview.Title.Contains(preview.Site, StringComparison.CurrentCultureIgnoreCase) ? $"{preview.Title} · {preview.Site}" : preview.Title, Theme.Dim, default));
                }

                var pictures = new WrapPanel();
                foreach (var shown in line.MorePictures.Insert(0, preview))
                {
                    if (Pictures.Read(shown, preferences.LinkPictureWidth) is { } picture)
                    {
                        var image = new Image
                        {
                            Source = picture,
                            MaxWidth = preferences.LinkPictureWidth,
                            MaxHeight = preferences.LinkPictureWidth * 9 / 16d,
                            StretchDirection = StretchDirection.DownOnly,
                            HorizontalAlignment = HorizontalAlignment.Left,
                            Margin = new Thickness(0, 4, 8, 2),
                            Cursor = Cursors.Hand,
                        };
                        image.MouseLeftButtonUp += (s, e) => e.Handled = MessageList.Around((DependencyObject)s)?.Enlarge(shown) == true;
                        MovingPictures.Let(image, shown.Image, picture, s => image.Source = s);
                        pictures.Children.Add(image);
                    }
                }

                under.Children.Add(pictures);
            }

            if (!line.Reactions.IsEmpty)
            {
                under.Children.Add(Part(string.Join("   ", line.Reactions.Select(r => $"{r.Text} {Wording.Names(r.Nicks)}")), Theme.Dim, default));
            }

            Dock(under, System.Windows.Controls.Dock.Bottom);
        }

        var time = isCustom ? null : Time(line, preferences);
        if (isGrouped)
        {
            if (!line.IsContinued)
            {
                var head = new WrapPanel { Children = { nick } };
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

        if (line.From.Length > 0 && !isCustom)
        {
            Dock(Part(line.From, Theme.Dim, new Thickness(0, 0, 8, 0)), System.Windows.Controls.Dock.Left);
        }

        if (preferences.Layout == MessageLayout.Columns)
        {
            // Events have the column too, or their text would start further left.
            nick.Width = preferences.NickColumnWidth;
            nick.TextAlignment = TextAlignment.Right;
            nick.Margin = new Thickness(0, 0, 10, 0);
            Dock(nick, System.Windows.Controls.Dock.Left);
        }

        body.FlowDirection = Fields.DirectionOf(line.ShownPlainText);
        if (preferences.FitsArt && line is { IsChat: true, IsDeleted: false } && TextArt.Is(line.ShownPlainText))
        {
            body.TextWrapping = TextWrapping.NoWrap;
            body.FontFamily = MessageList.FixedFont;
            whole.Children.Add(new Viewbox { Child = body, StretchDirection = StretchDirection.DownOnly, HorizontalAlignment = HorizontalAlignment.Left });
        }
        else
        {
            whole.Children.Add(body);
        }

        if (!preferences.HasDividers)
        {
            return whole;
        }

        var divided = new Border { Child = whole, BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(0, 0, 0, space) };
        divided.SetResourceReference(Border.BorderBrushProperty, Theme.Line);
        return divided;
    }

    /// <summary>A line across the list, with what it is about in the middle.</summary>
    private Grid DrawSeparator(ChatLine line, Preferences preferences)
    {
        var isNew = line.Kind == LineKind.NewMessages;
        Padding = new Thickness(8, 5, 8, 5);
        var text = new TextBlock { Text = line.PlainText, TextWrapping = TextWrapping.Wrap, FontWeight = FontWeights.SemiBold, Margin = new Thickness(10, 0, 10, 0) };
        if (preferences.Font.Length > 0)
        {
            text.FontFamily = Theme.Family(preferences.Font);
        }

        Tint(text, isNew ? Theme.Text : Theme.Chat("event"));
        Border Rule()
        {
            var rule = new Border { Height = isNew ? 2 : 1, VerticalAlignment = VerticalAlignment.Center };
            rule.SetResourceReference(Border.BackgroundProperty, isNew ? Theme.Accent : Theme.Line);
            return rule;
        }

        var (left, right) = (Rule(), Rule());
        Grid.SetColumn(text, 1);
        Grid.SetColumn(right, 2);
        return new Grid
        {
            ColumnDefinitions = { new() { MinWidth = 16 }, new() { Width = GridLength.Auto }, new() { MinWidth = 16 } },
            Children = { left, text, right },
        };
    }

    private static EmojiBlock? Time(ChatLine line, Preferences preferences)
    {
        if (preferences.ShownTime == TimePlace.None || line.ShownTime is not { Length: > 0 } text)
        {
            return null;
        }

        var isAfter = preferences.ShownTime == TimePlace.After;
        var time = Part(
            preferences.TimeBrackets switch { Brackets.Square => $"[{text}]", Brackets.Round => $"({text})", Brackets.Angle => $"<{text}>", _ => text },
            Theme.Chat("time"),
            new Thickness(isAfter ? 8 : 0, 0, isAfter ? 0 : 8, 0));

        time.ToolTip = line.Time.ToLocalTime().ToString("F", System.Globalization.CultureInfo.CurrentCulture);

        // It still takes its room, so that the lines stay in line.
        time.Visibility = preferences.ShowsTimeOnce && line.HasTimeOfPrevious ? Visibility.Hidden : Visibility.Visible;
        return time;
    }

    private static EmojiBlock Part(string text, string color, Thickness margin)
    {
        var part = new EmojiBlock { Shown = text, Margin = margin, TextWrapping = TextWrapping.Wrap };
        Tint(part, color);
        return part;
    }

    private void DrawEvent(TextBlock body, ChatLine line, Preferences preferences)
    {
        LookOfEvent(body, line, preferences);
        AddEvent(body.Inlines, line, preferences);
    }

    private static void LookOfEvent(TextBlock body, ChatLine line, Preferences preferences)
    {
        Tint(body, ColorOf(line, preferences));
        if (line.Kind == LineKind.Error)
        {
            // Not by colour alone.
            body.FontWeight = FontWeights.SemiBold;
        }
    }

    private void AddEvent(InlineCollection inlines, ChatLine line, Preferences preferences)
    {
        if (preferences.ShowsIcons && Icons.Of(line) is { } icon)
        {
            inlines.Add(Icons.Inline(icon, IconSize, ColorOf(line, preferences)));
        }

        if (line.LaidText is not null)
        {
            inlines.Add(new Run(line.LaidText) { FontFamily = MessageList.FixedFont });
        }
        else
        {
            ColorEmoji.Add(inlines, line.PlainText, preferences, t => new Run(t));
        }
    }

    /// <summary>The name of the color of a line's own text.</summary>
    private static string ColorOf(ChatLine line, Preferences preferences) => Theme.Chat(line.Kind switch
    {
        LineKind.Error => "error",
        _ when line.IsChat => line.IsMention ? "mention" : line.IsOwn ? "own" : line.Kind switch { LineKind.Action => "action", LineKind.Notice => "notice", _ => "text" },
        _ when !preferences.ColorsEvents => "event",
        _ when (line.Level & Levels.Joins) != 0 => "join",
        _ when (line.Level & (Levels.Parts | Levels.Quits | Levels.Kicks)) != 0 => "part",
        _ => "event",
    });

    private double IconSize => Math.Round(list.FontSize);

    /// <summary>A shape for who it is from, which everyone keeps. Rows are read without it.</summary>
    /// <summary>What is before the nick: the picture of who wrote it, and a shape of their own.</summary>
    private void AddFace(InlineCollection to, ChatLine line, Preferences preferences)
    {
        if (preferences.ShowsAvatars && line is { IsChat: true, Sender.Length: > 0 } && list.Conversation is { } where
            && Avatar.Inline(where.Network.App.Avatars.Of(ChatApp.HomeOf(where, line).Network, line.Sender), Math.Round(FontSize * 1.4)) is { } picture)
        {
            to.Add(picture);
        }

        if (preferences.ShowsNickShapes && line.Sender.Length > 0)
        {
            var shape = NickOf(line, preferences);
            shape.Text = ReadableColors.ShapeOf(line.Sender) + " ";
            to.Add(shape);
        }
    }

    private Run NickOf(ChatLine line, Preferences preferences)
    {
        var nick = new Run(line.Sender) { FontWeight = FontWeights.SemiBold };
        if (ConversationColors.OfNick(list.Conversation is { } shown ? ChatApp.HomeOf(shown, line).Network : null, line.Sender, line.IsOwn, preferences) is { } its)
        {
            nick.Foreground = its;
        }
        else
        {
            Tint(nick, Theme.Chat(line.IsOwn ? "own_nick" : "nick"));
        }

        NickCards.AddTo(nick, () => list.Conversation is { } where ? (ChatApp.HomeOf(where, line), line.Sender) : null, () => preferences);
        return nick;
    }

    /// <summary>What the sender is, before the nick. Signs are only there for a status in the channel.</summary>
    private void AddRoles(InlineCollection to, ChatLine line, Preferences preferences, RoleStyle style)
    {
        if (preferences.ShowsIcons && line.IsEncrypted)
        {
            to.Add(Icons.Inline("lock", IconSize, Theme.Chat("time"), "encrypted"));
        }

        if (style == RoleStyle.Signs && Wording.HasEmptyMode(line, preferences) && line.Roles.All(r => r.Sign.Length == 0))
        {
            to.Add(new Run(" "));
        }

        foreach (var role in line.Roles)
        {
            var color = preferences.ColorsRoles ? Theme.Chat(role.Color) : null;
            switch (style)
            {
                case RoleStyle.Icons:
                    to.Add(Icons.Inline(Icons.Of(role.Role), IconSize, color, role.Name));
                    break;
                case RoleStyle.Words:
                    to.Add(InColor(role.Name + " ", color));
                    break;
                case RoleStyle.Signs when role.Sign.Length > 0:
                    to.Add(InColor(role.Sign, color));
                    break;
            }
        }
    }

    private static Run InColor(string text, string? color) => color is null ? new Run(text) : Colored(text, color);

    /// <summary>What there is to know about a message besides who sent it: what others have words for is only here when it has.</summary>
    private static void AddAbout(InlineCollection to, ChatLine line, RoleStyle style)
    {
        void Say(string text) => to.Add(Colored($" ({text})", Theme.Dim));
        if (style == RoleStyle.Signs)
        {
            foreach (var role in line.Roles.Where(r => r.Sign.Length == 0))
            {
                Say(role.Name);
            }
        }

        if (line.RelayedBy.Length > 0)
        {
            Say("via " + line.RelayedBy);
        }

        if (line.OnlyFor.Length > 0 || line.IsPrivateInChannel)
        {
            Say(line.OnlyFor.Length > 0 ? $"to {line.OnlyFor} only" : "to you only");
        }

        if (line.Note.Length > 0)
        {
            Say(line.Note);
        }

        if (line.IsNotEncrypted)
        {
            Say("not encrypted");
        }
    }

    private static void AddAnswered(InlineCollection to, ChatLine line, Preferences preferences)
    {
        if (line.RepliesTo is { } original)
        {
            ColorEmoji.Add(to, $"↪ {original.Sender}: {Wording.Shorten(original.ShownPlainText)}", preferences, t => Colored(t, Theme.Dim));
            to.Add(new LineBreak());
        }
    }

    private static void AddState(InlineCollection to, ChatLine line)
    {
        var state = line.SendState switch
        {
            SendState.Sending => " (sending)",
            SendState.Failed => $" (not sent{(line.Trouble.Length > 0 ? ": " + line.Trouble : "")})",
            SendState.Unknown => " (may not have been sent)",
            _ => line.IsRead ? " (read)" : null,
        };
        if (state is not null)
        {
            to.Add(Colored(state, line.SendState is SendState.Failed or SendState.Unknown ? Theme.Chat("error") : Theme.Dim));
        }
    }

    private void AddMessage(InlineCollection to, ChatLine line, Preferences preferences)
    {
        if (line.IsDeleted)
        {
            to.Add(new Run("deleted message") { FontStyle = FontStyles.Italic });
        }
        else
        {
            AddText(MessageText.PlaceOf(to, line, preferences, list.FontSize), line, preferences);
        }
    }

    /// <summary>In the order that the user's own formats give.</summary>
    private void DrawCustom(TextBlock body, ChatLine line, Preferences preferences)
    {
        LookOfEvent(body, line, preferences);
        var inlines = body.Inlines;
        AddAnswered(inlines, line, preferences);
        var style = preferences.MessageRoles;
        var pieces = line.Pieces;
        var hasRoles = pieces.Any(p => p.Name is "role" or "sign");
        foreach (var (name, text) in pieces)
        {
            switch (name)
            {
                case "time":
                    inlines.Add(Colored(text, Theme.Chat("time")));
                    break;
                case "nick":
                    AddFace(inlines, line, preferences);
                    inlines.Add(NickOf(line, preferences));
                    AddAbout(inlines, line, hasRoles ? RoleStyle.None : style);
                    break;
                case "role" when style == RoleStyle.Icons:
                    AddRoles(inlines, line, preferences, style);
                    break;
                case "role":
                    inlines.Add(InColor(text, preferences.ColorsRoles ? Theme.Chat(line.Roles[0].Color) : null));
                    break;
                case "sign":
                    inlines.Add(InColor(text, preferences.ColorsRoles && line.Roles.Length > 0 ? Theme.Chat(line.Roles[0].Color) : null));
                    break;
                case "channel":
                    inlines.Add(Colored(text, Theme.Dim));
                    break;
                case "message" when line.IsChat:
                    AddMessage(inlines, line, preferences);
                    break;
                case "message":
                    AddEvent(inlines, line, preferences);
                    break;
                default:
                    inlines.Add(text);
                    break;
            }
        }

        AddState(inlines, line);
    }

    /// <summary>Who says it goes in <paramref name="head"/>, which is the body itself when all is in one line.</summary>
    private void DrawChat(TextBlock body, ChatLine line, Preferences preferences, TextBlock head)
    {
        var isApart = head != body;
        var inlines = body.Inlines;
        Tint(body, ColorOf(line, preferences));
        AddAnswered(inlines, line, preferences);
        var nick = NickOf(line, preferences);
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

            AddRoles(inlines, line, preferences, preferences.MessageRoles);
            AddFace(inlines, line, preferences);
            inlines.Add(nick);
            AddAbout(inlines, line, preferences.MessageRoles);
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
            AddRoles(to, line, preferences, preferences.MessageRoles);
            AddFace(to, line, preferences);
            to.Add(nick);
            AddAbout(to, line, preferences.MessageRoles);
            to.Add(after + (isApart ? "" : " "));
        }

        AddMessage(inlines, line, preferences);
        AddState(inlines, line);
    }

    /// <summary>The text in pieces that look the same, cut again where links begin and end.</summary>
    private void AddText(InlineCollection inlines, ChatLine line, Preferences preferences)
    {
        var shown = line.VisibleText;
        var plain = FormattedText.Strip(shown);
        var links = Links.Find(plain, list.Rules, preferences.LinksMail);
        var found = list.FoundIn(line, plain);
        var at = 0;
        var link = 0;
        Hyperlink? open = null;
        foreach (var span in FormattedText.Parse(shown))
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
                Run Make(string part)
                {
                    var run = new Run(part);
                    Dress(run, span.Style, preferences);
                    return run;
                }

                if (isInside)
                {
                    if (open is null)
                    {
                        // Tab goes on to the message box. Links are in the menu of each message too.
                        open = new Hyperlink { Focusable = false, OverridesDefaultStyle = true, Cursor = Cursors.Hand };
                        open.TextDecorations = TextDecorations.Underline;
                        Tint(open, Theme.Chat("link"));
                        var target = links[link].Target;
                        open.Click += (_, _) => list.Open(target, line);

                        // Where it really goes, whatever the text says.
                        LinkCards.AddTo(open, target, line, () => list.Conversation, preferences);
                        inlines.Add(open);
                    }

                    MessageText.Add(open.Inlines, text[..length], at, found, preferences, Make);
                }
                else
                {
                    MessageText.Add(inlines, text[..length], at, found, preferences, Make);
                }

                at += length;
                text = text[length..];
            }
        }

        if (line.IsFolded)
        {
            var more = new Hyperlink(new Run("Show more")) { Focusable = false, OverridesDefaultStyle = true, Cursor = Cursors.Hand, TextDecorations = TextDecorations.Underline };
            Tint(more, Theme.Chat("link"));
            more.Click += (_, _) => line.Unfold();
            inlines.Add(" ");
            inlines.Add(more);
        }
    }

    /// <summary>Makes a piece of text look as it was meant, as far as the user wants to see that.</summary>
    internal static void Dress(Run run, TextStyle style, Preferences preferences)
    {
        if (preferences.ShowsFormatting)
        {
            Dress(run, style);
        }

        if (preferences.ShowsColors && !Theme.IsContrast)
        {
            Color(run, style, preferences);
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
            run.FontFamily = MessageList.FixedFont;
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

    private static void Color(Run run, TextStyle style, Preferences preferences)
    {
        var (front, back) = style.Reversed ? (style.Background, style.Foreground) : (style.Foreground, style.Background);
        if (style.Reversed && front is null && back is null)
        {
            run.SetResourceReference(TextElement.BackgroundProperty, Theme.Text);
            run.SetResourceReference(TextElement.ForegroundProperty, Theme.Back);
            return;
        }

        if (front is null && back is null)
        {
            return;
        }

        var (behind, contrast) = Theme.FitOf(preferences);
        if (back is { } b)
        {
            var background = Readable.From(ChatColors.Of(preferences, b));
            run.Background = Brush(background);
            run.Foreground = Brush(front is not { } f ? Readable.On(background, behind, contrast)
                : f == b ? background : Readable.On(background, Readable.From(ChatColors.Of(preferences, f)), contrast));
        }
        else if (front is { } f)
        {
            run.Foreground = Brush(Readable.On(behind, Readable.From(ChatColors.Of(preferences, f)), contrast));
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
internal sealed partial class MessageList : RowList
{
    protected override bool IsSeparator(object item) => item is ChatLine { IsSeparator: true };

    /// <summary>Those that were left while reading further up, and whether the end was still in view.</summary>
    private readonly Dictionary<Conversation, bool> _above = [];
    private Conversation? _conversation;

    /// <summary>The one whose messages these are. None for the preview in the settings.</summary>
    public Conversation? Conversation => _conversation;

    private ScrollViewer? _scroller;
    private ChatLine? _visited;
    private bool _isCheckWaiting;

    /// <summary>The newest line is in view, or stopped being so.</summary>
    public event Action? FollowingChanged;

    public bool IsFollowing
    {
        get;
        private set
        {
            if (field != value)
            {
                field = value;
                FollowingChanged?.Invoke();
            }
        }
    } = true;

    /// <summary><see cref="IsFarBack"/> or <see cref="IsUnreadAway"/> changed.</summary>
    public event Action? PlaceChanged;

    /// <summary>So far up that a whole screen or more is below, and as many messages as the user wants.</summary>
    public bool IsFarBack { get; private set; }

    /// <summary>The first unread line is out of sight, and the user hasn't been there yet.</summary>
    public bool IsUnreadAway { get; private set; }

    /// <summary>
    /// The selected line is one that the user went to, and so what commands are about. Otherwise it
    /// is only where they were, and commands are about the newest.
    /// </summary>
    private bool _hasMoved;
    private bool _isReading;
    private bool _isShowing;
    private bool _isScrollWaiting;
    private int _lastCount;
    private long _movedAt;
    private long _wheeledAt = -10_000;

    public MessageList()
        : base("Messages")
    {
        // The font of the window isn't that of messages, which have a setting of their own.
        FontFamily = SystemFonts.MessageFontFamily;

        // Letters go to the message box instead.
        IsTextSearchEnabled = false;
        SelectionMode = SelectionMode.Extended;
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
    }

    protected override void OnPreviewMouseWheel(MouseWheelEventArgs e)
    {
        if (!e.Handled && _scroller is { ScrollableHeight: > 0 } && SystemParameters.WheelScrollLines != 0)
        {
            IsFollowing &= e.Delta < 0;
            _wheeledAt = Environment.TickCount64;
        }

        base.OnPreviewMouseWheel(e);
    }

    public Preferences Preferences
    {
        get;
        set
        {
            field = value;
            Theme.SizePart(this, value.MessageSize);
        }
    } = new();

    /// <summary>All of its letters are as wide.</summary>
    public static FontFamily FixedFont { get; } = new("Cascadia Mono, Consolas");

    /// <summary>How many letters of the font of fixed width fit beside the time, for what is in columns.</summary>
    public int LettersAcross(string time)
    {
        double Width(string text, FontFamily font) => new System.Windows.Media.FormattedText(
            text, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(font, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal),
            FontSize, Foreground, VisualTreeHelper.GetDpi(this).PixelsPerDip).WidthIncludingTrailingWhitespace;
        var beside = Preferences.Layout == MessageLayout.Columns ? Preferences.NickColumnWidth + 10 : 0;
        if (Preferences.ShownTime != TimePlace.None || Preferences.Layout == MessageLayout.Custom)
        {
            beside += (int)Width($"[{time}]  ", FontFamily);
        }

        // The edges of the row, the scroll bar and an icon.
        return Math.Max(10, (int)((ActualWidth - beside - 60) / Width("0", FixedFont)));
    }

    private (double Size, string Font, double Width) _letter;

    /// <summary>How wide so many characters of ordinary text are.</summary>
    public double WidthOf(int letters)
    {
        const string Sample = "The cat sat on the mat and looked at the bird outside.";
        if (_letter.Size != FontSize || _letter.Font != Preferences.Font)
        {
            var font = Preferences.Font.Length > 0 ? Theme.Family(Preferences.Font) : FontFamily;
            var text = new System.Windows.Media.FormattedText(
                Sample, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(font, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal),
                FontSize, Foreground, VisualTreeHelper.GetDpi(this).PixelsPerDip);
            _letter = (FontSize, Preferences.Font, text.WidthIncludingTrailingWhitespace / Sample.Length);
        }

        return letters * _letter.Width;
    }

    public Irc.Protocol.ServerRules Rules => _conversation?.Network.Rules ?? Irc.Protocol.ServerRules.Default;

    /// <summary>A link was clicked.</summary>
    public event Action<string, ChatLine>? LinkOpened;

    /// <summary>A picture in the list was clicked, to see it larger.</summary>
    public event Action<LinkPreview>? PictureOpened;

    internal bool Enlarge(LinkPreview picture)
    {
        PictureOpened?.Invoke(picture);
        return PictureOpened is not null;
    }

    /// <summary>The list that something shown in it is in.</summary>
    internal static MessageList? Around(DependencyObject? part)
    {
        while (part is not null and not MessageList)
        {
            part = VisualTreeHelper.GetParent(part);
        }

        return part as MessageList;
    }

    /// <summary>Scrolls by a page, or half of one, without going to another message.</summary>
    public void Page(int step)
    {
        if (_scroller is not { } scroller)
        {
            return;
        }

        if (step < 0 && scroller.VerticalOffset <= 0)
        {
            OlderWanted?.Invoke(false);
            return;
        }

        IsFollowing &= step > 0 || scroller.ScrollableHeight <= 0;
        _wheeledAt = Environment.TickCount64;
        scroller.ScrollToVerticalOffset(scroller.VerticalOffset + (step * scroller.ViewportHeight * (Preferences.ScrollsHalfPages ? 0.5 : 1)));
    }

    /// <summary>The row half a page away from the selected one.</summary>
    private int HalfPageAway(int step)
    {
        bool IsSeen(int at) => ItemContainerGenerator.ContainerFromIndex(at) is FrameworkElement { IsVisible: true } row
            && row.TranslatePoint(new Point(0, row.ActualHeight / 2), this).Y is var middle && middle >= 0 && middle <= ActualHeight;
        var rows = 1;
        for (var at = SelectedIndex + 1; at < Items.Count && IsSeen(at); at++)
        {
            rows++;
        }

        for (var at = SelectedIndex - 1; at >= 0 && IsSeen(at); at--)
        {
            rows++;
        }

        return Math.Clamp(SelectedIndex + (step * Math.Max(1, rows / 2)), 0, Items.Count - 1);
    }

    /// <summary>The user went past the top. True when they used the keyboard.</summary>
    public event Action<bool>? OlderWanted;

    public ChatLine? Selected => _isReading ? FocusedItem as ChatLine : null;

    /// <summary>What is selected when it is more than one message, without what only divides them.</summary>
    public IReadOnlyList<ChatLine> Several => _isReading && SelectedItems.Count > 1
        && SelectedRows<ChatLine>().Where(l => !l.IsSeparator).ToList() is { Count: > 1 } several ? several : [];

    /// <summary>Every message was selected, which a screen reader doesn't tell by itself.</summary>
    public event Action? AllSelected;

    public void SelectEverything()
    {
        SelectAll();
        AllSelected?.Invoke();
    }

    /// <summary>Someone reads further up, so the oldest lines have to stay.</summary>
    public bool IsReadingAbove => _conversation is not null && (!IsFollowing || (IsKeyboardFocusWithin && SelectedIndex < Items.Count - 1));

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
        _hasMoved |= conversation != _conversation;
        if (_conversation is { } old)
        {
            old.Lines.CollectionChanged -= OnLinesChanged;
            _above.Remove(old);
            if (Selected is not null && SelectedIndex < Items.Count - 1)
            {
                _above[old] = IsFollowing;
            }
        }

        WatchFound(conversation);
        if (_conversation is not null)
        {
            PropertyChangedEventManager.RemoveHandler(_conversation, OnConversationChanged, nameof(Conversation.BackgroundPicture));
        }

        _conversation = conversation;
        if (conversation is not null)
        {
            PropertyChangedEventManager.AddHandler(conversation, OnConversationChanged, nameof(Conversation.BackgroundPicture));
        }

        Backdrops.Show(this);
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
        CheckPlaceSoon();
        if (_above.Remove(conversation, out var wasAtEnd) && place is not null && conversation.Lines.Contains(place))
        {
            // Whoever only read a few lines back goes on following the newest, with that line still selected.
            if (wasAtEnd)
            {
                GoToEnd();
                _isReading = true;
                return;
            }

            _isReading = true;
            IsFollowing = false;
            ScrollIntoView(place);
        }
        else if (Preferences.OpensAtUnread && conversation.FirstUnread is { } unread && conversation.Lines.Contains(unread))
        {
            conversation.Place = unread;
            GoTo(unread);
        }
        else
        {
            GoToEnd();
        }
    }

    public override void Redraw()
    {
        base.Redraw();
        Backdrops.Show(this);
    }

    private void OnConversationChanged(object? sender, PropertyChangedEventArgs e) => Backdrops.Show(this);

    /// <summary>
    /// A row has focus, so commands are about it. Going from one conversation to another never takes
    /// focus out of the list, so that focus is within it says nothing new then.
    /// </summary>
    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnGotKeyboardFocus(e);
        _hasMoved = true;
        _isReading = true;
    }

    protected override void OnSelectionChanged(SelectionChangedEventArgs e)
    {
        base.OnSelectionChanged(e);
        if (!_isShowing && _conversation is not null && SelectedItem is ChatLine line)
        {
            _conversation.Place = line;
            CheckPlaceSoon();
        }
    }

    /// <summary>Sees how far the user is from the newest and the first unread line, once things are laid out.</summary>
    private void CheckPlaceSoon()
    {
        if (_isCheckWaiting)
        {
            return;
        }

        _isCheckWaiting = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
        {
            _isCheckWaiting = false;
            CheckPlace();
        });
    }

    private readonly record struct Seen(int First, int Last, double Visible, double Below);

    /// <summary>Scroll positions are in pixels, but following and jumping count messages, including parts of them.</summary>
    private Seen OnScreen()
    {
        if (_scroller is not { ViewportHeight: > 0 } scroll || ChildOf<VirtualizingStackPanel>(scroll) is not { } panel)
        {
            return new(-1, -1, 0, 0);
        }

        var first = -1;
        var last = -1;
        double visible = 0;
        double below = 0;
        foreach (var row in panel.Children.OfType<MessageRow>())
        {
            var height = row.ActualHeight;
            var top = row.TranslatePoint(default, panel).Y;
            var bottom = top + height;
            if (height <= 0 || bottom <= 0 || top >= scroll.ViewportHeight)
            {
                continue;
            }

            var at = ItemContainerGenerator.IndexFromContainer(row);
            if (at < 0)
            {
                continue;
            }

            visible += (Math.Min(bottom, scroll.ViewportHeight) - Math.Max(top, 0)) / height;
            first = first < 0 ? at : Math.Min(first, at);
            if (at > last)
            {
                last = at;
                below = Items.Count - 1 - at + (Math.Max(0, bottom - scroll.ViewportHeight) / height);
            }
        }

        return new(first, last, visible, below);
    }

    internal void CheckPlace()
    {
        var (isFar, isAway) = (false, false);
        if (_conversation is { } here && OnScreen() is { First: >= 0 } rows)
        {
            isFar = ScrollRules.ShowsLatest(Preferences, rows.Below, rows.Visible);
            if (Preferences.JumpsToUnread && here.FirstUnread is { } first && first != _visited && here.Lines.IndexOf(first) is >= 0 and var at)
            {
                var isInView = at >= rows.First && at <= rows.Last;

                // Behind other windows, nobody sees it.
                if (ReferenceEquals(SelectedItem, first) || (isInView && here.Network.App.IsReading(here)))
                {
                    _visited = first;
                }
                else
                {
                    isAway = !isInView;
                }
            }
        }

        if ((isFar, isAway) != (IsFarBack, IsUnreadAway))
        {
            (IsFarBack, IsUnreadAway) = (isFar, isAway);
            PlaceChanged?.Invoke();
        }
    }

    /// <summary>Names the list after its conversation.</summary>
    public void ShowName() => AutomationProperties.SetName(this, $"{_conversation?.Title} messages");

    /// <summary>A conversation was closed, so its place needn't be kept.</summary>
    public void Forget(Conversation conversation) => _above.Remove(conversation);

    /// <summary>Shows the newest line and follows new ones again. The selected line stays selected.</summary>
    public void GoToEnd()
    {
        IsFollowing = true;
        _isReading = false;
        ScrollToEnd();
    }

    /// <summary>The user is about to send something. A command can go to a message or to another buffer.</summary>
    public void Answering() => _hasMoved = false;

    /// <summary>The user wrote something here, so there is no going back to what was missed. The button for it goes away.</summary>
    public void Answered()
    {
        // What a command went to stays in view.
        if (_hasMoved || IsKeyboardFocusWithin)
        {
            return;
        }

        _visited = _conversation?.FirstUnread;
        GoToEnd();
        CheckPlaceSoon();
    }

    /// <summary>Selects a line and shows it, wherever focus is.</summary>
    public void GoTo(ChatLine line)
    {
        _hasMoved = true;
        IsFollowing = false;
        _isReading = true;
        if (SelectedItems.Count > 1)
        {
            UnselectAll();
        }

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
    public ChatLine? Step(int by, bool isExact = false)
    {
        if (Items.Count == 0)
        {
            return null;
        }

        var isNowhere = !_isReading || SelectedIndex < 0;
        var at = isNowhere && !isExact && Math.Abs(by) == 1 ? Items.Count - 1 : Math.Clamp((isNowhere ? Items.Count - 1 : SelectedIndex) + by, 0, Items.Count - 1);
        var line = (ChatLine)Items[at]!;
        GoTo(line);

        // New messages go on being followed for as long as the line that was gone to is on the last screen.
        IsFollowing = ScrollRules.StillFollows(Items.Count - 1 - at, OnScreen().Visible);
        return line;
    }

    /// <summary>Goes to the nearest message of a kind, from where the user is reading. Without one, it is what to say.</summary>
    public (ChatLine? Line, string Problem) StepTo(Conversation where, StepTo to, bool isBack)
    {
        var from = _isReading && SelectedIndex >= 0 ? SelectedIndex : Items.Count;
        var (at, problem) = Stepping.Find(where.Buffer, [.. Items.Cast<object>().Select(i => i as ChatLine)], from, isBack, to);
        return at < 0 ? (null, problem) : (Step(at - (SelectedIndex >= 0 && _isReading ? SelectedIndex : Items.Count - 1), isExact: true), "");
    }

    internal readonly record struct TopLine(ChatLine Line, double Top, long MovedAt);

    internal TopLine? RememberTop()
    {
        if (OnScreen().First is >= 0 and var at && _conversation?.StayingAt((ChatLine)Items[at]) is { } line
            && ItemContainerGenerator.ContainerFromItem(line) is MessageRow row)
        {
            return new(line, row.TranslatePoint(default, this).Y, _movedAt);
        }

        return null;
    }

    /// <summary>Older lines came in above: what was on screen stays there.</summary>
    public void StayAt(ChatLine? line, int added, TopLine? top)
    {
        if (line is null || added <= 0 || (!IsWheeling && KeepAt(line)) || top is not { } saved)
        {
            return;
        }

        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            if (saved.MovedAt != _movedAt || _scroller is not { } scroll || !Items.Contains(saved.Line))
            {
                return;
            }

            ScrollIntoView(saved.Line);
            UpdateLayout();
            if (ItemContainerGenerator.ContainerFromItem(saved.Line) is MessageRow row)
            {
                scroll.ScrollToVerticalOffset(scroll.VerticalOffset + row.TranslatePoint(default, this).Y - saved.Top);
            }
        });
    }

    protected override DependencyObject GetContainerForItemOverride() => new MessageRow(this);

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        if (_scroller is not null)
        {
            _scroller.ScrollChanged -= OnScrolled;
        }

        _scroller = ChildOf<ScrollViewer>(this);
        if (_scroller is not null)
        {
            _scroller.ScrollChanged += OnScrolled;
        }

        // A change of theme gives the list new parts, which start at the top.
        if (IsFollowing)
        {
            ScrollToEnd();
        }
        else if (SelectedItem is { } place)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => ScrollIntoView(place));
        }
    }

    /// <summary>Something was typed here, which is meant for the message box.</summary>
    public event Action<string>? Typed;

    protected override void OnTextInput(TextCompositionEventArgs e)
    {
        base.OnTextInput(e);

        // Not Escape or Enter, which come as text too, and nothing with Alt or Ctrl, which e.Text leaves out.
        if (!e.Handled && Typed is not null && e.Text.Length > 0 && !e.Text.All(char.IsControl))
        {
            e.Handled = true;
            Typed(e.Text);
        }
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (!e.Handled && e.Key == Key.A && e.KeyboardDevice.Modifiers == ModifierKeys.Control)
        {
            e.Handled = true;
            SelectEverything();
            return;
        }

        var isAtTop = SelectedItems.Count < 2 ? SelectedIndex <= 0 : ReferenceEquals(FocusedItem, Items[0]);
        if (!e.Handled && isAtTop && e.KeyboardDevice.Modifiers == ModifierKeys.None && e.Key is Key.Up or Key.PageUp)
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
        else if (!e.Handled && e.Key is Key.Down or Key.PageDown && e.KeyboardDevice.Modifiers == ModifierKeys.None && Items.Count > 0 && ReferenceEquals(FocusedItem, Items[^1]))
        {
            // Nothing is newer. The key goes on, as nothing else would happen either.
            Conversation?.Network.App.OwnSound(SoundEvent.Edge);
        }
        else if (!e.Handled && e.Key is Key.PageUp or Key.PageDown && Preferences.ScrollsHalfPages && e.KeyboardDevice.Modifiers == ModifierKeys.None && SelectedIndex >= 0)
        {
            e.Handled = true;
            FocusRow(Items[HalfPageAway(e.Key == Key.PageUp ? -1 : 1)]);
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

        if (IsFollowing)
        {
            ScrollToEnd();
        }
    }

    private void OnLinesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        CheckPlaceSoon();
        if (e.Action == NotifyCollectionChangedAction.Add && IsFollowing && e.NewStartingIndex >= Items.Count - 3 && MayScroll())
        {
            ScrollToEnd();
        }
    }

    /// <summary>With focus in the list, only as far as the focused row stays on screen.</summary>
    private bool MayScroll() =>
        ScrollRules.MayMove(IsKeyboardFocusWithin && SelectedIndex >= 0, Items.Count - 1 - SelectedIndex, OnScreen().Visible);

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
            try
            {
                if (IsFollowing && Items.Count > 0 && MayScroll() && _scroller is { } scroll)
                {
                    // The last row can be taller than the list. Its height is only known after the first layout.
                    scroll.ScrollToEnd();
                    UpdateLayout();
                    if (IsFollowing && scroll.VerticalOffset < scroll.ScrollableHeight)
                    {
                        scroll.ScrollToEnd();
                        UpdateLayout();
                    }
                }
            }
            finally
            {
                _isScrollWaiting = false;
            }
        });
    }

    private void OnScrolled(object sender, ScrollChangedEventArgs e)
    {
        CheckPlaceSoon();

        // The extent is an estimate. It changes while scrolling, even without new messages.
        var changed = _lastCount != Items.Count;
        _lastCount = Items.Count;
        if (_isScrollWaiting || changed || e.VerticalChange == 0)
        {
            if (IsFollowing && e.ViewportHeightChange < 0)
            {
                ScrollToEnd();
            }

            return;
        }

        _movedAt++;
        IsFollowing = ScrollRules.IsAtEnd(OnScreen().Below);
        if (e.VerticalOffset == 0 && e.VerticalChange < 0 && e.ExtentHeight > e.ViewportHeight
            && (!IsKeyboardFocusWithin || IsWheeling))
        {
            OlderWanted?.Invoke(false);
        }
    }

    /// <summary>The mouse wheel is scrolling, whatever has focus.</summary>
    private bool IsWheeling => Environment.TickCount64 - _wheeledAt < 1000;
}
