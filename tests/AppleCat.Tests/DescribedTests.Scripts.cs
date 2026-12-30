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
using AppleCat.Core.Extensions;
using AppleCat.Core.Tests;
using Microsoft.Extensions.Time.Testing;

namespace AppleCat.Tests;

public partial class DescribedTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task The_editor_names_the_copy_it_could_not_read_and_keeps_it_even_after_a_save(bool save) => windows.Run(() =>
    {
        var app = WindowThread.Make().App;
        app.Extensions.Make("hello");
        var path = app.Extensions.ScriptPath("hello");
        var draft = new ScriptDraft(path);
        draft.Keep("// last time");
        ScriptEditor editor;
        using (File.Open(draft.FileName, FileMode.Open, FileAccess.Read, FileShare.Delete))
        {
            editor = new ScriptEditor(null, app, "hello", () => MessageBoxResult.No);
        }

        try
        {
            Assert.Contains("couldn't be read", editor.State, StringComparison.Ordinal);
            Assert.Contains(draft.FileName, editor.State, StringComparison.Ordinal);
            Assert.Equal(File.ReadAllText(path).ReplaceLineEndings(), editor.Text.Text.ReplaceLineEndings());
            editor.Text.Text = "// now";
            Assert.Null(editor.Keep());
            Assert.Equal("// now", new ScriptDraft(path).Text);
            Assert.Equal("// last time", File.ReadAllText(draft.FileName));
            if (save)
            {
                Assert.True(editor.Save());
                editor.Text.Text = "// later";
                Assert.Null(editor.Keep());
            }
        }
        finally
        {
            editor.Close();
        }

        Assert.Equal("// last time", File.ReadAllText(draft.FileName));
    });

    [Fact]
    public Task After_saving_the_same_script_the_editor_does_not_claim_an_older_copy() => windows.Run(() =>
    {
        var app = WindowThread.Make().App;
        app.Extensions.Make("hello");
        var path = app.Extensions.ScriptPath("hello");
        var draft = new ScriptDraft(path);
        draft.Keep("// other");
        ScriptEditor editor;
        using (File.Open(draft.FileName, FileMode.Open, FileAccess.Read, FileShare.Delete))
        {
            editor = new ScriptEditor(null, app, "hello", () => MessageBoxResult.No);
        }

        try
        {
            Assert.True(editor.Save());
            editor.Text.Text = "// later";
            Assert.Null(editor.Keep());
            Assert.Equal("// other", File.ReadAllText(draft.FileName));
            Assert.Equal("// later", new ScriptDraft(path).Text);
        }
        finally
        {
            editor.Close();
        }
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task A_later_script_and_the_changes_from_last_time_are_a_choice(bool changes) => windows.Run(() =>
    {
        var app = WindowThread.Make().App;
        app.Extensions.Make("hello");
        var path = app.Extensions.ScriptPath("hello");
        var draft = new ScriptDraft(path);
        draft.Keep("// last time");
        File.WriteAllText(path, "// newer");
        var asked = false;
        var editor = new ScriptEditor(null, app, "hello", () => MessageBoxResult.No, _ =>
        {
            asked = true;
            return changes;
        });
        try
        {
            Assert.True(asked);
            Assert.Equal(changes ? "// last time" : "// newer", editor.Text.Text);
            Assert.Equal("// newer", File.ReadAllText(path));
            Assert.Equal("// last time", File.ReadAllText(draft.FileName));
            if (!changes)
            {
                editor.Text.Text = "// my changes";
                Assert.Null(editor.Keep());
                Assert.Equal("// last time", File.ReadAllText(draft.FileName));
                Assert.Equal("// my changes", new ScriptDraft(path).Text);
            }
        }
        finally
        {
            editor.Close();
        }
    });

    [Fact]
    public Task Reading_the_script_can_fail_without_discarding_a_readable_draft() => windows.Run(() =>
    {
        var app = WindowThread.Make().App;
        app.Extensions.Make("hello");
        var path = app.Extensions.ScriptPath("hello");
        var draft = new ScriptDraft(path);
        draft.Keep("// last time");
        using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var editor = new ScriptEditor(null, app, "hello", () => MessageBoxResult.No, _ => true);
            try
            {
                Assert.Contains("script couldn't be read", editor.State, StringComparison.Ordinal);
                Assert.Equal("// last time", editor.Text.Text);
            }
            finally
            {
                editor.Close();
            }
        }

        Assert.Equal("// last time", File.ReadAllText(draft.FileName));
    });

    [Fact]
    public Task The_choice_of_scripts_starts_on_the_newer_one() => windows.Run(() =>
    {
        var choice = new DraftChoiceWindow(null, "Open the newer script?");
        var first = Assert.IsAssignableFrom<Button>(System.Windows.Input.FocusManager.GetFocusedElement(choice));
        Assert.Same(ButtonOf(choice, "Newer script"), first);
        Assert.True(first.IsDefault);
        Assert.Equal("Open the newer script?", System.Windows.Automation.AutomationProperties.GetHelpText(first));
        choice.Close();
    });

    [Fact]
    public Task Keeping_while_typing_does_not_wait_more_than_ten_seconds() => windows.Run(async () =>
    {
        var clock = new FakeTimeProvider();
        await using var t = new TestApp(clock: clock);
        t.App.Extensions.Make("hello");
        var editor = new ScriptEditor(null, t.App, "hello", () => MessageBoxResult.No);
        try
        {
            for (var i = 0; i <= 10; i++)
            {
                editor.Text.Text = $"// {i}";
                clock.Advance(TimeSpan.FromSeconds(1));
            }

            Assert.Equal("// 10", new ScriptDraft(t.App.Extensions.ScriptPath("hello")).Text);
        }
        finally
        {
            editor.Close();
        }
    });
}
