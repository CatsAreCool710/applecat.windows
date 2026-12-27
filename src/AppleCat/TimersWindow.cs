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
    private readonly RowList _list = new("Timers") { Height = 220 };
    private readonly Button _stop;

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
        Loaded += (_, _) => _list.FocusRow();
    }

    /// <summary>What to fill in for a new one.</summary>
    internal static Field[] Fields(string name) =>
    [
        new("_Command or message", "/speak Tea is ready") { WhyNot = Field.Needed },
        new("_After", "5") { WhyNot = Whole(1) },
        new("_Unit", "1", FieldKind.Choice) { Choices = [.. Units.Select(u => u.Name)] },
        new("How _often, or 0 until stopped", "1") { WhyNot = Whole(0) },
        new("_Name", name) { WhyNot = Field.Word },
    ];

    private static Func<string, string?> Whole(int least) =>
        text => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n >= least && n <= 100_000 ? null : $"Type a number from {least} to 100000";

    private void Refresh()
    {
        _list.Refill([.. _app.Timers.Select(t => new Row(t))], r => r.Timer);
        _stop.IsEnabled = _app.Timers.Count > 0;
    }

    private void Add()
    {
        var number = Enumerable.Range(1, _app.Timers.Count + 1).First(n => _app.Timers.TrueForAll(t => t.Name != $"timer{n}"));
        if (FieldsWindow.For(this, "Add timer", null, Fields($"timer{number}")) is not [var text, var after, var unit, var times, var name])
        {
            return;
        }

        var every = TimeSpan.FromSeconds(int.Parse(after, CultureInfo.InvariantCulture) * (double)Units[int.Parse(unit, CultureInfo.InvariantCulture)].Seconds);
        _app.StartTimer(name, text, every, int.Parse(times, CultureInfo.InvariantCulture), _where);
        Refresh();
        _list.FocusRow(_list.Rows<object>().LastOrDefault());
    }

    private void Stop()
    {
        if (_list.SelectedItem is Row row)
        {
            _app.Timers.Remove(row.Timer);
            _app.Announcer.Answer($"{row.Timer.Name} is stopped");
            Refresh();
            _list.FocusRow();
        }
    }

    private sealed record Row(CommandTimer Timer)
    {
        public override string ToString() => $"{Timer.Spoken}, in {Timer.Where.Title}";
    }
}
