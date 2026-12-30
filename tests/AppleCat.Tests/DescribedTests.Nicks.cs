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

using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using AppleCat.Core;

namespace AppleCat.Tests;

public partial class DescribedTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task Running_setup_again_changes_the_usual_nick(bool stated) => windows.Run(() =>
    {
        var t = WindowThread.Make(TwoServers());
        var app = t.App;
        if (stated)
        {
            app.Preferences.UsualNick = "me";
        }

        var blank = app.AddNetwork(new NetworkConfig { Name = "B", Nick = "", ConnectAtStart = false });
        var different = app.AddNetwork(new NetworkConfig { Name = "C", Nick = "also", ConnectAtStart = false });
        var window = new SetupWindow(null!, app);
        try
        {
            var nick = LogicalTree(window).OfType<TextBox>().Single(box => AutomationProperties.GetName(box) == "Nick");
            Assert.Equal("me", nick.Text);
            nick.Text = "ann";
            Assert.True(window.ApplyNick(_ => false, text => Assert.Fail(text)));
            Assert.Equal("ann", app.UsualNick);
            Assert.Equal("ann", t.Network.Config.Nick);
            Assert.Equal("ann", blank.Config.Nick);
            Assert.Equal("also", different.Config.Nick);
        }
        finally
        {
            window.Close();
        }
    });

    [Theory]
    [InlineData("1ann", false)]
    [InlineData("ann!", true)]
    public Task Setup_explains_unusual_nicks(string name, bool canUse) => windows.Run(() =>
    {
        var t = WindowThread.Make(TwoServers());
        var window = new SetupWindow(null!, t.App);
        try
        {
            var nick = LogicalTree(window).OfType<TextBox>().Single(box => AutomationProperties.GetName(box) == "Nick");
            nick.Text = name;
            List<string> questions = [];
            List<string> problems = [];
            Assert.False(window.ApplyNick(text => { questions.Add(text); return false; }, problems.Add));
            Assert.Equal("me", t.Network.Config.Nick);
            Assert.Equal(canUse ? 1 : 0, questions.Count);
            Assert.Equal(canUse ? 0 : 1, problems.Count);
            if (canUse)
            {
                Assert.True(window.ApplyNick(_ => true, text => Assert.Fail(text)));
                Assert.Equal(name, t.Network.Config.Nick);
            }
        }
        finally
        {
            window.Close();
        }
    });

    [Theory]
    [InlineData("1ann", false)]
    [InlineData("ann!", true)]
    public Task Connecting_without_a_nick_gets_the_same_checks(string name, bool canUse) => windows.Run(() =>
    {
        var t = WindowThread.Make(new NetworkConfig { Name = "Net", ConnectAtStart = false, Nick = "" });
        var answers = new Queue<string>([name, "ann"]);
        List<string> questions = [];
        List<string> problems = [];
        Assert.True(NetworksWindow.HasNick(t.App, t.Network, _ => answers.Dequeue(), text => { questions.Add(text); return false; }, problems.Add));
        Assert.Equal("ann", t.Network.Config.Nick);
        Assert.Equal(canUse ? 1 : 0, questions.Count);
        Assert.Equal(canUse ? 0 : 1, problems.Count);
    });

    private static void Expects(TextBox box, InputScopeNameValue kind)
    {
        Assert.NotNull(box.InputScope);
        Assert.Equal(kind, Assert.Single(box.InputScope.Names.Cast<InputScopeName>()).NameValue);
    }

    [Fact]
    public Task The_keyboard_knows_nicks_and_real_names() => windows.Run(() =>
    {
        var t = WindowThread.Make(TwoServers());
        var setup = new SetupWindow(null!, t.App);
        var editor = new NetworkEditor(null!, t.App, t.Network.Config.Copy(), false);
        try
        {
            Expects(LogicalTree(setup).OfType<TextBox>().Single(box => AutomationProperties.GetName(box) == "Nick"), InputScopeNameValue.LogOnName);
            Expects(NetworkField<TextBox>(editor, "Nick"), InputScopeNameValue.LogOnName);
            Expects(NetworkField<TextBox>(editor, "Username (ident)"), InputScopeNameValue.LogOnName);
            Expects(NetworkField<TextBox>(editor, "Real name"), InputScopeNameValue.PersonalFullName);
        }
        finally
        {
            setup.Close();
            editor.Close();
        }
    });

    [Fact]
    public Task The_keyboard_knows_the_address_for_registering() => windows.Run(() =>
    {
        var window = new FieldsWindow(null!, "Register", null, RegisterAccount.Account("ann"), RegisterAccount.Email(true));
        try
        {
            var fields = LogicalTree(window).OfType<TextBox>().ToList();
            Expects(fields[0], InputScopeNameValue.LogOnName);
            Expects(fields[1], InputScopeNameValue.EmailSmtpAddress);
        }
        finally
        {
            window.Close();
        }
    });
}
