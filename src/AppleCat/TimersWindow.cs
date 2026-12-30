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
using System.Windows;
using System.Windows.Controls;
using AppleCat.Core;

namespace AppleCat;

/// <summary>The commands that run every so often, to start and stop them.</summary>
internal sealed class TimersWindow : Dialog
{
    private static readonly (string Name, int Seconds)[] Units = [("seconds", 1), ("minutes", 60), ("hours", 3600)];

    private readonly ChatApp _app;
    private readonly Conversation _where;
    private readonly RowList _list = new("Timers") { Empty = "No timers running", Height = 220 };
    private readonly Button _stop;

    protected override string RemoveButton => "_Stop";

    public TimersWindow(Window? owner, ChatApp app, Conversation where)
        : base(owner, "Timers")
    {
        (_app, _where) = (app, where);
        var form = new Form();
        form.AddNote("A timer runs a command after a time, once or again and again. They end when AppleCat is closed.");
        form.Add("_Timers", _list);
        _stop = MakeButton("_Stop", Stop);
        Fill(form, MakeButton("_Add…", Add), _stop, MakeButton("Close", Close, isCancel: true));
        Refresh();

        // They run and end by themselves.
        app.TimersChanged += Refresh;
        _stop.LostKeyboardFocus += (_, _) => Refresh();
        Closed += (_, _) => app.TimersChanged -= Refresh;
        Loaded += (_, _) => _list.FocusRow();
    }

    /// <summary>What to fill in for a new one.</summary>
    /// <param name="isTaken">Whether a timer has that name already, which would end.</param>
    internal static Field[] Fields(string name, Func<string, bool>? isTaken = null) =>
    [
        new("_Command or message", "/speak Tea is ready") { WhyNot = Field.Needed },
        new("_After", "5") { WhyNot = Whole(1) },
        new("_Unit", "1", FieldKind.Choice) { Choices = [.. Units.Select(u => u.Name)] },
        new("How _often, or 0 until stopped", "1") { WhyNot = Whole(0) },
        new("_Name", name) { WhyNot = n => Field.Word(n) ?? (isTaken?.Invoke(n) == true ? $"There is a timer {n} already. Type another name, or stop that one first" : null) },
    ];

    private static Func<string, string?> Whole(int least) =>
        text => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n >= least && n <= 100_000 ? null : $"Type a number from {least} to 100000";

    internal void Refresh()
    {
        _list.Refill([.. _app.Timers.Select(t => new Row(t, $"{t.Spoken}, in {t.Where.Title}"))], r => r.Timer);

        // Turned off, it would lose focus.
        _stop.IsEnabled = _app.Timers.Count > 0 || _stop.IsKeyboardFocused;
    }

    private void Add()
    {
        var number = Enumerable.Range(1, _app.Timers.Count + 1).First(n => _app.Timers.TrueForAll(t => t.Name != $"timer{n}"));
        if (FieldsWindow.For(this, "Add timer", null, Fields($"timer{number}", n => _app.Timers.Exists(t => t.Name.Equals(n, StringComparison.OrdinalIgnoreCase)))) is not [var text, var after, var unit, var times, var name])
        {
            return;
        }

        var every = TimeSpan.FromSeconds(int.Parse(after, CultureInfo.InvariantCulture) * (double)Units[int.Parse(unit, CultureInfo.InvariantCulture)].Seconds);
        _app.StartTimer(name, text, every, int.Parse(times, CultureInfo.InvariantCulture), _where);
        _list.FocusRow(_list.Rows<object>().LastOrDefault());
    }

    private void Stop()
    {
        if (_list.SelectedItem is Row row)
        {
            if (AgreesToRemove($"Stop the timer {row.Timer.Name}?"))
            {
                var stopped = _app.Timers.Contains(row.Timer) && _app.StopTimer(row.Timer.Name);
                _app.Announcer.Answer(stopped ? $"{row.Timer.Name} is stopped" : $"{row.Timer.Name} has ended already");
                _list.FocusRow();
            }
        }
        else
        {
            _app.Announcer.Answer("Nothing selected");
        }
    }

    /// <summary>A timer, and what is told of it at the moment.</summary>
    private sealed record Row(CommandTimer Timer, string Text)
    {
        public override string ToString() => Text;
    }
}
