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
using AppleCat.Core.Tests;

namespace AppleCat.Tests;

/// <summary>A screen reader that is slow or gone holds nobody up.</summary>
public sealed class ReaderThreadTests
{
    private sealed class Reader : IReader, IDisposable
    {
        public ConcurrentQueue<string> Done { get; } = [];
        public ManualResetEventSlim Answers { get; } = new(true);
        public SemaphoreSlim Asked { get; } = new(0);
        public volatile bool Runs = true;

        public void Start() => Done.Enqueue("start");
        public bool IsRunning() => Runs;
        public string Name => "NVDA";
        public void Silence() => Done.Enqueue("silence");
        public void Stop() => Done.Enqueue("stop");

        public bool Say(string text, bool interrupts)
        {
            Asked.Release();
            Answers.Wait();
            Done.Enqueue(interrupts ? text + "!" : text);
            if (text == "broken")
            {
                throw new InvalidOperationException("The screen reader ended");
            }

            return text != "refused";
        }

        public void Dispose()
        {
            Answers.Dispose();
            Asked.Dispose();
        }
    }

    [Fact]
    public void Texts_are_said_in_order_and_the_last_ones_before_it_closes()
    {
        using var reader = new Reader();
        using (var thread = new ReaderThread(reader, (_, _, _) => { }))
        {
            thread.Say("one", false);
            thread.Say("two", false);
            thread.Say("three", false);
        }

        Assert.Equal(["start", "one", "two", "three", "stop"], reader.Done);
    }

    [Fact]
    public async Task One_that_does_not_answer_holds_nobody_up()
    {
        using var reader = new Reader();
        reader.Answers.Reset();
        var thread = new ReaderThread(reader, (_, _, _) => { });
        thread.Say("first", false);
        Assert.True(await reader.Asked.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));

        var time = Stopwatch.StartNew();
        for (var i = 0; i < ReaderThread.Most + 50; i++)
        {
            thread.Say($"line {i}", false);
        }

        Assert.True(time.Elapsed < TimeSpan.FromSeconds(1), $"{time.Elapsed}");
        reader.Answers.Set();
        thread.Dispose();

        // The oldest that waited are gone, and the newest are all there.
        Assert.Equal(ReaderThread.Most + 3, reader.Done.Count);
        Assert.Equal(["start", "first", "line 50"], reader.Done.Take(3));
        Assert.Equal(["line 249", "stop"], reader.Done.TakeLast(2));
    }

    [Fact]
    public async Task An_answer_goes_before_what_still_waits()
    {
        using var reader = new Reader();
        reader.Answers.Reset();
        var thread = new ReaderThread(reader, (_, _, _) => { });
        thread.Say("first", false);
        Assert.True(await reader.Asked.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
        thread.Say("old", false);
        thread.Say("answer", true);
        thread.Say("new", false);
        reader.Answers.Set();
        thread.Dispose();
        Assert.Equal(["start", "first", "answer!", "new", "stop"], reader.Done);
    }

    [Fact]
    public void Without_a_screen_reader_it_is_said_some_other_way()
    {
        using var reader = new Reader();
        ConcurrentQueue<string> other = [];
        using (var thread = new ReaderThread(reader, (text, interrupts, _) => other.Enqueue($"{text} {interrupts}")))
        {
            thread.Say("refused", true);
        }

        Assert.Equal(["refused True"], other);
        reader.Runs = false;
        using (var thread = new ReaderThread(reader, (text, interrupts, _) => other.Enqueue($"{text} {interrupts}")))
        {
            thread.Say("nobody", false);
        }

        Assert.Equal(["refused True", "nobody False"], other);
        Assert.DoesNotContain("nobody", reader.Done);
    }

    [Fact]
    public void What_took_a_text_and_which_sound_could_not_play_is_told_when_asked() => OneThread.Run(async () =>
    {
        await using var t = new TestApp();
        using var reader = new Reader();
        var asked = new SemaphoreSlim(0);
        using (var thread = new ReaderThread(reader, (text, _, _) => asked.Release()) { Hearing = t.App.Hearing })
        {
            thread.Say("refused", false);
            Assert.True(await asked.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
            Assert.DoesNotContain(t.App.Hearing.Now(), l => l.Contains("NVDA", StringComparison.Ordinal));
            thread.Say("taken", false);
        }

        Assert.Contains(t.App.Hearing.Now(), l => l.StartsWith("NVDA took a text at ", StringComparison.Ordinal));
        using (var player = new SoundPlayer { Hearing = t.App.Hearing })
        {
            player.Play(Path.Combine(AppContext.BaseDirectory, "no-such-sound.wav"), 100);
        }

        var line = Assert.Single(t.App.Hearing.Held(20).Lines, l => l.Contains("no-such-sound", StringComparison.Ordinal));
        Assert.EndsWith("Sound no-such-sound not played. Why: its file is missing or can't be read", line, StringComparison.Ordinal);
    });

    [Fact]
    public void One_that_fails_does_not_end_the_speech()
    {
        using var reader = new Reader();
        ConcurrentQueue<string> other = [];
        using (var thread = new ReaderThread(reader, (text, _, _) => other.Enqueue(text)))
        {
            thread.Say("broken", false);
            thread.Prepare(() => throw new InvalidOperationException("No voice"));
            thread.Say("next", false);
        }

        Assert.Equal(["broken"], other);
        Assert.Equal(["start", "broken", "next", "stop"], reader.Done);
    }

    [Fact]
    public void What_is_said_some_other_way_knows_when_something_newer_came()
    {
        using var reader = new Reader { Runs = false };
        ConcurrentQueue<(string Text, Func<bool> IsCurrent)> other = [];
        using var said = new SemaphoreSlim(0);
        using var thread = new ReaderThread(reader, (text, _, isCurrent) =>
        {
            other.Enqueue((text, isCurrent));
            said.Release();
        });
        void Say(string text, bool interrupts)
        {
            thread.Say(text, interrupts);
            Assert.True(said.Wait(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
        }

        Say("old", false);
        Say("also", false);
        Assert.All(other, o => Assert.True(o.IsCurrent()));
        Say("answer", true);
        Assert.Equal([false, false, true], other.Select(o => o.IsCurrent()));
    }

    [Fact]
    public void The_voice_is_prepared_on_the_same_thread_before_the_next_text()
    {
        using var reader = new Reader();
        reader.Answers.Reset();
        var preparedOn = 0;
        using (var thread = new ReaderThread(reader, (_, _, _) => { }))
        {
            thread.Say("first", false);
            Assert.True(reader.Asked.Wait(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
            thread.Prepare(() => reader.Done.Enqueue("replaced"));
            thread.Prepare(() =>
            {
                preparedOn = Environment.CurrentManagedThreadId;
                reader.Done.Enqueue("voice");
            });
            thread.Say("second", false);
            reader.Answers.Set();
        }

        Assert.Equal(["start", "first", "voice", "second", "stop"], reader.Done);
        Assert.NotEqual(Environment.CurrentManagedThreadId, preparedOn);
    }
}
