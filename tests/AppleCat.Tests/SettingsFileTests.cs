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

using System.IO;
using AppleCat.Core;
using AppleCat.Core.Tests;

namespace AppleCat.Tests;

public sealed class SettingsFileTests
{
    [Theory]
    [InlineData("settings.ini", "Try servers.ini")]
    [InlineData("servers.ini", "1 server couldn't be read")]
    public void Import_points_to_the_list_or_names_the_skipped_count(string file, string expected) => OneThread.Run(async () =>
    {
        await using var t = new TestApp();
        var folder = Directory.CreateDirectory(t.App.DataFolder).FullName;
        File.WriteAllText(Path.Combine(folder, "settings.ini"), "[settings]\nnick=ann");
        File.WriteAllText(Path.Combine(folder, "servers.ini"), "[servers]\nn0=AlphaSERVER:alpha.example\nn1=BadSERVER:bad.example:6667x");
        var (found, problem, notice) = await ImportWindow.ReadAsync(t.App, [Path.Combine(folder, file)]);
        Assert.Equal(file == "settings.ini", found.Count == 0);
        Assert.Contains(expected, problem ?? notice, StringComparison.Ordinal);
        Assert.Single(t.App.Networks);
    });
}
