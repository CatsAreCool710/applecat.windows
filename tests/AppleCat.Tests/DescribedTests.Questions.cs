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
using AppleCat.Core;
using AppleCat.Core.Tests;
using Xunit;

namespace AppleCat.Tests;

public partial class DescribedTests
{
    [Theory]
    [InlineData("_Delete", null, false)]
    [InlineData("_Connect", null, true)]
    [InlineData("_Save", "_Discard", true)]
    public Task A_question_names_the_actions_and_keeps_its_default(string action, string? other, bool accepts) => windows.Run(() =>
    {
        const string question = "What should happen to this buffer?";
        var window = ChoiceWindow.Question(null, "Buffer", question, action, other, accepts);
        try
        {
            var all = LogicalTree(window).ToList();
            var note = Assert.Single(all.OfType<TextBox>());
            Assert.True(note.IsReadOnly);
            Assert.Equal(question, note.Text);
            var buttons = all.OfType<Button>().ToList();
            string[] expected = other is null ? [action, "Cancel"] : [action, other, "Cancel"];
            Assert.Equal(expected, buttons.Select(b => b.Content));
            Assert.Equal("Cancel", Assert.Single(buttons, b => b.IsCancel).Content);
            var usual = Assert.Single(buttons, b => b.IsDefault);
            Assert.Equal(accepts ? action : "Cancel", usual.Content);
            Assert.Equal(question, AutomationProperties.GetHelpText(usual));
        }
        finally
        {
            window.Close();
        }
    });

    [Theory]
    [InlineData("Settings", false)]
    [InlineData("Networks", false)]
    [InlineData("Links", false)]
    [InlineData("File transfers and direct chats", false)]
    [InlineData("Join channel", true)]
    [InlineData("Private chat", true)]
    public Task Dots_in_the_menu_mean_there_is_more_to_choose(string label, bool asks) => windows.Run(() =>
    {
        var t = WindowThread.Make();
        var room = t.Network.Open("#cats", ConversationKind.Channel);
        var line = new ChatLine(t.App.Wording) { Kind = LineKind.Message, Text = "cat", Time = t.App.Clock.GetUtcNow() };
        var window = WindowOf(t.App);
        var names = TitlesIn(window.MenusFor(room, line, "ann").First().Items).Concat(TitlesIn(window.BufferMenuFor(room))).ToList();
        var exact = asks ? label + "…" : label;
        Assert.Contains(exact, names);
        Assert.DoesNotContain(asks ? label : label + "…", names);
    });

    private static IEnumerable<string> TitlesIn(ItemCollection items)
    {
        foreach (var item in items.OfType<MenuItem>())
        {
            yield return LabelOf(item);
            foreach (var name in TitlesIn(item.Items))
            {
                yield return name;
            }
        }
    }

    [Fact]
    public Task Upload_file_still_asks_for_a_file() => windows.Run(async () =>
    {
        using var server = new ScriptedServer();
        await using var t = new TestApp(server.Config()) { Server = server };
        t.App.Preferences.UploadSite = "https://files.example/upload";
        await t.Network.ConnectAsync();
        await server.Accept();
        await t.Until(() => t.Network.ConnectedFor is not null, "connected");
        var room = t.App.Current = t.Network.OpenChat("ann");
        var names = TitlesIn(WindowOf(t.App).BufferMenuFor(room)).ToList();
        Assert.Contains("Upload file…", names);
        Assert.DoesNotContain("Upload file", names);
    });
}
