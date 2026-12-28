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
using System.Windows.Documents;
using System.Windows.Media;
using AppleCat.Core;
using AppleCat.Core.Tests;
using AppleCat.Irc.Protocol;
using AppleCat.Irc.Session;

namespace AppleCat.Tests;

/// <summary>The colors of people, networks and new messages, as the lists draw them. Nothing is shown.</summary>
public sealed class PeopleColorTests
{
    private static void Run(Action test)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                // The thread of the windows, as in the app.
                SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext());
                test();
            }
#pragma warning disable CA1031 // It is thrown again below, on the thread of the test.
            catch (Exception e)
#pragma warning restore CA1031
            {
                failure = e;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure is not null)
        {
            // As it was thrown, so that a skipped test counts as skipped.
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(failure);
        }
    }

    private static IEnumerable<T> Parts<T>(DependencyObject from) =>
        LogicalTreeHelper.GetChildren(from).OfType<DependencyObject>().SelectMany(Parts<T>).Concat(from is T it ? [it] : []);

    [Fact]
    public void A_network_tells_what_is_new_while_its_buffers_are_put_away() => Run(() =>
    {
        var app = new TestApp().App;
        var network = app.Networks[0];
        app.Current = network.Server;
        var cats = network.Open("#cats", ConversationKind.Channel);
        var node = new ConversationNode(network.Server);
        node.Items.Add(new ConversationNode(cats));
        var count = Parts<TextBlock>((Border)node.Header).First();
        void Says(string text) => network.Handle(new MessageEvent
        {
            Conversation = "#cats",
            Sender = new("ann", "user", "host.test"),
            Text = text,
            Kind = MessageKind.Message,
            Time = DateTimeOffset.UtcNow,
        });
        var before = AutomationProperties.GetName(node);
        Says("hello");
        Assert.Equal(("", before), (count.Text, AutomationProperties.GetName(node)));
        node.IsExpanded = false;
        Assert.Equal(("1", before + ", in its buffers 1 unread"), (count.Text, AutomationProperties.GetName(node)));
        Says($"{network.Nick}: you too");
        Assert.Equal(("2 @", before + ", in its buffers 1 mention, 2 unread"), (count.Text, AutomationProperties.GetName(node)));
        if (!SystemParameters.HighContrast)
        {
            Assert.NotEqual(DependencyProperty.UnsetValue, count.ReadLocalValue(TextBlock.ForegroundProperty));
        }

        node.IsExpanded = true;
        Assert.Equal(("", before), (count.Text, AutomationProperties.GetName(node)));
    });

    [Fact]
    public void A_conversation_has_the_mark_of_its_network_and_the_color_of_what_is_new() => Run(() =>
    {
        Assert.SkipWhen(SystemParameters.HighContrast, "Windows has a contrast theme, which has none of these colors");
        var app = new TestApp().App;
        var network = app.Networks[0];
        var cats = network.Open("#cats", ConversationKind.Channel);
        app.Current = network.Server;
        var node = new ConversationNode(cats);
        var frame = (Border)node.Header;
        var mark = Parts<Border>(frame).First(b => b.CornerRadius.TopLeft == 2);
        var name = Parts<TextBlock>(frame).Last();
        bool IsColored() => name.ReadLocalValue(TextBlock.ForegroundProperty) != DependencyProperty.UnsetValue;
        Assert.Equal(Visibility.Collapsed, mark.Visibility);
        Assert.False(IsColored());

        network.Config.Color = "blue";
        node.Redraw();
        Assert.Equal(Visibility.Visible, mark.Visibility);
        Assert.Equal(Readable.From(network.MarkOn(Theme.Colors)!.Value), ((SolidColorBrush)mark.Background).Color);

        // Screen readers have nothing for it.
        Assert.Null(UIElementAutomationPeer.CreatePeerForElement(mark));

        network.Handle(new MessageEvent
        {
            Conversation = "#cats",
            Sender = new("ann", "user", "host.test"),
            Text = $"{network.Nick}: hello",
            Kind = MessageKind.Message,
            Time = DateTimeOffset.UtcNow,
        });
        Assert.Equal(ActivityKind.Mention, cats.Activity);
        Assert.True(IsColored());
        cats.IsMuted = true;
        Assert.False(IsColored());
        cats.IsMuted = false;
        Assert.True(IsColored());
        app.Preferences.ColorsActivity = false;
        node.Redraw();
        Assert.False(IsColored());
        node.Release();
    });

    [Fact]
    public void A_nick_is_drawn_in_the_color_that_it_was_given() => Run(() =>
    {
        Assert.SkipWhen(SystemParameters.HighContrast, "Windows has a contrast theme, which has none of these colors");
        var app = new TestApp().App;
        var network = app.Networks[0];
        var p = new Preferences { Theme = ThemeChoice.Light, ColorsNicks = false };
        Assert.Null(ConversationColors.OfNick(network, "ann", isOwn: false, p));
        var run = new Run("ann");
        Assert.False(ConversationColors.TintOwn(run, network, "ann", p));
        Assert.Null(network.SetNickColor("ann", "purple"));
        Assert.True(ConversationColors.TintOwn(run, network, "ANN", p));
        Assert.Equal(Color.FromRgb(0x80, 0, 0x80), ((SolidColorBrush)run.Foreground).Color);

        // Without one of their own, only messages have automatic colors.
        p.ColorsNicks = true;
        Assert.False(ConversationColors.TintOwn(run, network, "bob", p));
        Assert.NotNull(ConversationColors.OfNick(network, "bob", isOwn: false, p));
    });

    [Fact]
    public void Colors_can_be_taken_away_and_wrong_ones_are_not_shown() => Run(() =>
    {
        var app = new TestApp().App;
        var network = app.Networks[0];
        Assert.Null(network.SetNickColor("ann", "purple"));
        var window = new NickColorWindow(null, network, "ann");
        var field = Parts<TextBox>(window).First(b => AutomationProperties.GetName(b).StartsWith("Color", StringComparison.Ordinal));
        Assert.Equal("purple", field.Text);
        field.Text = "nothing like it";
        List<string> said = [];
        app.Announcer.Answered += said.Add;
        Parts<Button>(window).First(b => b.Content is "_Automatic").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        Assert.Equal("", field.Text);
        Assert.Equal(["Automatic color"], said);

        // Nothing is kept before OK.
        Assert.NotNull(network.ColorOf("ann"));
        window.Close();
    });
}
