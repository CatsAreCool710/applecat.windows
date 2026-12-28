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

    /// <summary>The installer's list of the program's files, which says what is AppleCat's in a folder.</summary>
    private const string List = "files.lst";

    /// <summary>What stays behind: the history is copied in its own way, and errors were about here.</summary>
    private static readonly string[] _notCopied = ["history.db", "errors.log", "restore", "update", SingleInstance.LockName, Backup.Replaced];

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
    /// What <paramref name="profile"/> has never goes along with the program, wherever it is.
    /// </summary>
    public static async Task MakeAsync(string programFolder, string to, string? dataFolder, string profile, HistoryStore history)
    {
        // The data gets its name last, so that half of it is never taken for all of it. Until then its
        // name is one that nobody else has, so that nothing of theirs is in the way.
        var finished = Path.Combine(to, DataName);
        var data = $"{finished}.{Guid.NewGuid():N}";
        var isNew = !Directory.Exists(finished) || !Directory.EnumerateFileSystemEntries(finished).Any();
        var wasEmpty = !Directory.Exists(to) || !Directory.EnumerateFileSystemEntries(to).Any();
        var files = await Task.Run(() => ProgramFiles(programFolder, profile));
        try
        {
            await CopyAsync();
        }
        catch
        {
            // Half a copy would look like one that can be used.
            Try(() => Directory.Delete(data, recursive: true));
            if (wasEmpty)
            {
                Remove(to, files);
            }

            throw;
        }

        async Task CopyAsync()
        {
            await Task.Run(() =>
            {
                var old = Listed(to) ?? [];
                foreach (var file in files)
                {
                    var target = Path.Combine(to, file);
                    Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                    File.Copy(Path.Combine(programFolder, file), target, overwrite: true);
                }

                // What the older program had and this one doesn't.
                Remove(to, old.Except(files, StringComparer.OrdinalIgnoreCase));
                if (!isNew)
                {
                    return;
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
    }

    /// <summary>
    /// The files of the program, from its folder. The installer's list says which those are. A copy that
    /// was built from source has none, and there it is all but the user's own.
    /// </summary>
    internal static IReadOnlyList<string> ProgramFiles(string programFolder, string profile)
    {
        if (Listed(programFolder) is { } listed)
        {
            return [.. listed.Where(f => File.Exists(Path.Combine(programFolder, f))), List];
        }

        List<string> found = [];
        void Look(DirectoryInfo folder)
        {
            foreach (var entry in folder.EnumerateFileSystemInfos())
            {
                var name = Path.GetRelativePath(programFolder, entry.FullName);
                if (entry is FileInfo && !name.Equals(Uninstaller, StringComparison.OrdinalIgnoreCase))
                {
                    found.Add(name);
                }
                else if (entry is DirectoryInfo inner && inner.LinkTarget is null && !name.Equals(DataName, StringComparison.OrdinalIgnoreCase)
                    && !Whole(inner.FullName).Equals(Whole(profile), StringComparison.OrdinalIgnoreCase))
                {
                    Look(inner);
                }
            }
        }

        Look(new DirectoryInfo(programFolder));
        return found;
    }

    /// <summary>What the installer's list in a folder has, or null when there is none. Nothing outside the folder is ever taken from it.</summary>
    private static List<string>? Listed(string folder)
    {
        var path = Path.Combine(folder, List);
        return !File.Exists(path) ? null : [.. File.ReadLines(path).Select(l => l.Trim())
            .Where(l => l.Length > 0 && !l.EndsWith('\\') && !Path.IsPathRooted(l) && Whole(Path.Combine(folder, l)).StartsWith(Whole(folder), StringComparison.OrdinalIgnoreCase)
                && !l.StartsWith(DataName + '\\', StringComparison.OrdinalIgnoreCase))];
    }

    private static void Remove(string folder, IEnumerable<string> files)
    {
        foreach (var file in files)
        {
            Try(() => File.Delete(Path.Combine(folder, file)));
            for (var inner = Path.GetDirectoryName(file); !string.IsNullOrEmpty(inner); inner = Path.GetDirectoryName(inner))
            {
                // Only one that is empty goes.
                var path = Path.Combine(folder, inner);
                Try(() => Directory.Delete(path));
            }
        }
    }

    private static void Try(Action delete)
    {
        try
        {
            delete();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // It stays then.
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
