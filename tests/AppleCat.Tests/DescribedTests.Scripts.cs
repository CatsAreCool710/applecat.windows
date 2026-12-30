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
using AppleCat.Core.Extensions;

namespace AppleCat.Tests;

public partial class DescribedTests
{
    /// <summary>The tab with what removed scripts and plugins left behind.</summary>
    private static ScriptsWindow Leftovers(ChatApp app, bool hasSome)
    {
        if (hasSome)
        {
            File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(app.Extensions.ScriptFolder, "data", "old")).FullName, "store.json"), "{}");
        }

        var window = new ScriptsWindow(null!, app);
        window.ShowLeftovers();
        return window;
    }

    private static RemoveExtensionWindow Removing(ChatApp app) =>
        new(null, new("When you remove Example, 1 setting stays behind unless you delete that too", app.Extensions.DataOf("Example", isPlugin: false) with { Settings = 1 }));
}
