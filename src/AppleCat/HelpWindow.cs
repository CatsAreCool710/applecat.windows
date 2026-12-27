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

using System.Diagnostics;
using System.IO;
using System.Windows;
using AppleCat.Core;

namespace AppleCat;

/// <summary>A page with headings, such as the commands by category. It stays open beside the others.</summary>
internal sealed class HelpWindow : Dialog
{
    private static readonly Dictionary<string, HelpWindow> Open = [];

    internal HelpWindow(Window? owner, string title, string body, Action<string> openLink)
        : base(owner, title, canResize: true)
    {
        ShowInTaskbar = true;
        Size(860, 640);
        var close = MakeButton("Close", Close, isCancel: true);
        Fill(PageView.For(this, title, body, openLink, close), close);
        Closed += (_, _) => Open.Remove(title);
    }

    /// <summary>Shows a page, or goes to it when it is open.</summary>
    public static void Show(Window owner, string title, string body, Action<string> openLink)
    {
        if (Open.TryGetValue(title, out var there))
        {
            there.Activate();
            return;
        }

        Open[title] = new HelpWindow(owner, title, body, openLink);
        Open[title].Show();
    }
}

/// <summary>AppleCat's help file: the guides, every command and the keyboard shortcuts.</summary>
internal static class HelpFile
{
    /// <summary>The viewers that were opened.</summary>
    private static readonly List<Process> _viewers = [];

    private static string FilePath { get; } = Path.Combine(AppContext.BaseDirectory, "AppleCat.chm");

    /// <summary>Opens it. False when this copy came without it.</summary>
    public static bool Show()
    {
        if (!File.Exists(FilePath))
        {
            return false;
        }

        // In a program of its own, so that nothing in it can hold up the chat.
        var viewer = Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "hh.exe"))
        {
            UseShellExecute = false,
            ArgumentList = { FilePath },
        });
        if (viewer is not null)
        {
            _viewers.Add(viewer);
        }

        return true;
    }

    /// <summary>Closes the viewers. While one is open, an update can't replace the help file.</summary>
    public static void Close()
    {
        foreach (var viewer in _viewers)
        {
            using (viewer)
            {
                if (!viewer.HasExited && viewer.CloseMainWindow())
                {
                    viewer.WaitForExit(1000);
                }
            }
        }

        _viewers.Clear();
    }
}

/// <summary>What changed in this version and the ones before, which comes with the program.</summary>
internal static class WhatIsNew
{
    public const string Title = "What's new";

    private static readonly Lazy<IReadOnlyList<ChangelogSection>> _sections = new(() =>
    {
        using var file = new StreamReader(typeof(WhatIsNew).Assembly.GetManifestResourceStream("CHANGELOG.md")!);
        return Changelog.Read(file.ReadToEnd());
    });

    public static IReadOnlyList<ChangelogSection> Sections => _sections.Value;

    /// <summary>Everything, by version.</summary>
    public static string All => string.Join("\n\n", Sections.Select(s => $"## {s.Version}, {s.Date.ToLowerInvariant()}\n\n{s.Text}"));

    public static string Since(string version) => Changelog.Since(Sections, version);
}
