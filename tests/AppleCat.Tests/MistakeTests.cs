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
using System.Windows.Controls;
using AppleCat.Core;
using Microsoft.Extensions.Time.Testing;

namespace AppleCat.Tests;

[Collection(nameof(WindowThread))]
public sealed class MistakeTests(WindowThread windows)
{
    [Fact]
    public void The_same_mistake_ten_times_in_five_seconds_is_reported_and_ends_once()
    {
        List<string> written = [];
        var problems = new WindowProblems(written.Add);
        var ends = 0;
        for (var i = 0; i < 20; i++)
        {
            problems.Add(new InvalidOperationException("Drawing failed"), 30 * i, () => ends++);
        }

        var entry = Assert.Single(written);
        Assert.Contains("Drawing failed", entry, StringComparison.Ordinal);
        Assert.Contains("10 times", entry, StringComparison.Ordinal);
        Assert.Equal(1, ends);
    }

    [Fact]
    public void Isolated_mistakes_are_reported_without_ending()
    {
        List<string> written = [];
        var problems = new WindowProblems(written.Add);
        for (var i = 0; i < 12; i++)
        {
            problems.Add(new InvalidOperationException("Drawing failed"), 6000 * i, () => Assert.Fail("Too far apart to count"));
        }

        problems.Flush(80000);
        Assert.Equal(12, written.Count);
    }

    [Fact]
    public void A_stopped_window_is_noted_once_until_it_answers_again()
    {
        var folder = Directory.CreateTempSubdirectory("applecat-wait-");
        try
        {
            List<string> written = [];
            Queue<Action> waiting = [];
            var clock = new FakeTimeProvider();
            var watch = new WindowWatch(folder.FullName, clock, waiting.Enqueue, written.Add);
            watch.Doing("reading", ConversationKind.Channel);
            watch.Check(0, isDebugging: false);
            for (var second = 1; second <= 8; second++)
            {
                clock.Advance(TimeSpan.FromSeconds(1));
                watch.Check(second * 1000, isDebugging: false);
                Assert.Equal(second < 5 ? 0 : 1, folder.GetFiles().Length);
            }

            Assert.Single(waiting);
            waiting.Dequeue()();
            watch.Check(8000, isDebugging: false);
            var entry = Assert.Single(written);
            Assert.Contains("8 seconds", entry, StringComparison.Ordinal);
            Assert.Contains("reading in Channel", entry, StringComparison.Ordinal);
            Assert.Empty(folder.GetFiles());
            clock.Advance(TimeSpan.FromSeconds(6));
            watch.Check(14000, isDebugging: false);
            Assert.Single(folder.GetFiles());

            // The second wait never ends. Its note survives until another start.
            _ = new WindowWatch(folder.FullName, clock, waiting.Enqueue, written.Add, id => id == "reading");
            Assert.Equal(2, written.Count);
            Assert.Contains("reading in Channel", written[1], StringComparison.Ordinal);
            Assert.Empty(folder.GetFiles());
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Fact]
    public void Five_seconds_still_count_if_the_answer_comes_before_the_next_check()
    {
        var folder = Directory.CreateTempSubdirectory("applecat-wait-");
        try
        {
            List<string> written = [];
            Queue<Action> waiting = [];
            var clock = new FakeTimeProvider();
            var watch = new WindowWatch(folder.FullName, clock, waiting.Enqueue, written.Add);
            watch.Doing("reading", ConversationKind.Channel);
            watch.Check(0, isDebugging: false);
            clock.Advance(TimeSpan.FromMilliseconds(5200));
            waiting.Dequeue()();
            watch.Check(5200, isDebugging: false);
            Assert.Contains("reading in Channel", Assert.Single(written), StringComparison.Ordinal);
            Assert.Empty(folder.GetFiles());
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Fact]
    public void A_sleeping_or_debugged_window_is_not_reported()
    {
        var folder = Directory.CreateTempSubdirectory("applecat-sleep-");
        try
        {
            Queue<Action> waiting = [];
            var clock = new FakeTimeProvider();
            var watch = new WindowWatch(folder.FullName, clock, waiting.Enqueue, text => Assert.Fail(text));
            watch.Check(0, isDebugging: false);
            clock.Advance(TimeSpan.FromMinutes(20));
            watch.Check(500, isDebugging: false);
            waiting.Dequeue()();
            watch.Check(500, isDebugging: false);
            clock.Advance(TimeSpan.FromSeconds(10));
            watch.Check(10500, isDebugging: true);
            waiting.Dequeue()();
            Assert.Empty(folder.GetFiles());
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    private sealed class Broken : Row
    {
        protected override UIElement Draw(object item) => item is "middle"
            ? throw new InvalidOperationException("Can't draw the second row")
            : new TextBlock { Text = $"Drawn {item}" };
    }

    [Fact]
    public Task A_row_that_cannot_be_drawn_still_shows_its_text() => windows.Run(() =>
    {
        var before = ErrorLog.Path;
        var folder = Directory.CreateTempSubdirectory("applecat-rows-");
        try
        {
            ErrorLog.Path = Path.Combine(folder.FullName, "errors.log");
            var rows = new RowList("Test", () => new Broken());
            foreach (var line in new[] { "first", "middle", "last" })
            {
                rows.Items.Add(line);
            }

            rows.Measure(new Size(440, 290));
            rows.Arrange(new Rect(0, 0, 440, 290));
            rows.UpdateLayout();
            string Text(int i) => Assert.IsType<TextBlock>(Assert.IsType<Broken>(rows.ItemContainerGenerator.ContainerFromIndex(i)).Content).Text;
            Assert.Equal("Drawn first", Text(0));
            Assert.Equal("middle", Text(1));
            Assert.Equal("Drawn last", Text(2));
            rows.Redraw();
            Assert.Equal("middle", Text(1));
            Assert.Equal(2, File.ReadAllText(ErrorLog.Path).Split("Can't draw the second row").Length);
        }
        finally
        {
            ErrorLog.Path = before;
            folder.Delete(recursive: true);
        }
    });
}
