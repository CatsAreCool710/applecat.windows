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

namespace AppleCat;

/// <summary>
/// A portable copy of AppleCat keeps everything in a folder named Data beside the program, and that
/// folder is all that makes it one. An installed copy has none and uses the user's profile.
/// </summary>
internal static class Portable
{
    /// <summary>What the installer leaves beside the program, to remove it again.</summary>
    public const string Uninstaller = "uninstall.exe";

    private const string DataName = "Data";

    /// <summary>What stays behind: the history is copied in its own way, and errors were about here.</summary>
    private static readonly string[] _notCopied = ["history.db", "errors.log", "restore", Backup.Replaced];

    /// <summary>Where the program itself is.</summary>
    public static string ProgramFolder { get; } = Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);

    public static bool IsPortable => DataBeside(ProgramFolder) is not null;

    /// <summary>It has .NET with it, so that it starts on any computer.</summary>
    public static bool HasRuntime => File.Exists(Path.Combine(ProgramFolder, "coreclr.dll"));

    /// <summary>The data folder of a portable copy, or null when it isn't one.</summary>
    public static string? DataBeside(string programFolder) =>
        Path.Combine(programFolder, DataName) is var data && Directory.Exists(data) ? data : null;

    /// <summary>Why a copy can't go into a folder, or null when it can.</summary>
    public static string? WhyNot(string programFolder, string dataFolder, string to)
    {
        var target = Whole(to);
        bool Meets(string folder) => target.StartsWith(Whole(folder), StringComparison.OrdinalIgnoreCase) || Whole(folder).StartsWith(target, StringComparison.OrdinalIgnoreCase);
        return Meets(programFolder) ? "AppleCat runs from there. Choose another folder"
            : Meets(dataFolder) ? "AppleCat keeps its data there. Choose another folder"
            : Directory.Exists(to) && Directory.EnumerateFileSystemEntries(to).Any() && !File.Exists(Path.Combine(to, "AppleCat.exe"))
            ? "There are other files in that folder. Choose an empty one, or one with a portable AppleCat to update"
            : null;
    }

    /// <summary>
    /// Copies the program, and with <paramref name="dataFolder"/> the settings, passwords and history
    /// in it. A portable copy that is there already gets the new program and keeps its own data.
    /// </summary>
    public static async Task MakeAsync(string programFolder, string to, string? dataFolder, HistoryStore history)
    {
        // The data gets its name last, so that half of it is never taken for all of it.
        var finished = Path.Combine(to, DataName);
        var data = finished + ".new";
        var isNew = !Directory.Exists(finished) || !Directory.EnumerateFileSystemEntries(finished).Any();
        await Task.Run(() =>
        {
            CopyAll(programFolder, to, name => !name.Equals(DataName, StringComparison.OrdinalIgnoreCase) && !name.Equals(Uninstaller, StringComparison.OrdinalIgnoreCase));
            if (!isNew)
            {
                return;
            }

            if (Directory.Exists(data))
            {
                // Left by a copy that couldn't be finished.
                Directory.Delete(data, recursive: true);
            }

            Directory.CreateDirectory(data);
            if (dataFolder is not null)
            {
                CopyAll(dataFolder, data, name => !_notCopied.Any(n => name.StartsWith(n, StringComparison.OrdinalIgnoreCase)));
                if (File.Exists(Path.Combine(data, "settings.json")))
                {
                    // This one runs, but the copy never did.
                    var store = new SettingsStore(data);
                    var settings = store.Load();
                    settings.IsRunning = false;
                    store.Save(settings);
                }
            }
        });
        if (isNew && dataFolder is not null)
        {
            await history.CopyToAsync(Path.Combine(data, "history.db"));
        }

        if (isNew)
        {
            if (Directory.Exists(finished))
            {
                Directory.Delete(finished);
            }

            Directory.Move(data, finished);
        }
    }

    private static string Whole(string folder) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)) + Path.DirectorySeparatorChar;

    private static void CopyAll(string from, string to, Func<string, bool> isWanted)
    {
        Directory.CreateDirectory(to);
        foreach (var entry in new DirectoryInfo(from).EnumerateFileSystemInfos().Where(e => isWanted(e.Name)))
        {
            var target = Path.Combine(to, entry.Name);
            if (entry is FileInfo file)
            {
                file.CopyTo(target, overwrite: true);
            }
            else if (entry.LinkTarget is null)
            {
                CopyAll(entry.FullName, target, static _ => true);
            }
        }
    }
}
