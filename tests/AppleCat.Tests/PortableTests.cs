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
using System.Reflection;
using AppleCat.Core;
using AppleCat.Core.Tests;

namespace AppleCat.Tests;

/// <summary>Only the files of a pretend program, in temporary folders.</summary>
[Collection(nameof(WindowThread))]
public sealed class PortableTests(WindowThread windows) : IDisposable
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

    [Fact]
    public Task Quitting_can_wait_for_the_copy_even_if_it_fails() => windows.Run(async () =>
    {
        var window = ChatWindow.Unseen(WindowThread.Make().App);
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var copy = window.WhileCopyingAsync(() => done.Task);
        var leaving = window.CopyFinished;
        try
        {
            Assert.False(leaving.IsCompleted);
            await Assert.ThrowsAsync<IOException>(() => window.WhileCopyingAsync(() => Task.CompletedTask));
        }
        finally
        {
            done.SetException(new IOException("no space"));
            await Assert.ThrowsAsync<IOException>(() => copy);
        }

        await leaving.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.True(window.CopyFinished.IsCompleted);
    });

    [Fact]
    public void A_slow_save_before_copying_leaves_the_window_free() => OneThread.Run(async () =>
    {
        var store = new SettingsStore(_folder);
        await using var app = Open(store);
        var stop = TestContext.Current.CancellationToken;
        var gate = (Lock)typeof(SettingsStore).GetField("_writing", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(store)!;
        using var resume = new ManualResetEventSlim();
        var held = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var writer = Task.Factory.StartNew(() =>
        {
            lock (gate)
            {
                held.SetResult();
                return resume.Wait(TimeSpan.FromSeconds(5), stop);
            }
        }, stop, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        try
        {
            await held.Task.WaitAsync(TimeSpan.FromSeconds(10), stop);
            var saving = ChatWindow.SaveBeforeCopyAsync(app);
            var busy = !saving.IsCompleted && !writer.IsCompleted;
            resume.Set();
            Assert.Null(await saving.WaitAsync(TimeSpan.FromSeconds(10), stop));
            Assert.True(busy);
        }
        finally
        {
            resume.Set();
            await writer;
        }

        Assert.True(File.Exists(Path.Combine(_folder, "settings.json")));
    });

    [Fact]
    public void An_unsaved_setting_stops_a_copy_that_would_have_old_data() => OneThread.Run(async () =>
    {
        var folder = Path.Combine(_folder, "busy");
        File.WriteAllText(folder, "a file in the way");
        await using var app = Open(new SettingsStore(folder));
        var problem = await ChatWindow.SaveBeforeCopyAsync(app);
        Assert.StartsWith("Settings couldn't be saved", problem, StringComparison.Ordinal);
    });

    private ChatApp Open(SettingsStore store) =>
        new(new Settings(), store, new MemorySecretStore(), new Irc.Net.MemorySecurePromiseStore(), new HistoryStore(null), new Listener())
        {
            DataFolder = _folder,
            UsualLogFolder = _folder,
            MayCheckForUpdates = false,
        };

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Only_a_copy_that_was_kept_is_named(bool damaged) => OneThread.Run(async () =>
    {
        var path = Path.Combine(_folder, "settings.json");
        File.WriteAllText(path, damaged ? "{ incomplete" : "{}");
        using var held = damaged ? null : File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        var store = new SettingsStore(_folder);
        await store.LoadAsync();
        Assert.NotNull(store.Problem);
        var text = store.ReadingProblem;
        Assert.NotNull(text);
        Assert.Equal(damaged, File.Exists(path + ".broken"));
        Assert.Equal(damaged, text.Contains("A copy of the file is in", StringComparison.OrdinalIgnoreCase));
        Assert.Contains("defaults", text, StringComparison.Ordinal);
    });
}
