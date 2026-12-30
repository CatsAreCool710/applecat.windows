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
    private const string ProgramName = "AppleCat.exe";

    /// <summary>The installer's list of the program's files, which says what is AppleCat's in a folder.</summary>
    private const string List = "files.lst";

    /// <summary>What stays behind: the history is copied in its own way, and errors were about here.</summary>
    private static readonly string[] _notCopied = ["history.db", "errors.log", "restore", "update", SingleInstance.LockName, Backup.Replaced];

    /// <summary>What only a data folder has.</summary>
    private static readonly string[] _ofData = ["settings.json", "secrets.json", "history.db"];

    /// <summary>What a file in <see cref="List"/> never has in its name. The parts of it are apart by a \.</summary>
    private static readonly char[] _notInNames = [.. Path.GetInvalidFileNameChars().Except(['\\'])];

    /// <summary>Where the program itself is.</summary>
    public static string ProgramFolder { get; } = Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);

    public static bool IsPortable => DataBeside(ProgramFolder) is not null;

    /// <summary>It has .NET with it, so that it starts on any computer.</summary>
    public static bool HasRuntime => File.Exists(Path.Combine(ProgramFolder, "coreclr.dll"));

    /// <summary>The data folder of a portable copy, or null when it isn't one.</summary>
    public static string? DataBeside(string programFolder) =>
        Path.Combine(programFolder, DataName) is var data && Directory.Exists(data) ? data : null;

    public static Task<string?> WhyNotAsync(string programFolder, string dataFolder, string to) => Task.Run(() =>
    {
        try
        {
            return WhyNot(programFolder, dataFolder, to);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return "The folder couldn't be checked: " + e.Message;
        }
    });

    /// <summary>Why a copy can't go into a folder, or null when it can.</summary>
    public static string? WhyNot(string programFolder, string dataFolder, string to)
    {
        var target = Whole(to);
        bool Meets(string folder) => target.StartsWith(Whole(folder), StringComparison.OrdinalIgnoreCase) || Whole(folder).StartsWith(target, StringComparison.OrdinalIgnoreCase);
        return Meets(programFolder) ? "AppleCat runs from there. Choose another folder"
            : Meets(dataFolder) ? "AppleCat keeps its data there. Choose another folder"
            : File.Exists(Path.Combine(to, Uninstaller)) || (File.Exists(Path.Combine(to, ProgramName)) && DataBeside(to) is null)
            // A Data folder there would hide the settings that it has.
            ? "An AppleCat that isn't portable is in that folder. Choose another folder"
            : Directory.Exists(to) && Directory.EnumerateFileSystemEntries(to).Any() && !File.Exists(Path.Combine(to, ProgramName))
            ? "There are other files in that folder. Choose an empty one, or one with a portable AppleCat to update"
            : IsMixed(programFolder, dataFolder) ? Mixed
            : null;
    }

    private const string Mixed = "AppleCat keeps its data among its program files here, and can't tell them apart. Start it with another data folder to make a portable copy";

    /// <summary>Whether someone's data is among the program's files, where no list says which are which.</summary>
    private static bool IsMixed(string programFolder, string profile) => Listed(programFolder) is null && IsData(new DirectoryInfo(programFolder), profile);

    /// <summary>Whether a folder has someone's settings or history in it, also when that isn't what is used now, or is reached by another path.</summary>
    private static bool IsData(DirectoryInfo folder, string profile) =>
        Whole(folder.FullName).Equals(Whole(profile), StringComparison.OrdinalIgnoreCase)
        || _ofData.Any(f => File.Exists(Path.Combine(folder.FullName, f)));

    /// <summary>
    /// Copies the program, and with <paramref name="dataFolder"/> the settings, passwords and history
    /// in it. A portable copy that is there already gets the new program and keeps its own data.
    /// What <paramref name="profile"/> has never goes along with the program, wherever it is.
    /// </summary>
    public static Task MakeAsync(string programFolder, string to, string? dataFolder, string profile, HistoryStore history, Action<string>? removeOld = null, Action<string>? copied = null) =>
        Task.Run(() => MakeOnDiskAsync(programFolder, to, dataFolder, profile, history, removeOld, copied));

    private static async Task MakeOnDiskAsync(string programFolder, string to, string? dataFolder, string profile, HistoryStore history, Action<string>? removeOld, Action<string>? copied)
    {
        // All of it is written beside what is there, and changes places with it when it is complete.
        // Until then the names are ones that nobody else has, so that nothing of theirs is in the way.
        var mark = Guid.NewGuid().ToString("N");
        var finished = Path.Combine(to, DataName);
        var (data, fresh, before) = ($"{finished}.{mark}", Path.Combine(to, $"new.{mark}"), Path.Combine(to, $"old.{mark}"));
        var isNew = !Directory.Exists(finished) || !Directory.EnumerateFileSystemEntries(finished).Any();
        var files = ProgramFiles(programFolder, profile);
        if (files.Select(f => LinkOn(programFolder, f) ?? LinkOn(to, f)).FirstOrDefault(l => l is not null) is { } link)
        {
            throw new IOException($"{link} is a link to another folder.");
        }

        IReadOnlyList<string> older = [.. (Listed(to) ?? []).Where(f => LinkOn(to, f) is null), List];
        List<(string From, string To)> moved = [];
        try
        {
            Prepare();
            if (isNew && dataFolder is not null)
            {
                await history.CopyToAsync(Path.Combine(data, "history.db"));
                copied?.Invoke(data);
            }

            Switch();
        }
        catch
        {
            foreach (var (from, where) in moved.AsEnumerable().Reverse())
            {
                Try(() => File.Move(where, from));
            }

            Try(() => Directory.Delete(data, recursive: true));
            Try(() => Directory.Delete(fresh, recursive: true));
            RemoveFolders(to, files);
            // What couldn't go back is still in it, and then it stays.
            RemoveFolders(before, older.Concat(files));
            Try(() => Directory.Delete(before));
            throw;
        }

        // What the older program had and this one doesn't is in there too.
        removeOld ??= path => Directory.Delete(path, recursive: true);
        Try(() => removeOld(before));
        Try(() => Directory.Delete(fresh, recursive: true));
        RemoveFolders(to, older);

        void Prepare()
        {
            foreach (var file in files)
            {
                var target = Path.Combine(fresh, file);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(Path.Combine(programFolder, file), target);
            }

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

                    // It may go to another computer, so this is asked for there again.
                    settings.Preferences.OfSystem.Remove(IconMenu.InPortable.Name);
                    store.Save(settings);
                }
            }
        }

        void Switch()
        {
            List<string> replaced = [.. older.Union(files, StringComparer.OrdinalIgnoreCase).Where(f => File.Exists(Path.Combine(to, f)))];
            foreach (var file in replaced)
            {
                // A program that runs could be moved, but not deleted.
                using var isFree = new FileStream(Path.Combine(to, file), FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            }

            foreach (var file in replaced)
            {
                Move(Path.Combine(to, file), Path.Combine(before, file));
            }

            foreach (var file in files)
            {
                Move(Path.Combine(fresh, file), Path.Combine(to, file));
            }

            if (isNew)
            {
                // Last, so that half of the data is never taken for all of it.
                if (Directory.Exists(finished))
                {
                    Directory.Delete(finished);
                }

                Directory.Move(data, finished);
            }
        }

        void Move(string from, string where)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(where)!);
            File.Move(from, where);
            moved.Add((from, where));
        }
    }

    /// <summary>
    /// The files of the program, from its folder. The installer's list says which those are. A copy that
    /// was built from source has none, and there it is all but the user's own, which must not be among it.
    /// </summary>
    internal static IReadOnlyList<string> ProgramFiles(string programFolder, string profile)
    {
        if (Listed(programFolder) is { } listed)
        {
            return [.. listed.Where(f => File.Exists(Path.Combine(programFolder, f))), List];
        }

        if (IsMixed(programFolder, profile))
        {
            throw new IOException(Mixed + ".");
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
                    && !IsData(inner, profile))
                {
                    Look(inner);
                }
            }
        }

        Look(new DirectoryInfo(programFolder));
        return found;
    }

    /// <summary>
    /// What the installer's list in a folder has, or null when there is none. A list that doesn't have
    /// AppleCat itself in it is someone else's. Setup reads these lists by the same rules.
    /// </summary>
    private static List<string>? Listed(string folder)
    {
        var path = Path.Combine(folder, List);
        return File.Exists(path) && File.ReadLines(path).Where(IsProgramFile).ToList() is var files && files.Contains(ProgramName, StringComparer.OrdinalIgnoreCase) ? files : null;
    }

    /// <summary>
    /// Whether a name from a list is one of a file in the program's folder, written in the only way that
    /// lists have it, and not in Data. Windows would find the same file by other ways to write it too.
    /// </summary>
    internal static bool IsProgramFile(string name)
    {
        var parts = name.Split('\\');
        return name.IndexOfAny(_notInNames) < 0 && parts.All(p => p is [.., not ('.' or ' ')]) && !parts[0].Equals(DataName, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The folder on the way to a file that is a link to somewhere else, or null.</summary>
    private static string? LinkOn(string folder, string file)
    {
        for (var inner = Path.GetDirectoryName(file); !string.IsNullOrEmpty(inner); inner = Path.GetDirectoryName(inner))
        {
            if (new DirectoryInfo(Path.Combine(folder, inner)) is { Exists: true, LinkTarget: not null } link)
            {
                return link.FullName;
            }
        }

        return null;
    }

    /// <summary>Takes the folders that these files were in away, when nothing is in them any more.</summary>
    private static void RemoveFolders(string folder, IEnumerable<string> files)
    {
        foreach (var file in files)
        {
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
