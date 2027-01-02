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

using AppleCat.Core;

namespace AppleCat;

/// <summary>What reaches the screen reader. All of it is only called from one thread.</summary>
internal interface IReader
{
    void Start();

    bool IsRunning();

    /// <summary>What takes the texts now, such as NVDA.</summary>
    string Name { get; }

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

    private readonly record struct Work(string? Text, bool Interrupts, int Turn);

    private readonly IReader _reader;
    private readonly Action<string, bool, Func<bool>> _otherwise;
    private readonly Queue<Work> _waiting = [];
    private readonly Thread _thread;
    private Action? _preparation;
    private bool _isOver;
    private int _turn;
    private volatile bool _isRunning;

    /// <param name="otherwise">
    /// Says a text some other way, when no screen reader took it. Called from the thread, with a way to ask
    /// whether anything interrupted it since.
    /// </param>
    public ReaderThread(IReader reader, Action<string, bool, Func<bool>> otherwise)
    {
        (_reader, _otherwise) = (reader, otherwise);
        _thread = new Thread(Run) { IsBackground = true, Name = "Screen reader" };

        // Some screen readers are reached through COM.
        _thread.SetApartmentState(ApartmentState.STA);
        _thread.Start();
    }

    /// <summary>Is told what took each text, for when somebody asks why they heard nothing.</summary>
    public Hearing? Hearing { get; set; }

    /// <summary>Whether a screen reader was there when it was last looked for, a few seconds ago at most.</summary>
    public bool IsRunning => _isRunning;

    public void Say(string text, bool interrupts) => Add(text, interrupts);

    public void Silence() => Add(null, true);

    /// <summary>Does something to the screen reader before the next text. Only the last of several counts.</summary>
    public void Prepare(Action preparation)
    {
        lock (_waiting)
        {
            _preparation = preparation;
            Monitor.Pulse(_waiting);
        }
    }

    private void Add(string? text, bool interrupts)
    {
        lock (_waiting)
        {
            if (_isOver)
            {
                return;
            }

            // What it interrupts would be cut off at once.
            if (interrupts)
            {
                _waiting.Clear();
                Volatile.Write(ref _turn, _turn + 1);
            }

            while (_waiting.Count >= Most)
            {
                if (_waiting.Dequeue().Text is { } late)
                {
                    Hearing?.NotTaken(late, $"more than {Most} texts waited for the screen reader, which didn't answer");
                }
            }

            _waiting.Enqueue(new(text, interrupts, _turn));
            Monitor.Pulse(_waiting);
        }
    }

    private void Run()
    {
        Try(() =>
        {
            _reader.Start();
            _isRunning = _reader.IsRunning();
        });
        while (Next(out var work, out var preparation))
        {
            if (preparation is not null)
            {
                Try(preparation);
            }

            // Looked for each time: one can start or change while AppleCat runs.
            if (!Try(() => _isRunning = _reader.IsRunning()))
            {
                _isRunning = false;
            }

            if (work is not { Text: { } text, Interrupts: var interrupts, Turn: var turn })
            {
                if (_isRunning && work.Interrupts)
                {
                    Try(_reader.Silence);
                }
            }
            else
            {
                var isSaid = false;
                if (_isRunning)
                {
                    Try(() => isSaid = _reader.Say(text, interrupts));
                }

                if (isSaid)
                {
                    Hearing?.TakenBy(_reader.Name);
                }
                else
                {
                    _otherwise(text, interrupts, () => Volatile.Read(ref _turn) == turn);
                }
            }
        }

        Try(_reader.Stop);
    }

    /// <summary>A screen reader that fails mustn't close AppleCat, whatever goes wrong with it.</summary>
    private static bool Try(Action action)
    {
        try
        {
            action();
            return true;
        }
#pragma warning disable CA1031
        catch (Exception e)
#pragma warning restore CA1031
        {
            ErrorLog.Write(e);
            return false;
        }
    }

    /// <summary>Waits for the next one. Without any for a while, it gives one that only looks for a screen reader.</summary>
    private bool Next(out Work work, out Action? preparation)
    {
        lock (_waiting)
        {
            if (_waiting.Count == 0 && _preparation is null && !_isOver)
            {
                Monitor.Wait(_waiting, TimeSpan.FromSeconds(3));
            }

            (preparation, _preparation) = (_preparation, null);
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
