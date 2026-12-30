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
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using AppleCat.Core;
using AppleCat.Core.Tests;

namespace AppleCat.Tests;

public partial class DescribedTests
{
    [Fact]
    public Task The_message_box_is_before_the_button_with_the_nick() => windows.Run(() =>
    {
        var window = ChatWindow.Unseen(WindowThread.Make().App);
        var pane = window.Split.Active;
        pane.Nick.Visibility = Visibility.Visible;
        var row = Assert.IsType<Grid>(pane.Box.Parent);
        var content = (FrameworkElement)window.Content!;
        window.Content = null;
        using var source = Unseen(content, 1000, 600);
        var children = new FrameworkElementAutomationPeer(row).GetChildren().OfType<FrameworkElementAutomationPeer>().Select(p => p.Owner).ToList();
        Assert.Contains(pane.Box, children);
        Assert.Contains(pane.Nick, children);
        Assert.True(children.IndexOf(pane.Box) < children.IndexOf(pane.Nick), "The button comes before the message box");
        Assert.False(pane.Nick.IsTabStop);
        Assert.False(pane.Nick.Focusable);
        Assert.Equal(Grid.GetRow(pane.Box), Grid.GetRow(pane.Nick));
        Assert.Equal(0, Grid.GetColumn(pane.Nick));
        Assert.Equal(1, Grid.GetColumn(pane.Box));
    });

    [Fact]
    public Task Deleting_saved_history_of_a_channel_leaves_the_other_network_alone() => windows.Run(async () =>
    {
        var first = new NetworkConfig { Name = "First", ConnectAtStart = false };
        var second = new NetworkConfig { Name = "Second", ConnectAtStart = false };
        await using var t = new TestApp(settings: new Settings { Networks = [first, second] });
        foreach (var config in new[] { first, second })
        {
            t.App.History.Add(config.Id, "#ants", new StoredLine(t.App.Clock.GetUtcNow(), LineKind.Message, "ann", config.Name));
        }

        var rows = await t.App.KeptAsync();
        Assert.Equal(2, rows.Count);
        var row = Assert.Single(rows, s => s.NetworkId == second.Id);
        List<string> asked = [];
        Task<bool> Delete(bool yes) => SavedHistoryWindow.DeleteAsync(t.App, row.NetworkId, row.Name, "#ants on Second", question =>
        {
            asked.Add(question);
            return yes;
        }, text => Assert.Fail(text));
        Assert.False(await Delete(false));
        Assert.Equal(2, (await t.App.KeptAsync()).Count);
        Assert.True(await Delete(true));
        Assert.Equal(2, asked.Count);
        Assert.All(asked, text => Assert.Contains("#ants on Second", text, StringComparison.Ordinal));
        Assert.Equal(first.Id, Assert.Single(await t.App.KeptAsync()).NetworkId);
    });

    private sealed class UploadSite : HttpMessageHandler
    {
        public TaskCompletionSource Ready { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            await Ready.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);
            return new(System.Net.HttpStatusCode.Created) { Content = new StringContent("https://files.example/here") };
        }
    }

    [Fact]
    public Task What_is_written_in_each_split_goes_to_its_channel() => windows.Run(async () =>
    {
        using var server = new ScriptedServer();
        using var site = new UploadSite();
        await using var t = new TestApp(server.Config("#ants", "#bees"), web: site) { Server = server };
        await t.Network.ConnectAsync();
        await server.Accept();
        await server.Expect("JOIN");
        await server.Send(":me!u@h JOIN #ants", ":me!u@h JOIN #bees");
        await t.Until(() => t.Network.Find("#ants")?.IsIn == true && t.Network.Find("#bees")?.IsIn == true, "joined both channels");
        var ants = t.Conversation("#ants");
        var bees = t.Conversation("#bees");
        t.App.Current = ants;
        var window = ChatWindow.Unseen(t.App);
        window.ShowSplits();
        var first = window.Split.Active;
        t.App.Splits.Open(bees, isBelow: false);
        Assert.Equal(2, window.Split.Panes.Count);
        var second = window.Split.Active;
        Assert.Same(ants, first.Shown);
        Assert.Same(bees, second.Shown);
        var content = (FrameworkElement)window.Content!;
        window.Content = null;
        using var source = Unseen(content, 1400, 700);
        void Send(ChatPane pane, string text)
        {
            pane.Box.Text = text;
            pane.Box.RaiseEvent(new KeyEventArgs(new Held(), source, 0, Key.Enter) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
        }

        Send(first, "one");
        Assert.Equal("PRIVMSG #ants one", await server.Expect("PRIVMSG"));
        Send(second, "two");
        Assert.Equal("PRIVMSG #bees two", await server.Expect("PRIVMSG"));

        t.App.Preferences.UploadSite = "https://files.example/upload";
        t.App.Preferences.PasteAsksFrom = 3;
        t.App.Preferences.LongPaste = LongPaste.Upload;
        const string Long = "one\ntwo\nthree\nfour\nfive\nsix";
        Assert.NotNull(PasteGuard.Asks(ants, Long));
        Assert.Equal(PasteChoice.Upload, PasteGuard.Usual(ants, Long));
        try
        {
            Send(first, Long);
            Assert.Same(ants, Assert.Single(t.App.Uploads.Running).Where);
            t.App.Current = bees;
            second.Box.Text = "more";
        }
        finally
        {
            site.Ready.SetResult();
            await t.Until(() => t.App.Uploads.Running.Count == 0, "the upload ended");
        }

        Assert.Contains("https://files.example/here", first.Box.Text, StringComparison.Ordinal);
        Assert.Equal("more", second.Box.Text);
        Assert.Same(bees, t.App.Current);
    });
}
