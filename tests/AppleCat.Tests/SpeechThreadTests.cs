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

using System.Collections.Concurrent;
using System.Diagnostics;

namespace AppleCat.Tests;

public sealed class SpeechThreadTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_busy_reader_does_not_hold_up_the_window(bool interrupts)
    {
        using var go = new ManualResetEventSlim();
        var reader = new Reader(go);
        var caller = Environment.CurrentManagedThreadId;
        var madeOn = 0;
        using (var speech = new Speech(() =>
        {
            madeOn = Environment.CurrentManagedThreadId;
            return reader;
        }))
        {
            var started = Stopwatch.GetTimestamp();
            speech.Say("first", false);
            try
            {
                Assert.True(Stopwatch.GetElapsedTime(started) < TimeSpan.FromSeconds(2));
                await reader.Began.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
                Assert.True(speech.IsHeard);
                speech.Say("second", false);
                speech.Say("third", interrupts);
                speech.Say("last", false);
            }
            finally
            {
                go.Set();
            }

            await reader.Ended.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        }

        Assert.NotEqual(caller, madeOn);
        Assert.All(reader.Threads, thread => Assert.Equal(madeOn, thread));
        Assert.Equal(interrupts ? ["first", "!third", "last", "closed"] : new[] { "first", "second", "third", "last", "closed" }, reader.Words);
    }

    [Fact]
    public async Task Closing_does_not_wait_for_a_stuck_screen_reader()
    {
        using var go = new ManualResetEventSlim();
        var reader = new Reader(go);
        var speech = new Speech(() => reader);
        try
        {
            speech.Say("first", false);
            await reader.Began.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            speech.Say("second", false);
            var started = Stopwatch.GetTimestamp();
            speech.Dispose();
            Assert.True(Stopwatch.GetElapsedTime(started) < TimeSpan.FromSeconds(3));
            Assert.False(reader.Closed.Task.IsCompleted);
        }
        finally
        {
            go.Set();
        }

        await reader.Closed.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.Equal(["first", "closed"], reader.Words);
    }

    private sealed class Reader(ManualResetEventSlim go) : ISpeechOutput
    {
        public TaskCompletionSource Began { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Closed { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Ended { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public ConcurrentQueue<int> Threads { get; } = new();
        public ConcurrentQueue<string> Words { get; } = new();

        public bool IsHeard
        {
            get
            {
                Threads.Enqueue(Environment.CurrentManagedThreadId);
                return true;
            }
        }

        public bool Say(string text, bool interrupts)
        {
            Threads.Enqueue(Environment.CurrentManagedThreadId);
            Words.Enqueue(interrupts ? "!" + text : text);
            if (text == "first")
            {
                Began.SetResult();
                go.Wait(TimeSpan.FromSeconds(5));
            }
            else if (text == "last")
            {
                Ended.SetResult();
            }

            return true;
        }

        public void UseWindowsVoice(bool use, string name, int speed, int volume, int pitch) => Threads.Enqueue(Environment.CurrentManagedThreadId);

        public void Silence() => Threads.Enqueue(Environment.CurrentManagedThreadId);

        public void Dispose()
        {
            Threads.Enqueue(Environment.CurrentManagedThreadId);
            Words.Enqueue("closed");
            Closed.SetResult();
        }
    }
}
