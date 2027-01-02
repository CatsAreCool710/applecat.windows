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
using System.Windows.Threading;
using AppleCat.Core;

namespace AppleCat;

/// <summary>What spam protection caught, on every network, and a way to say that it wasn't spam.</summary>
internal sealed class SpamWindow : Dialog
{
    private readonly ChatApp _app;
    private readonly RowList _list = new("Messages") { Height = 300, MinWidth = 560 };
    private readonly Button _allow;
    private readonly Button _view;
    private readonly Button _clear;
    private IReadOnlyList<CaughtMessage> _shown = [];

    public SpamWindow(Window? owner, ChatApp app)
        : base(owner, "Caught spam", canResize: true)
    {
        _app = app;
        _list.Empty = CaughtSpam.Empty(app);
        var form = new Form();
        form.AddNote(CaughtSpam.About);
        form.Add("_Messages", _list);
        _allow = MakeButton("_It wasn't spam", Allow);
        _view = MakeButton("_View message", View, isDefault: true);
        _clear = MakeButton("C_lear the list", () =>
        {
            CaughtSpam.Clear(app);
            Refill();
            _list.FocusRow();
            app.Announcer.Answer("The list is empty");
        });
        Fill(form, _view, _allow, _clear, MakeButton("Close", Close, isCancel: true));
        _list.Chosen += _ => View();
        Refill();

        // Nothing tells when there is more.
        DispatcherTimer look = new() { Interval = TimeSpan.FromSeconds(1) };
        look.Tick += (_, _) => Refill();
        Loaded += (_, _) =>
        {
            look.Start();
            _list.FocusRow();
        };
        Closed += (_, _) => look.Stop();
    }

    /// <summary>More come above it. The one that the user is at stays selected.</summary>
    internal void Refill()
    {
        var now = CaughtSpam.Of(_app);
        if (_list.Items.Count == 0 || !now.SequenceEqual(_shown))
        {
            _shown = now;
            _list.Refill([.. now.Select(c => new Row(c, c.Describe(_app)))], r => r.Caught);
            _allow.IsEnabled = _view.IsEnabled = _clear.IsEnabled = now.Count > 0;
        }
    }

    private void Allow()
    {
        if (_list.SelectedItem is Row row)
        {
            var said = CaughtSpam.Allow(row.Caught);
            Refill();
            _list.FocusRow();
            _app.Announcer.Answer(said);
        }
    }

    private void View()
    {
        if (_list.SelectedItem is Row { Caught.Message: var message })
        {
            new TextWindow(this, $"Message from {message.Nick}", message.Text).ShowDialog();
        }
    }

    private sealed record Row(CaughtMessage Caught, string About)
    {
        public override string ToString() => About;
    }
}
