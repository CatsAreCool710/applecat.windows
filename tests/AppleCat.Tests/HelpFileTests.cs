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

using System.ComponentModel;
using System.IO;

namespace AppleCat.Tests;

/// <summary>The file viewer is a stand-in. No help file or web browser is opened.</summary>
public sealed class HelpFileTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("applecat-test-").FullName;
    private readonly HelpFile _help = new();
    private readonly Clock _clock = new();
    private readonly string _path;

    public HelpFileTests()
    {
        _path = Path.Combine(_folder, "AppleCat.chm");
        File.WriteAllText(_path, "example");
    }

    public void Dispose()
    {
        _help.Finish(_clock);
        Directory.Delete(_folder, recursive: true);
    }

    private sealed class Clock : TimeProvider
    {
        public int Milliseconds { get; set; }
        public override long TimestampFrequency => 1000;
        public override long GetTimestamp() => Milliseconds;
    }

    private sealed class Viewer(Clock clock) : HelpFile.IViewer
    {
        public bool HasExited { get; init; }
        public bool Gone { get; set; }
        public bool Released { get; private set; }
        public int? AskedAt { get; private set; }

        public bool CloseMainWindow()
        {
            if (Gone)
            {
                throw new InvalidOperationException();
            }

            AskedAt = clock.Milliseconds;
            return true;
        }

        public void WaitForExit(int milliseconds) => clock.Milliseconds += milliseconds;

        public void Dispose() => Released = true;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void An_unavailable_viewer_gives_a_plain_answer(bool throws)
    {
        var result = _help.Open(_path, _ => throws ? throw new Win32Exception("system text") : null);
        Assert.Equal("Windows couldn't open the help file.", result);
    }

    [Theory]
    [InlineData("1.0.0", "windows/getting-started/")]
    [InlineData("1.0.1-dev.2", "windows/dev/getting-started/")]
    public void The_help_matches_the_copy_in_use(string version, string chapter)
    {
        var page = HelpFile.Guide("Here is why.", version);
        Assert.Contains("Here is why.", page);
        Assert.Contains("https://dev.terrible.fail/applecat/" + chapter, page);
        Assert.Contains("Help menu", page);
    }

    [Fact]
    public void A_missing_help_file_needs_no_viewer()
    {
        var result = _help.Open(Path.Combine(_folder, "missing.chm"), _ => throw new InvalidDataException());
        Assert.Equal("This copy of AppleCat came without the help file.", result);
    }

    [Fact]
    public void A_downloaded_help_file_is_left_alone()
    {
        var mark = _path + ":Zone.Identifier";
        const string Zone = "[ZoneTransfer]\r\nZoneId=3\r\n";
        File.WriteAllText(mark, Zone);
        var started = false;
        var result = _help.Open(_path, _ =>
        {
            started = true;
            return new Viewer(_clock);
        });
        Assert.False(started);
        Assert.Contains("download", result, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(Zone, File.ReadAllText(mark));
    }

    [Fact]
    public void Opening_the_help_again_releases_the_viewers_that_finished()
    {
        var viewers = Enumerable.Range(0, 3).Select(_ => new Viewer(_clock) { HasExited = true }).ToList();
        foreach (var viewer in viewers)
        {
            Assert.Null(_help.Open(_path, _ => viewer));
        }

        Assert.All(viewers.Take(2), viewer => Assert.True(viewer.Released));
        _help.Finish(_clock);
        Assert.All(viewers, viewer => Assert.True(viewer.Released));
    }

    [Fact]
    public void A_viewer_that_goes_away_does_not_hold_up_the_others()
    {
        var gone = new Viewer(_clock);
        var other = new Viewer(_clock);
        Assert.Null(_help.Open(_path, _ => gone));
        Assert.Null(_help.Open(_path, _ => other));
        gone.Gone = true;
        _help.Finish(_clock);
        Assert.True(gone.Released);
        Assert.True(other.Released);
        Assert.Equal(0, other.AskedAt);
    }

    [Fact]
    public void All_viewers_are_asked_to_close_before_one_shared_wait()
    {
        var viewers = Enumerable.Range(0, 3).Select(_ => new Viewer(_clock)).ToList();
        foreach (var viewer in viewers)
        {
            Assert.Null(_help.Open(_path, _ => viewer));
        }

        _help.Finish(_clock);
        Assert.All(viewers, viewer =>
        {
            Assert.Equal(0, viewer.AskedAt);
            Assert.True(viewer.Released);
        });
        Assert.Equal(1000, _clock.Milliseconds);
    }
}
