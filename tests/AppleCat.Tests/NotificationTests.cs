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
}
