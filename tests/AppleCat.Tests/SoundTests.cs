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

namespace AppleCat.Tests;

public sealed class SoundTests
{
    [Fact]
    public void A_hundred_long_sounds_keep_only_the_most_recent_fifty_megabytes()
    {
        var cache = new SoundCache();
        var silence = new float[250_000];
        var reads = 0;
        float[] Read(string path)
        {
            reads++;
            return silence;
        }

        for (var i = 0; i < 100; i++)
        {
            cache.Load($"file{i}", DateTime.UnixEpoch, Read);
            cache.Load("file0", DateTime.UnixEpoch, Read);
        }

        Assert.InRange(cache.Bytes, 1_000_000, 50_000_000);
        Assert.Equal(100, reads);
        cache.Load("file1", DateTime.UnixEpoch, Read);
        Assert.Equal(101, reads);
        cache.Load("file0", DateTime.UnixEpoch.AddSeconds(1), Read);
        Assert.Equal(102, reads);
        Assert.InRange(cache.Bytes, 1_000_000, 50_000_000);
    }
}
