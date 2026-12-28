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
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using AppleCat.Core;
using AppleCat.Core.Tests;
using AppleCat.Irc.Session;

namespace AppleCat.Tests;

/// <summary>Conversations beside each other in the main window, and dragging them into another order.</summary>
public partial class DescribedTests
{
    private static string NameOf(DependencyObject of) => AutomationProperties.GetName(of);

    private static void Arrange(FrameworkElement content, double width, double height)
    {
        content.Measure(new Size(width, height));
        content.Arrange(new Rect(0, 0, width, height));
        content.UpdateLayout();
    }

    /// <summary>Several channels in one buffer of the user's, of which they type to one.</summary>
    private static IEnumerable<string> LookAtOwnBuffers()
    {
        var app = new TestApp().App;
        var network = app.Networks[0];
        var (ants, bees, cats) = (network.Open("#ants", ConversationKind.Channel), network.Open("#bees", ConversationKind.Channel), network.Open("#cats", ConversationKind.Channel));
        app.Current = cats;
        var window = ChatWindow.Unseen(app);
        app.Splits.Changed += window.ShowSplits;
        app.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ChatApp.Current))
            {
                window.ShowSplits();
            }
        };
        window.ShowSplits();
        var made = app.AddWindow("insects", Levels.None)!;
        app.Hold(made, ants);
        app.Hold(made, bees);
        app.Current = made;
        var pane = window.Split.Active;
        string Now() => $"{pane.Shown?.Title} in {pane.Messages.Conversation?.Title}, {NameOf(pane.Box)}, {NameOf(pane.Messages)}, {window.Title}, \"{pane.Box.Text}\"";
        if (Now() != "#ants in insects, Message to #ants, insects messages, #ants in insects, Net - AppleCat, \"\"")
        {
            yield return $"A buffer with two channels shows {Now()}";
        }

        // What is written stays when the user goes to the other one, and not when they go elsewhere.
        pane.Box.Text = "buzz";
        app.Current = app.NeighborPart(1);
        if (app.Current != bees || !Now().StartsWith("#bees in insects, Message to #bees", StringComparison.Ordinal) || pane.Box.Text != "buzz" || ants.Draft.Length > 0)
        {
            yield return $"After going to the next channel, it is {Now()}, with \"{ants.Draft}\" kept for the one before";
        }

        app.Current = cats;
        if (pane.Shown != cats || pane.Box.Text.Length > 0 || bees.Draft != "buzz" || pane.Messages.Conversation != cats)
        {
            yield return $"After going to another buffer, it is {Now()}, with \"{bees.Draft}\" kept";
        }

        app.Current = made;
        app.CloseWindow(made);
        if (made.Parts.Count > 0 || !app.Conversations.Contains(ants) || pane.Shown == made)
        {
            yield return $"After the buffer was closed, it is {Now()}";
        }
    }

    private static IEnumerable<string> LookAtSplits()
    {
        var app = new TestApp().App;
        var network = app.Networks[0];
        var (ants, bees, cats) = (network.Open("#ants", ConversationKind.Channel), network.Open("#bees", ConversationKind.Channel), network.Open("#cats", ConversationKind.Channel));
        app.Current = ants;
        var window = ChatWindow.Unseen(app);
        app.Splits.Changed += window.ShowSplits;
        app.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ChatApp.Current))
            {
                window.ShowSplits();
            }
        };
        window.ShowSplits();
        string Now() => string.Join("|", window.Split.Panes.Select(p => $"{p.Shown?.Title}{(p == window.Split.Active ? "*" : "")}"));
        if (Now() != "#ants*" || NameOf(window.Split.Active.Box) != "Message" || NameOf(window.Split.Active.Topic) != "Topic")
        {
            yield return $"A window with one buffer has {Now()}, with {NameOf(window.Split.Active.Box)} and {NameOf(window.Split.Active.Topic)}";
        }

        var first = window.Split.Active;
        first.Box.Text = "half";
        FocusManager.SetFocusedElement(window, first.Box);
        app.Splits.Open(bees, isBelow: false);
        var second = window.Split.Active;
        if (Now() != "#ants|#bees*" || window.Split.Panes[0] != first)
        {
            yield return $"Opening one beside another shows {Now()}";
        }

        foreach (var (part, wanted) in new (DependencyObject, string)[]
        {
            (first.Box, "Message, #ants"), (second.Box, "Message, #bees"), (first.Topic, "Topic, #ants"), (second.Topic, "Topic, #bees"), (first.Messages, "#ants messages"), (second.Messages, "#bees messages"),
        })
        {
            if (NameOf(part) != wanted)
            {
                yield return $"Beside another, {wanted} is called {NameOf(part)}";
            }
        }

        if (FocusManager.GetFocusedElement(window) != second.Box)
        {
            yield return "The keyboard isn't in the buffer that was opened beside another";
        }

        // A click takes the user into a pane, and what is written stays in each.
        second.Box.Text = "other";
        first.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left) { RoutedEvent = Mouse.PreviewMouseDownEvent });
        if (app.Current != ants || window.Split.Active != first || first.Box.Text != "half" || second.Box.Text != "other")
        {
            yield return $"A click in the first one makes {app.Current?.Title} the open one, with {first.Box.Text} and {second.Box.Text}";
        }

        PassUntil(() => FocusManager.GetFocusedElement(window) == first.Box);
        if (FocusManager.GetFocusedElement(window) != first.Box)
        {
            yield return "A click on what takes no focus leaves the keyboard in the other buffer";
        }

        app.Splits.Swap();
        if (Now() != "#bees|#ants*" || window.Split.Panes[1] != first)
        {
            yield return $"Swapped, they are {Now()}";
        }

        // One that isn't in view comes in place of the one that the user is at.
        app.Current = cats;
        if (Now() != "#bees|#cats*" || NameOf(first.Box) != "Message, #cats" || first.Box.Text.Length > 0 || ants.Draft != "half")
        {
            yield return $"Going to a third one shows {Now()}, with {NameOf(first.Box)}, \"{first.Box.Text}\" in it and \"{ants.Draft}\" kept";
        }

        app.Current = bees;
        var content = (FrameworkElement)window.Content!;
        window.Content = null;
        using (Unseen(content, 1400, 700))
        {
            var (panes, area) = (window.Split.Panes, window.Split.Area);
            Point At(ChatPane pane) => pane.TranslatePoint(new Point(), area);
            if (area.Now != (false, false) || At(panes[1]).X <= panes[0].ActualWidth / 2 || At(panes[1]).Y != 0)
            {
                yield return $"In a wide window they are {area.Now}, the second at {At(panes[1])}";
            }

            var parts = Enumerable.Range(0, System.Windows.Media.VisualTreeHelper.GetChildrenCount(area)).Select(i => System.Windows.Media.VisualTreeHelper.GetChild(area, i)).ToList();
            if (parts is not [ChatPane left, SplitSizer, ChatPane right] || left != panes[0] || right != panes[1])
            {
                yield return "Swapped, a screen reader finds them in the order from before";
            }

            area.UpdateLayout();
            area.Limit(0, isDragging: true);
            if (area.ColumnDefinitions[0].MinWidth != SplitArea.LeastWidth || area.ColumnDefinitions[2].MinWidth != SplitArea.LeastWidth)
            {
                yield return "The mouse can make a split too small to read in";
            }

            area.Limit(0, isDragging: false);
            app.Splits.Resize(app.Splits.All[0], 70);
            area.UpdateLayout();
            if (Math.Abs((panes[0].ActualWidth / (panes[0].ActualWidth + panes[1].ActualWidth)) - 0.7) > 0.02)
            {
                yield return $"With 70 percent, the first is {panes[0].ActualWidth:F0} wide and the second {panes[1].ActualWidth:F0}";
            }

            var sizer = Shown<SplitSizer>(area).Single();
            if (NameOf(sizer) != "Size of #bees, 70%" || !sizer.Focusable || !sizer.IsTabStop)
            {
                yield return $"What is between them is called {NameOf(sizer)}, and can{(sizer.Focusable ? "" : "'t")} have the keyboard";
            }

            // It asks the real keyboard, on which someone may be holding Ctrl or Shift just now.
            var isHeld = Keyboard.Modifiers != ModifierKeys.None;
            sizer.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(sizer), 0, Key.Left) { RoutedEvent = Keyboard.KeyDownEvent });
            isHeld |= Keyboard.Modifiers != ModifierKeys.None;
            if (!isHeld && app.Splits.PercentOf(app.Splits.All[0]) != 65)
            {
                yield return $"The left arrow makes 70 percent {app.Splits.PercentOf(app.Splits.All[0])}";
            }

            Arrange(content, 620, 700);
            if (area.Now != (true, false) || At(panes[1]).Y <= 0)
            {
                yield return $"In a narrow window they are {area.Now}, the second at {At(panes[1])}";
            }

            Arrange(content, 620, 330);
            if (area.Now is not (_, true) || !panes[0].IsVisible || panes[1].IsVisible || panes[0].Box.ActualHeight <= 0)
            {
                yield return $"In a small window they are {area.Now}, and the open one is {(panes[0].IsVisible ? "" : "not ")}seen";
            }

            app.Current = cats;
            area.UpdateLayout();
            if (panes[0].IsVisible || !panes[1].IsVisible)
            {
                yield return "In a small window, the one that the user goes to doesn't come into view";
            }

            Arrange(content, 1400, 700);
            foreach (var pane in panes)
            {
                // The title is seen only: the parts have it in their names.
                var peer = UIElementAutomationPeer.CreatePeerForElement(pane.Closer);
                if (pane.Closer.Focusable || peer.GetName() != "Close split" || Shown<GroupTitle>(pane).Any(t => UIElementAutomationPeer.CreatePeerForElement(t) is not null))
                {
                    yield return "The title of a split is read, or its button takes focus";
                }
            }
        }

        app.Splits.Close(cats);
        if (Now() != "#bees*" || NameOf(window.Split.Active.Box) != "Message" || FocusManager.GetFocusedElement(window) != window.Split.Active.Box)
        {
            yield return $"With one closed there is {Now()}, with {NameOf(window.Split.Active.Box)}, and the keyboard is at {FocusManager.GetFocusedElement(window)}";
        }

        app.Splits.Open(ants, isBelow: true);
        if (NameOf(window.Split.Active.Box) != "Message, #ants" || Now() != "#bees|#ants*")
        {
            yield return $"Opened below, it is called {NameOf(window.Split.Active.Box)}";
        }
    }

    /// <summary>A bouncer comes into the list and the tabs, and leaves them, without leaving anything behind.</summary>
    private static IEnumerable<string> LookAtHiddenBouncer()
    {
        var app = new TestApp().App;
        var bouncer = app.AddNetwork(new NetworkConfig { Name = "soju", Host = "bnc.example", Nick = "me", Bouncer = BouncerKind.Soju, BouncerUser = "me", ConnectAtStart = true });
        var tree = new ConversationTree(app);
        var tabs = new ConversationTabs(app);
        tree.Changed += tabs.Refresh;
        bool IsIn(Conversation c) => tree.Items.OfType<ConversationNode>().Any(n => n.Conversation == c || n.Items.OfType<ConversationNode>().Any(i => i.Conversation == c));
        string? Wrong(string when, bool isWanted, params Conversation[] all) => all.FirstOrDefault(c => IsIn(c) != isWanted) is { } its
            ? $"{when}, {(its.Title.Length > 0 ? its.Title : "the bouncer")} {(isWanted ? "isn't" : "is")} in the list" : null;
        var chat = bouncer.Open("BouncerServ", ConversationKind.Chat);
        List<string?> wrong = [Wrong("At first", false, bouncer.Server, chat)];
        app.Current = bouncer.Server;
        wrong.Add(Wrong("When opened", true, bouncer.Server, chat));
        if (tree.Items.IndexOf(tree.Items.OfType<ConversationNode>().FirstOrDefault(n => n.Conversation == bouncer.Server)) != 1)
        {
            wrong.Add("The bouncer isn't at its place among the networks");
        }

        app.Current = app.Networks[0].Server;
        wrong.Add(Wrong("When left", false, bouncer.Server, chat));
        app.Networks[0].Open("#ants", ConversationKind.Channel);
        wrong.Add(Wrong("Afterwards", true, app.Networks[0].Find("#ants")!));
        app.Preferences.ShowsBouncers = true;
        app.ApplyPreferences();
        wrong.Add(Wrong("With the setting", true, bouncer.Server, chat));
        tabs.Release();
        return wrong.OfType<string>();
    }

    private static IEnumerable<string> LookAtDragging()
    {
        var app = new TestApp().App;
        var network = app.Networks[0];
        foreach (var name in new[] { "#ants", "#bees", "#cats" })
        {
            network.Open(name, ConversationKind.Channel);
        }

        var tree = new ConversationTree(app);
        foreach (var problem in Drag(tree, app, isAcross: false))
        {
            yield return "In the list: " + problem;
        }

        app.ListOrder.SortByName(network);
        var tabs = new ConversationTabs(app);
        tree.Changed += tabs.Refresh;
        tabs.RaiseEvent(new TextCompositionEventArgs(Keyboard.PrimaryDevice, new TextComposition(InputManager.Current, tabs, "b")) { RoutedEvent = TextCompositionManager.TextInputEvent });
        if (tabs.SelectedConversation?.Name != "#bees")
        {
            yield return $"The letter b goes to {tabs.SelectedConversation?.Name} in the tabs";
        }

        foreach (var problem in Drag(tabs, app, isAcross: true))
        {
            yield return "In the tabs: " + problem;
        }

        tabs.Release();
    }

    private static IEnumerable<string> Drag<T>(T on, ChatApp app, bool isAcross)
        where T : ItemsControl, IConversationPlaces
    {
        List<string> said = [];
        app.Announcer.Answered += said.Add;
        var network = app.Networks[0];
        string Now() => string.Join(" ", network.Conversations.Skip(1).Select(c => c.Title));
        Conversation Of(string name) => network.Find(name)!;
        var drag = new ConversationDrag<T>(on, app, isAcross);
        using var source = Unseen(on, 900, 400);
        PassUntil(() => on.BoundsOf(Of("#cats")) is { Height: > 0 });
        Point In(string name, double part)
        {
            var bounds = on.BoundsOf(Of(name))!.Value;
            return new(bounds.X + (bounds.Width * (isAcross ? part : 0.5)), bounds.Y + (bounds.Height * (isAcross ? 0.5 : part)));
        }

        var start = In("#ants", 0.5);
        drag.Press(Of("#ants"), start);
        if (drag.MoveTo(new(start.X + 3, start.Y + 3)) || drag.IsDragging || drag.Drop() || Now() != "#ants #bees #cats")
        {
            yield return "a click with a small move drags something";
        }

        drag.Press(Of("#ants"), start);
        if (!drag.MoveTo(In("#cats", 0.9)) || drag.Place is not { To: 2, IsAfter: true } place || place.Beside != Of("#cats"))
        {
            yield return $"dragged past the last one, it would land at {drag.Place}";
        }
        else if (drag.LineAt(place) is not { } line || on.BoundsOf(Of("#cats"))!.Value is var last && Math.Abs(isAcross ? line.X - last.Right : line.Y - last.Bottom) > 3)
        {
            yield return $"the line is at {drag.LineAt(place)}, and the last one at {on.BoundsOf(Of("#cats"))}";
        }

        drag.Cancel();
        if (drag.Drop() || Now() != "#ants #bees #cats" || said.Count > 0)
        {
            yield return $"canceled, it makes {Now()}";
        }

        drag.Press(Of("#ants"), start);
        drag.MoveTo(In("#cats", 0.9));
        drag.MoveTo(new(5000, 5000));
        if (drag.Place is not null || !drag.Drop() || Now() != "#ants #bees #cats")
        {
            yield return $"let go far away, it makes {Now()}";
        }

        drag.Press(Of("#ants"), start);
        drag.MoveTo(In("#cats", 0.9));
        if (!drag.Drop() || Now() != "#bees #cats #ants" || said is not [var told] || !told.StartsWith("#ants, ", StringComparison.Ordinal))
        {
            yield return $"dragged to the end, it makes {Now()}, and says {string.Join("|", said)}";
        }

        on.UpdateLayout();
        PassUntil(() => on.BoundsOf(Of("#ants")) is { } a && on.BoundsOf(Of("#cats")) is { } c && (isAcross ? a.X > c.X : a.Y > c.Y));
        drag.Press(Of("#ants"), In("#ants", 0.5));
        drag.MoveTo(In("#bees", 0.1));
        if (!drag.Drop() || Now() != "#ants #bees #cats")
        {
            yield return $"dragged back to the start, it makes {Now()}";
        }

        app.Announcer.Answered -= said.Add;
    }
}
