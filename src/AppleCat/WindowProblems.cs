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

/// <summary>Repeated failures during layout can otherwise keep the window busy forever.</summary>
internal sealed class WindowProblems(Action<string> write)
{
    private const int Interval = 5000;
    private readonly Dictionary<(Type, string, string?), Problem> _recent = [];

    private sealed class Problem(string text)
    {
        public string Text { get; } = text;
        public int Count { get; set; }
        public long Last { get; set; }
        public Queue<long> When { get; } = [];
    }

    public bool Ending { get; private set; }

    public bool HasAny => _recent.Count > 0;

    public void Add(Exception error, long now, Action stop)
    {
        if (Ending)
        {
            return;
        }

        Flush(now);
        var key = (error.GetType(), error.Message, error.TargetSite?.Name);
        if (!_recent.TryGetValue(key, out var problem))
        {
            if (_recent.Count >= 32)
            {
                var oldest = _recent.MinBy(pair => pair.Value.Last);
                Report(oldest.Value);
                _recent.Remove(oldest.Key);
            }

            _recent[key] = problem = new(error.ToString());
        }

        problem.Count++;
        problem.Last = now;
        while (problem.When.TryPeek(out var at) && now - at > Interval)
        {
            problem.When.Dequeue();
        }

        problem.When.Enqueue(now);
        if (problem.When.Count >= 10)
        {
            Ending = true;
            Flush(long.MaxValue);
            stop();
        }
    }

    /// <summary>Write one entry for a run of the same mistake.</summary>
    public void Flush(long now)
    {
        foreach (var (key, problem) in _recent)
        {
            if (now - problem.Last > Interval)
            {
                Report(problem);
                _recent.Remove(key);
            }
        }
    }

    private void Report(Problem problem) => write(problem.Count == 1 ? problem.Text : $"{problem.Count} times: {problem.Text}");
}
