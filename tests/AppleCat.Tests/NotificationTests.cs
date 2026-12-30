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
using AppleCat.Core.Tests;
using Windows.UI.Notifications;
using Xunit;

namespace AppleCat.Tests;

public sealed class NotificationTests
{
    [Fact]
    public void Each_answer_of_Windows_has_words_of_its_own()
    {
        NotificationSetting?[] all = [null, .. Enum.GetValues<NotificationSetting>().Where(s => s != NotificationSetting.DisabledByManifest)];
        Assert.Equal(all.Length, all.Select(Notifications.Describe).Distinct().Count());
        Assert.Contains("turned off, in its settings", Notifications.Describe(NotificationSetting.DisabledForApplication), StringComparison.Ordinal);
    }

    [Fact]
    public void Starting_again_clears_old_notifications_and_returns_any_late_reply()
    {
        var cleared = 0;
        var notes = new Notifications(() => cleared++, _ => { });
        var sent = false;
        notes.Chosen += (_, _, _) => sent = true;
        string? reason = null;
        string? kept = null;
        notes.NotSent += (title, text) => (reason, kept) = (title, text);
        notes.Used("old", "reply", "  my answer\r\nsecond");
        Assert.Equal("  my answer\r\nsecond", kept);
        Assert.Contains("started again", reason, StringComparison.Ordinal);
        Assert.False(sent);
        Assert.Equal(1, cleared);
    }

    [Fact]
    public void The_old_list_is_cleared_even_when_nobody_replies()
    {
        var cleared = 0;
        _ = new Notifications(() => cleared++, _ => { });
        Assert.Equal(1, cleared);
    }

    [Fact]
    public void Closing_an_unread_chat_ends_its_notification() => OneThread.Run(async () =>
    {
        await using var t = new TestApp();
        var ann = t.Network.OpenChat("ann");
        t.App.Current = t.Network.Server;
        t.App.IsActive = false;
        var line = new ChatLine(t.App.Wording) { Kind = LineKind.Message, Text = "hello", Sender = "ann", Time = t.App.Clock.GetUtcNow() };
        ann.Add(line);
        ann.CountUnread(line);
        var removed = new List<string>();
        var notes = new Notifications(() => { }, removed.Add);
        var alert = new Alert(AlertKind.PrivateMessage, ann, line, false);
        notes.Remember("mine", alert);
        notes.Clean();
        Assert.Empty(removed);
        await t.Network.CloseAsync(ann);
        Assert.True(ann.Unread > 0);
        notes.Clean();
        Assert.Equal("mine", Assert.Single(removed));
        notes.Clean();
        Assert.Single(removed);
    });

    [Fact]
    public void A_late_reply_never_goes_to_a_new_notification_of_the_same_chat() => OneThread.Run(async () =>
    {
        await using var t = new TestApp();
        var ann = t.Network.OpenChat("ann");
        var line = new ChatLine(t.App.Wording) { Kind = LineKind.Message, Text = "later", Sender = "ann", Time = t.App.Clock.GetUtcNow() };
        var previous = new Notifications(() => { }, _ => { });
        var current = new Notifications(() => { }, _ => { });
        var newer = new Alert(AlertKind.PrivateMessage, ann, line, false);
        current.Remember("same", newer);
        string? kept = null;
        Alert? selected = null;
        current.NotSent += (_, text) => kept = text;
        current.Chosen += (alert, _, _) => selected = alert;
        current.Used("same", "reply", "old answer", previous.Instance);
        Assert.Null(selected);
        Assert.Equal("old answer", kept);
        current.Used("same", "reply", "new answer", current.Instance);
        Assert.Same(newer, selected);
    });
}
