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
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using AppleCat.Core;

namespace AppleCat.Tests;

public partial class DescribedTests
{
    [Theory]
    [InlineData("Levels")]
    [InlineData("Networks")]
    [InlineData("Buffer")]
    [InlineData("Sounds")]
    [InlineData("People")]
    public Task Switches_in_lists_can_be_turned_on_and_off_by_name(string which) => windows.Run(() =>
    {
        var app = WindowThread.Make(new NetworkConfig { Name = "Net", ConnectAtStart = false }).App;
        app.Preferences.SoundsOfPeople = [new PersonSound { Who = "ann", Sound = "message", IsPaused = true }];
        var cats = app.Networks[0].Open("#cats", ConversationKind.Channel);
        app.Current = cats;
        Dialog window = which switch
        {
            "Levels" => new LevelsWindow(null!, "Choose levels", Levels.None),
            "Networks" => new ImportWindow(null, app, Importing.Read("N=Example\nS=irc.example.org/6697\nJ=#cats\n")),
            "Buffer" => new OwnBufferWindow(null!, app, null, cats),
            _ => SettingsFor(app),
        };
        try
        {
            RowList list;
            if (window is SettingsWindow settings)
            {
                var pages = LogicalTree(settings).OfType<Pages>().Single();
                list = Setting<RowList>(settings, which == "People" ? "People with a sound" : "Sound events");
                pages.Select(pages.Forms.ToList().FindIndex(f => LogicalTree(f).Contains(list)));
            }
            else
            {
                list = LogicalTree(window).OfType<RowList>().Single();
            }

            var content = (FrameworkElement)window.Content;
            window.Content = null;
            using var source = Unseen(content, 1050, 780);
            var rows = UIElementAutomationPeer.CreatePeerForElement(list).GetChildren().Where(c => c.GetAutomationControlType() == AutomationControlType.ListItem).ToList();
            var index = which == "Levels" ? 1 : 0;
            var row = rows[index];
            var toggle = Assert.IsAssignableFrom<IToggleProvider>(row.GetPattern(PatternInterface.Toggle));
            var name = row.GetName();
            Assert.NotEmpty(name);
            Assert.DoesNotContain(", on", name, StringComparison.Ordinal);
            Assert.DoesNotContain(", off", name, StringComparison.Ordinal);
            Assert.DoesNotContain(", paused", name, StringComparison.Ordinal);
            var state = toggle.ToggleState;
            Assert.Equal(list.Items[index].ToString()!.Contains(which == "People" ? ", paused" : ", off", StringComparison.Ordinal) ? ToggleState.Off : ToggleState.On, state);
            List<(AutomationPeer Peer, ToggleState Before, ToggleState After)> changes = [];
            list.ReportSwitch += (peer, before, after) => changes.Add((peer, before, after));
            toggle.Toggle();
            Assert.Equal((row, state, toggle.ToggleState), Assert.Single(changes));
            Assert.Equal(state == ToggleState.On ? ToggleState.Off : ToggleState.On, toggle.ToggleState);
            Assert.Equal(name, row.GetName());
            Assert.Equal(index, list.SelectedIndex);
            toggle.Toggle();
            Assert.Equal(2, changes.Count);
            Assert.Equal((row, changes[0].After, state), changes[1]);
            Assert.Equal(state, toggle.ToggleState);
        }
        finally
        {
            window.Close();
        }
    });

    [Fact]
    public Task Ordinary_rows_are_not_switches() => windows.Run(() =>
    {
        var list = new RowList("Names");
        list.Refill(["ann"], name => name);
        using var source = Unseen(list, 360, 150);
        var row = Assert.Single(UIElementAutomationPeer.CreatePeerForElement(list).GetChildren(), peer => peer.GetAutomationControlType() == AutomationControlType.ListItem);
        Assert.Null(row.GetPattern(PatternInterface.Toggle));
    });
}
