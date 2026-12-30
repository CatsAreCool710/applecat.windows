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

using System.Windows;
using System.Windows.Controls;
using AppleCat.Core;

namespace AppleCat;

/// <summary>The messages that wait for their time.</summary>
internal sealed class LaterWindow : Dialog
{
    private const string TimeHint = "Type a time to come, such as 10m, 18:30, tomorrow 9:00 or friday 18:00";

    private readonly ChatApp _app;
    private readonly RowList _list = new("Messages") { Empty = "No messages waiting", Height = 220 };
    private readonly Button[] _buttons;

    public LaterWindow(Window? owner, ChatApp app)
        : base(owner, "Scheduled messages")
    {
        _app = app;
        var form = new Form();
        form.AddNote("They go out at their time if AppleCat is running and connected then. One that couldn't stays here until you send, change or remove it.");
        form.Add("_Messages", _list);
        _buttons = [MakeButton("_Edit…", Edit), MakeButton("_Send now", () => _ = SendAsync()), MakeButton("_Remove", Remove)];
        Fill(form, [.. _buttons, MakeButton("Close", Close, isCancel: true)]);
        Refresh();

        // They go out by themselves.
        app.Later.Changed += Refresh;
        Array.ForEach(_buttons, b => b.LostKeyboardFocus += (_, _) => Refresh());
        Closed += (_, _) => app.Later.Changed -= Refresh;
        Loaded += (_, _) => _list.FocusRow();
    }

    internal static Field[] Fields(ChatApp app, string text, string time) =>
    [
        new("_Message", text) { WhyNot = Field.Needed },
        new("_When, such as 10m, 18:30, tomorrow 9:00 or friday 18:00", time) { WhyNot = t => (time.Length == 0 || t != time) && LaterMessages.ReadTime(t, app.Clock.GetUtcNow()) is null ? TimeHint : null },
    ];

    /// <summary>Asks for a message and when it goes out. Returns whether it is kept.</summary>
    public static bool Add(Window owner, ChatApp app, Conversation where, string text)
    {
        while (FieldsWindow.For(owner, $"Send later to {where.Title}", null, Fields(app, text, "")) is [var said, var when])
        {
            // The time may have passed while the dialog was open.
            text = said;
            var now = app.Clock.GetUtcNow();
            var problem = LaterMessages.ReadTime(when, now) is { } at ? app.Later.Add(where, said, at) : TimeHint;
            if (problem is null)
            {
                app.Announcer.Answer($"Goes to {where.Title} {Wording.Coming(LaterMessages.ReadTime(when, now)!.Value, now)}");
                return true;
            }

            MessageBox.Show(owner, problem, "AppleCat", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        return false;
    }

    internal void Refresh()
    {
        _list.Refill([.. _app.Later.All.Select(m => new Row(m, _app.Later.Describe(m)))], r => r.Message);

        // Turned off, one would lose focus.
        Array.ForEach(_buttons, b => b.IsEnabled = _app.Later.All.Count > 0 || b.IsKeyboardFocused);
    }

    private LaterMessage? Selected()
    {
        if (_list.SelectedItem is Row row)
        {
            return row.Message;
        }

        _app.Announcer.Answer("Nothing selected");
        return null;
    }

    private void Edit() => Edit(fields => FieldsWindow.For(this, "Edit message", null, fields),
        problem => MessageBox.Show(this, problem, "AppleCat", MessageBoxButton.OK, MessageBoxImage.Information));

    internal void Edit(Func<Field[], string[]?> ask, Action<string> warn)
    {
        // The time stays when that field does, in which it is written as it is read.
        if (Selected() is not { } message)
        {
            return;
        }

        var time = message.At.ToLocalTime().ToString("yyyy-MM-dd H:mm", System.Globalization.CultureInfo.InvariantCulture);
        var fields = Fields(_app, message.Text, time);
        while (ask(fields) is [var text, var when])
        {
            var at = when == time ? message.At : LaterMessages.ReadTime(when, _app.Clock.GetUtcNow());
            var problem = at is null ? TimeHint : _app.Later.Edit(message, text)
                ?? (when == time ? null : _app.Later.Move(message, at.Value));
            if (problem is null)
            {
                _app.Announcer.Answer("Message changed");
                break;
            }

            warn(problem);
            fields[0] = fields[0] with { Value = text };
            fields[1] = fields[1] with { Value = when };
        }

        _list.FocusRow();
    }

    private async Task SendAsync()
    {
        if (Selected() is { } message)
        {
            _app.Announcer.Answer(await _app.Later.SendAsync(message) ?? "Sent");
            _list.FocusRow();
        }
    }

    private void Remove()
    {
        if (Selected() is { } message && AgreesToRemove($"Remove this scheduled message?\n\n{_app.Later.Describe(message)}"))
        {
            _app.Announcer.Answer(_app.Later.Remove(message) ? "Removed" : "It was sent or removed meanwhile");
            _list.FocusRow();
        }
    }

    /// <summary>A message, and what is told of it at the moment.</summary>
    private sealed record Row(LaterMessage Message, string Text)
    {
        public override string ToString() => Text;
    }
}
