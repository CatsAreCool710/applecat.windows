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
