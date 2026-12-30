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

using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using AppleCat.Core;
using AppleCat.Core.Tests;
using Microsoft.Data.Sqlite;

namespace AppleCat.Tests;

public partial class DescribedTests
{
    [Fact]
    public Task A_restore_without_history_keeps_the_limits_agreed_here() => windows.Run(async () =>
    {
        var source = WindowThread.Make();
        Directory.CreateDirectory(source.App.DataFolder);
        var path = Path.Combine(source.App.DataFolder, "old.zip");
        source.App.Preferences.HistoryDays = 7;
        await Backup.CreateAsync(source.App, path, false, null);
        var app = WindowThread.Make().App;
        var limits = new HistoryLimits(90, 14, 250, 60);
        app.Settings.AgreedLimits = limits;
        await ChatWindow.PrepareBackupAsync(app, app.DataFolder, path, "");
        Backup.Finish(app.DataFolder);
        var restored = new SettingsStore(app.DataFolder).Load();
        Assert.Equal(7, restored.Preferences.HistoryDays);
        Assert.Equal(limits, restored.AgreedLimits);
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task The_backup_answer_names_a_file_it_had_to_leave_out(bool locked) => windows.Run(async () =>
    {
        var app = WindowThread.Make().App;
        var folder = Directory.CreateDirectory(Path.Combine(app.DataFolder, "plugins"));
        var file = Path.Combine(folder.FullName, "notes.txt");
        File.WriteAllText(file, "cats");
        using var held = new FileStream(file, FileMode.Open, FileAccess.Write, locked ? FileShare.None : FileShare.ReadWrite);
        var answer = await ChatWindow.SaveBackupAsync(app, Path.Combine(app.DataFolder, "copy.zip"), false, "");
        var missing = locked ? ". AppleCat couldn't read plugins/notes.txt and left it out" : "";
        Assert.Equal($"Backup saved, without saved passwords{missing}", answer);
    });

    private static void TurnBox(CheckBox box) =>
        Assert.IsAssignableFrom<IToggleProvider>(UIElementAutomationPeer.CreatePeerForElement(box).GetPattern(PatternInterface.Toggle)).Toggle();

    [GeneratedRegex(@"\b(?:CheckBox|FieldCheckBox)\s+(\w+)|(\w+)\s*=\s*(?:\w+\.AddCheck\(|new (?:CheckBox|FieldCheckBox)\b)")]
    private static partial Regex CheckBoxes();

    [Fact]
    public void Check_boxes_listen_for_a_change_even_without_a_click()
    {
        var folder = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Here())!, "..", "..", "src", "AppleCat"));
        HashSet<string> wrong = [];
        foreach (var file in Directory.EnumerateFiles(folder, "*.cs"))
        {
            var text = File.ReadAllText(file);
            foreach (Match match in CheckBoxes().Matches(text))
            {
                var box = match.Groups[1].Value + match.Groups[2].Value;
                if (text.Contains(box + ".Click +=", StringComparison.Ordinal))
                {
                    wrong.Add($"{Path.GetFileName(file)}: {box}");
                }
            }
        }

