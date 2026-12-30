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
}
