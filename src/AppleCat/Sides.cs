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

/// <summary>How much room the lists beside the messages get.</summary>
internal static class Sides
{
    /// <summary>What the messages keep, whatever the lists would like.</summary>
    internal const double Middle = SplitArea.LeastWidth;

    /// <summary>What a list can still be read in.</summary>
    private const double LeastTree = 120;
    private const double LeastPeople = 100;
    private const double Between = 12;

    /// <summary>
    /// The width of each list, or 0 for one that isn't there. They get narrower first. When that isn't
    /// enough, the nick list goes, and then the list of buffers, but none that the user is in.
    /// </summary>
    internal static (double Tree, double People) Fit(double width, double tree, double people, bool hides, bool keepsTree = false, bool keepsPeople = false)
    {
        if (width <= 0)
        {
            return (tree, people);
        }

        var room = width - Middle - Between;
        var (leastTree, leastPeople) = (Math.Min(tree, LeastTree), Math.Min(people, LeastPeople));
        bool IsTooMuch() => hides && leastTree + leastPeople > room;
        if (IsTooMuch() && !keepsPeople)
        {
            (people, leastPeople) = (0, 0);
        }

        if (IsTooMuch() && !keepsTree)
        {
            (tree, leastTree) = (0, 0);
        }

        var (wanted, least) = (tree + people, leastTree + leastPeople);
        if (wanted <= room || wanted <= least)
        {
            return (tree, people);
        }

        var part = Math.Clamp((room - least) / (wanted - least), 0, 1);
        return (Math.Floor(leastTree + ((tree - leastTree) * part)), Math.Floor(leastPeople + ((people - leastPeople) * part)));
    }
}