        Assert.Empty(wrong);
    }

    [Theory]
    [InlineData("zip")]
    [InlineData("nick1")]
    public Task Export_follows_a_switch_even_without_a_click(string word) => windows.Run(() =>
    {
        var window = new ExportWindow(null, WindowThread.Make().App, [], "ann");
        try
        {
            var pages = LogicalTree(window).OfType<Pages>().Single();
            var boxes = pages.Forms.SelectMany(LogicalTree).OfType<CheckBox>().ToList();
            CheckBox One(string part) => Assert.Single(boxes, b => b.Content.ToString()!.Contains(part, StringComparison.Ordinal));
            var box = One(word);
            var before = pages.Fields().Count();
            for (var i = 0; i < 2; i++)
            {
                TurnBox(box);
                if (word == "zip")
                {
                    Assert.Equal(box.IsChecked, window.Read().Choice.IsZip);
                    Assert.Equal(before + (box.IsChecked == true ? 1 : 0), pages.Fields().Count());
                }
                else
                {
                    Assert.Equal(box.IsChecked, window.Read().Choice.HidesNicks);
                    Assert.Equal(box.IsChecked != true, One("connect from").IsEnabled);
                }
            }
        }
        finally
        {
            window.Close();
        }
    });

    [Fact]
    public Task The_filter_and_export_all_follow_the_closed_buffers_switch() => windows.Run(async () =>
    {
        var t = WindowThread.Make(new NetworkConfig { Name = "Net", ConnectAtStart = false });
        var network = t.App.Networks[0];
        network.Open("#cats", ConversationKind.Channel);
        foreach (var name in new[] { "#cats", "#dogs" })
        {
            t.App.History.Add(network.Config.Id, name, new StoredLine(t.App.Clock.GetUtcNow(), LineKind.Message, "ann", name));
        }

        Assert.Equal(2, (await t.App.KeptAsync()).Count);
        var window = new SavedHistoryWindow(null, t.App);
        try
        {
            var box = LogicalTree(window).OfType<CheckBox>().Single();
            var list = LogicalTree(window).OfType<RowList>().Single();
            var all = ButtonOf(window, "Export all…");
            TurnBox(box);
            await t.Until(() => list.Items.Count == 2, "Two rows after turning off Only closed buffers", 4);
            Assert.True(all.IsEnabled);
            Assert.Equal(2, window.ForExport.Count);
            TurnBox(box);
            await t.Until(() => list.Items.Count == 1, "Only the closed buffer", 4);
            Assert.Equal("#dogs", Assert.Single(window.ForExport).Name);
            t.App.OpenKept(window.ForExport[0]);
            await window.RefreshAsync(tellsCount: false);
            Assert.Empty(window.ForExport);
            Assert.False(all.IsEnabled);
        }
        finally
        {
            window.Close();
        }
    });

    [Fact]
    public Task Export_all_gets_the_rows_in_the_list() => windows.Run(async () =>
    {
        var t = WindowThread.Make(new NetworkConfig { Name = "Net", ConnectAtStart = false });
        var network = t.App.Networks[0];
        t.App.History.Add(network.Config.Id, "#cats", new StoredLine(t.App.Clock.GetUtcNow(), LineKind.Message, "ann", "cats"));
        var window = new SavedHistoryWindow(null, t.App);
        try
        {
            await window.RefreshAsync(tellsCount: false);
            Assert.Single(LogicalTree(window).OfType<RowList>().Single().Items);
            Assert.Equal("#cats", Assert.Single(window.ForExport).Name);
        }
        finally
        {
            window.Close();
        }
    });

    [Fact]
    public Task The_old_history_cannot_be_exported_while_the_filter_changes() => windows.Run(async () =>
    {
        var t = WindowThread.Make(new NetworkConfig { Name = "Net", ConnectAtStart = false });
        t.App.History.Add(t.Network.Config.Id, "#cats", new StoredLine(t.App.Clock.GetUtcNow(), LineKind.Message, "ann", "cats"));
        var window = new SavedHistoryWindow(null, t.App);
        try
        {
            await window.RefreshAsync(tellsCount: false);
            var all = ButtonOf(window, "Export all…");
            Assert.True(all.IsEnabled);
            var reply = new TaskCompletionSource<(IReadOnlyList<SavedConversation>, string?)>(TaskCreationOptions.RunContinuationsAsynchronously);
            var older = window.RefreshAsync(tellsCount: true, reply.Task);
            var wasEnabled = all.IsEnabled;
            await window.RefreshAsync(tellsCount: true);
            reply.SetResult(([], null));
            await older;
            Assert.False(wasEnabled);
            Assert.True(all.IsEnabled);
            Assert.Single(window.ForExport);
        }
        finally
        {
            window.Close();
        }
    });

    [Fact]
    public Task A_failed_history_list_does_not_say_there_is_nothing_saved() => windows.Run(async () =>
    {
        var folder = Directory.CreateTempSubdirectory("applecat-kept-");
        try
        {
            var path = Path.Combine(folder.FullName, "history.db");
            await using var t = new TestApp(new NetworkConfig { Name = "Net", ConnectAtStart = false }, history: new HistoryStore(path));
            var network = t.App.Networks[0];
            t.App.History.Add(network.Config.Id, "#cats", new StoredLine(t.App.Clock.GetUtcNow(), LineKind.Message, "ann", "cats"));
            var window = new SavedHistoryWindow(null, t.App);
            try
            {
                await window.RefreshAsync(tellsCount: false);
                using var db = new SqliteConnection($"Data Source={path};Pooling=False");
                db.Open();
                using var command = db.CreateCommand();
                command.CommandText = "UPDATE lines SET time = $time";
                command.Parameters.AddWithValue("$time", long.MaxValue);
                Assert.Equal(1, command.ExecuteNonQuery());
                t.Listener.Take();
                await window.RefreshAsync(tellsCount: true);
                Assert.Contains("can't be read", Assert.Single(t.Listener.Take()), StringComparison.Ordinal);
                Assert.False(ButtonOf(window, "Export all…").IsEnabled);
            }
            finally
            {
                window.Close();
            }
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    });

    [Fact]
    public Task Cancel_takes_focus_before_export_turns_the_other_controls_off() => windows.Run(() =>
    {
        var window = new ExportWindow(null, WindowThread.Make().App, [], "ann");
        try
        {
            var pages = LogicalTree(window).OfType<Pages>().Single();
            var start = ButtonOf(window, "Export…");
            var cancel = ButtonOf(window, "Cancel");
            var asked = false;
            window.BeginExport(button =>
            {
                Assert.Same(cancel, button);
                Assert.True(start.IsEnabled);
                Assert.True(pages.IsEnabled);
                asked = true;
            });
            Assert.True(asked);
            Assert.False(start.IsEnabled);
            Assert.False(pages.IsEnabled);
            Assert.True(cancel.IsEnabled);
            Assert.True(cancel.IsCancel);
        }
        finally
        {
            window.Close();
        }
    });
}
