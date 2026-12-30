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

using System.IO;
using System.Windows;
using System.Windows.Controls;
using AppleCat.Core;
using AppleCat.Core.Extensions;

namespace AppleCat.Tests;

public partial class DescribedTests
{
    [Theory]
    [InlineData("scripts", "Can't update")]
    [InlineData("catalog", "Can't install")]
    [InlineData("logs", "Stopped. 4 lines added")]
    public Task Closing_during_the_work_still_gives_an_answer(string which, string answer) => windows.Run(async () =>
    {
        var app = WindowThread.Make().App;
        if (which == "catalog")
        {
            var result = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
            var catalog = new CatalogWindow(null, app);
            var pending = catalog.Work.RunAsync(_ => result.Task);
            catalog.Close();
            result.SetResult(answer);
            await pending;
        }
        else if (which == "logs")
        {
            var result = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            var logs = new ImportLogsWindow(null, app);
            var pending = logs.TellAsync(result.Task);
            logs.Close();
            result.SetResult(answer);
            await pending;
        }
        else
        {
            var result = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
            var scripts = new ScriptsWindow(WindowOf(app), app);
            var pending = scripts.Work.RunAsync(_ => result.Task);
            scripts.Close();
            result.SetResult(answer);
            await pending;
        }

        Assert.Equal(answer, app.Announcer.Last);
    });

    [Theory]
    [InlineData("closed", "Open a buffer first")]
    [InlineData("missing", "There is no script hello")]
    [InlineData("ready", "hello is loaded again")]
    public Task Watching_says_whether_there_is_a_script_and_a_place_to_report_to(string which, string reply) => windows.Run(() =>
    {
        var t = WindowThread.Make();
        var app = t.App;
        app.Extensions.Make("hello");
        var scripts = new ScriptsWindow(WindowOf(app), app);
        app.Current = which == "closed" ? null : t.Network.Server;
        if (which == "missing")
        {
            File.Delete(app.Extensions.ScriptPath("hello"));
        }

        scripts.Watch("hello", isPlugin: false, isOn: true);
        Assert.StartsWith(reply, app.Announcer.Last, StringComparison.Ordinal);
        Assert.Equal(which == "ready", app.Extensions.Watched(false).Contains("hello"));
        scripts.Close();
    });

    [Fact]
    public Task A_script_that_could_not_load_can_be_turned_off_for_the_next_start() => windows.Run(() =>
    {
        var app = WindowThread.Make().App;
        app.Extensions.Make("hello");
        File.WriteAllText(app.Extensions.ScriptPath("hello"), "let a ! 2");
        app.Settings.Extensions["hello"] = new ExtensionConfig { IsOn = true };
        Assert.Null(app.Extensions.Find("hello"));
        var scripts = new ScriptsWindow(WindowOf(app), app);
        var button = ButtonOf(scripts, "Turn off");
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.False(app.Settings.Extensions["hello"].IsOn);
        Assert.Contains("hello", app.Announcer.Last, StringComparison.Ordinal);
        Assert.Equal("_Load", button.Content);
        scripts.Close();
    });

    [Fact]
    public Task Editing_a_second_time_goes_to_the_open_editor() => windows.Run(() =>
    {
        var app = WindowThread.Make().App;
        var editor = Editor(app);
        var scripts = new ScriptsWindow(WindowOf(app), app);
        var closed = false;
        scripts.Closed += (_, _) => closed = true;
        ScriptEditor? shown = null;
        scripts.Edit("Hello", existing => shown = existing, second => second.Close());
        editor.Close();
        Assert.True(closed);
        Assert.Same(editor, shown);
    });
}
