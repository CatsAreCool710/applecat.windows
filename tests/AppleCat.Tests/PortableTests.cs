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
using AppleCat.Core;
using AppleCat.Core.Tests;

namespace AppleCat.Tests;

/// <summary>Only the files of a pretend program, in temporary folders.</summary>
public sealed class PortableTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("applecat-test-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Cleaning_up_the_old_copy_does_not_hold_up_the_window() => OneThread.Run(async () =>
    {
        var program = Directory.CreateDirectory(Path.Combine(_folder, "program")).FullName;
        var data = Directory.CreateDirectory(Path.Combine(_folder, "data")).FullName;
        var to = Path.Combine(_folder, "stick");
        await using var history = new HistoryStore(null);
        var file = Path.Combine(program, "AppleCat.exe");
        File.WriteAllText(file, "first");
        await Portable.MakeAsync(program, to, null, data, history);
        File.WriteAllText(file, "second");

        var started = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var resume = new ManualResetEventSlim();
        var stop = TestContext.Current.CancellationToken;
        void Remove(string path)
        {
            var onWindow = OneThread.IsOn;
            started.SetResult(onWindow);
            if (!onWindow && !resume.Wait(TimeSpan.FromSeconds(10), stop))
            {
                throw new TimeoutException();
            }

            Directory.Delete(path, recursive: true);
        }

        var making = Portable.MakeAsync(program, to, null, data, history, Remove);
        try
        {
            Assert.False(await started.Task.WaitAsync(TimeSpan.FromSeconds(10), stop));
            Assert.True(OneThread.IsOn);
            Assert.False(making.IsCompleted);
        }
        finally
        {
            resume.Set();
            await making.WaitAsync(TimeSpan.FromSeconds(10), stop);
        }

        Assert.Equal("second", File.ReadAllText(Path.Combine(to, "AppleCat.exe")));
    });
}
