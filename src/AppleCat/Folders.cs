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

using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using AppleCat.Core;
using Microsoft.Win32;

namespace AppleCat;

/// <summary>Windows' own windows for choosing files and folders, and File Explorer.</summary>
internal static class Folders
{
    /// <summary>
    /// Asks for files or a folder. True when something was chosen. Windows makes the folder that was looked at the
    /// current one of the program, and what lies there isn't AppleCat's, so this goes back.
    /// </summary>
    public static bool Ask(this CommonItemDialog picker, Window owner)
    {
        ArgumentNullException.ThrowIfNull(picker);
        if (picker is FileDialog files)
        {
            files.RestoreDirectory = true;
        }

        try
        {
            return picker.ShowDialog(owner) == true;
        }
        finally
        {
            GoHome();
        }
    }

    /// <summary>Makes the program's own folder the current one.</summary>
    public static void GoHome()
    {
        try
        {
            Environment.CurrentDirectory = Portable.ProgramFolder;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // It can be on a drive that is gone.
            Environment.CurrentDirectory = Environment.SystemDirectory;
        }
    }

    /// <summary>Opens a folder in File Explorer. Returns what went wrong, or null.</summary>
    public static string? Open(string folder) => Explore($"\"{Path.TrimEndingDirectorySeparator(folder)}\"");

    /// <summary>Shows a file where it is. What someone sent isn't opened from here. Returns what went wrong, or null.</summary>
    public static string? Show(string file) => Explore($"/select,\"{file}\"");

    /// <summary>What starts File Explorer, or null when it isn't there. Never by its name alone, which could also be a file somewhere else.</summary>
    internal static ProcessStartInfo? Explorer(string arguments) =>
        Programs.Find("explorer.exe") is { } program ? new(program) { UseShellExecute = false, Arguments = arguments, WorkingDirectory = Path.GetDirectoryName(program) } : null;

    private static string? Explore(string arguments)
    {
        try
        {
            if (Explorer(arguments) is not { } start)
            {
                return "File Explorer can't be found";
            }

            using var _ = Process.Start(start);
            return null;
        }
        catch (Win32Exception e)
        {
            return "File Explorer couldn't be started: " + e.Message;
        }
    }
}
