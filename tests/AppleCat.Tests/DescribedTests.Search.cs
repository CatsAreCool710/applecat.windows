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

using System.Collections.Immutable;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using AppleCat.Core;
using AppleCat.Core.Tests;
using Xunit;

namespace AppleCat.Tests;

public partial class DescribedTests
{
    [Theory]
    [InlineData("words")]
    [InlineData("nick")]
    [InlineData("neither")]
    public Task A_search_keeps_its_words_and_leaves_you_typing(string changed) => windows.Run(async () =>
    {
        var t = WindowThread.Make();
        var room = t.Network.Open("#cats", ConversationKind.Channel);
        var waiting = new TaskCompletionSource<ImmutableArray<FoundLine>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var search = new SearchWindow(null!, t.App, room, "nap");
        try
        {
            var fields = LogicalTree(search).OfType<TextBox>().ToList();
            var list = Assert.Single(LogicalTree(search).OfType<RowList>());
            var looking = search.SearchAsync(() => true, waiting.Task);
            Assert.False(looking.IsCompleted);
            if (changed == "words")
            {
                fields[0].Text = "treats";
            }
            else if (changed == "nick")
            {
                fields[1].Text = "bob";
            }

            waiting.SetResult([new(t.Network.Config.Id, "#cats", new(t.App.Clock.GetUtcNow(), LineKind.Message, "ann", "a nap"))]);
            await looking;
            var hit = Assert.IsType<Hit>(Assert.Single(list.Items.Cast<object>()));
            Assert.Equal("a nap", hit.Found.Line.Text);
            Assert.Equal("nap", search.Words);
            Assert.Equal(changed == "neither" ? 0 : -1, list.SelectedIndex);
            fields[0].Text = "one more change";
            Assert.Equal("nap", search.Words);
        }
        finally
        {
            search.Close();
        }
    });
}
