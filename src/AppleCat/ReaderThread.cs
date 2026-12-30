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

namespace AppleCat;

/// <summary>What reaches the screen reader. All of it is only called from one thread.</summary>
internal interface IReader
{
    void Start();

    bool IsRunning();

    bool Say(string text, bool interrupts);

    void Silence();

    void Stop();
}

/// <summary>
/// Hands texts to the screen reader in order, from a thread of its own. A screen reader that is busy
/// answers late, and the window would stand still for as long.
/// </summary>
internal sealed class ReaderThread : IDisposable
{
    /// <summary>More than this don't wait. The oldest go first, as nobody wants to hear them by then.</summary>
    internal const int Most = 200;

    private readonly record struct Work(string? Text, bool Interrupts);

    private readonly IReader _reader;
    private readonly Action<string, bool> _otherwise;
    private readonly Queue<Work> _waiting = [];
    private readonly Thread _thread;
    private bool _isOver;
    private volatile bool _isRunning;

    /// <param name="otherwise">Says a text some other way, when no screen reader took it. Called from the thread.</param>
    public ReaderThread(IReader reader, Action<string, bool> otherwise)
    {
        (_reader, _otherwise) = (reader, otherwise);
        _thread = new Thread(Run) { IsBackground = true, Name = "Screen reader" };

        // Some screen readers are reached through COM.
        _thread.SetApartmentState(ApartmentState.STA);
        _thread.Start();
    }

    /// <summary>Whether a screen reader was there when it was last looked for, a few seconds ago at most.</summary>
    public bool IsRunning => _isRunning;

    public void Say(string text, bool interrupts) => Add(new(text, interrupts));

    public void Silence() => Add(new(null, true));

    private void Add(Work work)
    {
        lock (_waiting)
        {
            if (_isOver)
            {
                return;
            }

            // What it interrupts would be cut off at once.
            if (work.Interrupts)
            {
                _waiting.Clear();
            }

            while (_waiting.Count >= Most)
            {
                _waiting.Dequeue();
            }

            _waiting.Enqueue(work);
            Monitor.Pulse(_waiting);
        }
    }

    private void Run()
    {
        _reader.Start();
        _isRunning = _reader.IsRunning();
        while (Next(out var work))
        {
            // Looked for each time: one can start or change while AppleCat runs.
            _isRunning = _reader.IsRunning();
            if (work is not { Text: { } text, Interrupts: var interrupts })
            {
                if (_isRunning && work.Interrupts)
                {
                    _reader.Silence();
                }
            }
            else if (!_isRunning || !_reader.Say(text, interrupts))
            {
                _otherwise(text, interrupts);
            }
        }

        _reader.Stop();
    }

    /// <summary>Waits for the next one. Without any for a while, it gives one that only looks for a screen reader.</summary>
    private bool Next(out Work work)
    {
        lock (_waiting)
        {
            if (_waiting.Count == 0 && !_isOver)
            {
                Monitor.Wait(_waiting, TimeSpan.FromSeconds(3));
            }

            return _waiting.TryDequeue(out work) || !_isOver;
        }
    }

    /// <summary>What waits is still said, but a screen reader that doesn't answer keeps nothing from closing.</summary>
    public void Dispose()
    {
        lock (_waiting)
        {
            _isOver = true;
            Monitor.Pulse(_waiting);
        }

        _thread.Join(TimeSpan.FromSeconds(2));
    }
}
