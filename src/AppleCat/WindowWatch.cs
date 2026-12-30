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

using System.Globalization;
using AppleCat.Core;

namespace AppleCat;

/// <summary>One request at a time from a timer thread. A stopped window can't report on itself.</summary>
internal sealed class WindowWatch
{
    private sealed record Request(DateTimeOffset When, long Awake)
    {
        public string Activity { get; set; } = "starting";
        public long AnsweredAt;
    }

    private readonly Lock _gate = new();
    private readonly TimeProvider _clock;
    private readonly Action<Action> _post;
    private readonly Action<string> _write;
    private readonly string _note;
    private Request? _pending;
    private string? _reason;
    private volatile string _activity = "starting";

    public WindowWatch(string folder, TimeProvider clock, Action<Action> post, Action<string> write, Func<string, bool>? isAction = null)
    {
        (_clock, _post, _write) = (clock, post, write);
        _note = Path.Combine(folder, "errors.log.waiting");
        try
        {
            if (File.Exists(_note))
            {
                _write($"{Previous(isAction)} and did not answer again before AppleCat closed");
                File.Delete(_note);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // As with the log, the folder can be read-only.
        }
    }

    private static string Describe(DateTimeOffset at, string activity) => $"The window stopped answering at {at:O} during {activity}";

    private string Previous(Func<string, bool>? isAction)
    {
        // Read only the short note this window writes, and only a known action and kind of buffer.
        using var file = File.OpenRead(_note);
        if (file.Length is > 0 and <= 512)
        {
            var bytes = new byte[file.Length];
            file.ReadExactly(bytes);
            if (System.Text.Encoding.UTF8.GetString(bytes).Split('\n') is [var time, var doing]
                && DateTimeOffset.TryParseExact(time, "O", CultureInfo.InvariantCulture, DateTimeStyles.None, out var at))
            {
                var parts = doing.Split(" in ", StringSplitOptions.None);
                if ((parts[0] is "starting" or "changing buffers" or "command" or "sending" || isAction?.Invoke(parts[0]) == true)
                    && (parts.Length == 1 || (parts.Length == 2 && Enum.GetNames<ConversationKind>().Contains(parts[1]))))
                {
                    return Describe(at, doing);
                }
            }
        }

        return $"The window stopped answering at {File.GetLastWriteTimeUtc(_note):O}";
    }

    /// <summary>Only built-in action names and the kind of buffer, never the command line.</summary>
    public void Doing([System.Diagnostics.CodeAnalysis.ConstantExpected] string action, ConversationKind? kind) =>
        _activity = kind is { } which ? $"{action} in {which}" : action;

    public void Check(long awake, bool isDebugging)
    {
        lock (_gate)
        {
            var now = _clock.GetUtcNow();
            if (isDebugging)
            {
                Clear();
                return;
            }

            if (_pending is { } before)
            {
                var time = now - before.When;
                if (Math.Abs(time.TotalMilliseconds - (awake - before.Awake)) > 1000)
                {
                    // The computer slept or the clock was changed.
                    Clear();
                    return;
                }

                if (Volatile.Read(ref before.AnsweredAt) is > 0 and var answer)
                {
                    var duration = TimeSpan.FromTicks(answer - before.When.UtcTicks);
                    if (duration >= TimeSpan.FromSeconds(5))
                    {
                        _write($"{_reason ?? Describe(before.When, before.Activity)}, for {duration.TotalSeconds:0.#} seconds");
                    }

                    Clear();
                }
            }

            if (_pending is not { } pending)
            {
                // Keep file operations on the timer thread.
                var request = new Request(now, awake);
                _pending = request;
                _post(() =>
                {
                    request.Activity = _activity;
                    Volatile.Write(ref request.AnsweredAt, _clock.GetUtcNow().UtcTicks);
                });
            }
            else if (awake - pending.Awake >= 5000 && _reason is null)
            {
                var activity = _activity;
                _reason = Describe(pending.When, activity);
                try
                {
                    // Keep a note in case AppleCat is closed before the window answers.
                    File.WriteAllText(_note, $"{pending.When:O}\n{activity}");
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    // Try the usual log when the window answers.
                }
            }
        }
    }

    private void Clear()
    {
        _pending = null;
        if (_reason is not null)
        {
            _reason = null;
            try
            {
                File.Delete(_note);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // The folder can have gone away.
            }
        }
    }
}
