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

using System.Collections.Immutable;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using AppleCat.Core;
using AppleCat.Core.Extensions;

namespace AppleCat;

/// <summary>A page with headings, such as the commands by category. It stays open beside the others.</summary>
internal sealed class HelpWindow : Dialog
{
    private static readonly Dictionary<string, HelpWindow> Open = [];

    internal HelpWindow(Window? owner, string title, string body, Action<string> openLink)
        : base(owner, title, canResize: true)
    {
        OnItsOwn(owner);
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
            BringUp(there);
            return;
        }

        Open[title] = new HelpWindow(owner, title, body, openLink);
        Open[title].Show();
    }
}

/// <summary>What /help says about one thing. A link in it to other help shows that in its place, and Back returns.</summary>
internal sealed class HelpTextWindow : Dialog
{
    private static HelpTextWindow? _open;

    /// <summary>Follows a link in the page, by what comes after /help.</summary>
    internal Action<string> Ask { get; }

    /// <param name="before">What the user came from by its links, the last one first.</param>
    /// <param name="show">Shows other help in place of this.</param>
    internal HelpTextWindow(Window? owner, HelpText text, ImmutableStack<HelpText> before, Action<string> openLink, Action openAll, Action<HelpText, ImmutableStack<HelpText>> show)
        : base(owner, text.Title, canResize: true)
    {
        OnItsOwn(owner);
        Size(700, 460);
        Button[] buttons = [MakeButton("_All commands", openAll), MakeButton("Close", Close, isCancel: true)];
        if (!before.IsEmpty)
        {
            buttons = [MakeButton("_Back", () => show(before.Peek(), before.Pop())), .. buttons];
        }

        // The page is still telling about its link, and goes away for the next one.
        Ask = asked => Dispatcher.BeginInvoke(() =>
        {
            if (text.Find(asked) is { } next)
            {
                show(next, before.Push(text));
            }
        });

        Fill(PageView.For(this, text.Title, text.Body, openLink, Ask, buttons), buttons);
    }

    public static void Show(Window owner, HelpText text, Action<string> openLink, Action openAll) => Show(owner, text, [], openLink, openAll);

    private static void Show(Window owner, HelpText text, ImmutableStack<HelpText> before, Action<string> openLink, Action openAll)
    {
        var there = _open;
        var window = _open = new HelpTextWindow(owner, text, before, openLink, openAll, (next, from) => Show(owner, next, from, openLink, openAll));
        window.Closed += (_, _) =>
        {
            if (_open == window)
            {
                _open = null;
            }
        };
        window.Show();
        there?.Close();
    }
}

/// <summary>AppleCat's help file: the guides, every command and the keyboard shortcuts.</summary>
internal sealed class HelpFile
{
    internal interface IViewer : IDisposable
    {
        bool HasExited { get; }
        bool CloseMainWindow();
        void WaitForExit(int milliseconds);
    }

    private sealed class Viewer(Process process) : IViewer
    {
        public bool HasExited => process.HasExited;
        public bool CloseMainWindow() => process.CloseMainWindow();
        public void WaitForExit(int milliseconds) => process.WaitForExit(milliseconds);
        public void Dispose() => process.Dispose();
    }

    private static readonly HelpFile _local = new();
    private readonly List<IViewer> _viewers = [];

    private static string FilePath { get; } = Path.Combine(AppContext.BaseDirectory, "AppleCat.chm");

    public static string? Show() => _local.Open(FilePath, Start);

    private static IViewer? Start(string path)
    {
        // In a program of its own, so that nothing in it can hold up the chat.
        var viewer = Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "hh.exe"))
        {
            UseShellExecute = false,
            ArgumentList = { path },
        });
        return viewer is null ? null : new Viewer(viewer);
    }

    internal string? Open(string path, Func<string, IViewer?> start)
    {
        for (var i = _viewers.Count - 1; i >= 0; i--)
        {
            if (Finished(_viewers[i]))
            {
                _viewers[i].Dispose();
                _viewers.RemoveAt(i);
            }
        }

        if (!File.Exists(path))
        {
            return "This copy of AppleCat came without the help file.";
        }

        try
        {
            try
            {
                using var mark = File.OpenRead(path + ":Zone.Identifier");
                return "Windows marked this help file as a download.";
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException)
            {
                // No mark on this copy. Drives such as USB sticks can't have one, and refuse the name.
            }

            if (start(path) is { } viewer)
            {
                _viewers.Add(viewer);
                return null;
            }
        }
        catch (Exception e) when (e is Win32Exception or InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            // The viewer or the file isn't available.
        }

        return "Windows couldn't open the help file.";
    }

    internal static string Guide(string why, string version)
    {
        var folder = version.Contains("-dev", StringComparison.Ordinal) ? "windows/dev" : "windows";
        var guide = new Uri(Catalog.Site, $"{folder}/getting-started/");
        return HelpPage.OfMarkdown($"{why}\n\n[Read the Windows guide online]({guide}).\n\nThe commands and keyboard shortcuts are in the Help menu.");
    }

    /// <summary>Closes the viewers. While one is open, an update can't replace the help file.</summary>
    public static void Close() => _local.Finish(TimeProvider.System);

    private static bool Finished(IViewer viewer)
    {
        try
        {
            return viewer.HasExited;
        }
        catch (Exception e) when (e is InvalidOperationException or Win32Exception)
        {
            return true;
        }
    }

    internal void Finish(TimeProvider clock)
    {
        var start = clock.GetTimestamp();
        var closing = new List<IViewer>();
        foreach (var viewer in _viewers)
        {
            try
            {
                if (!Finished(viewer) && viewer.CloseMainWindow())
                {
                    closing.Add(viewer);
                }
            }
            catch (Exception e) when (e is InvalidOperationException or Win32Exception)
            {
                // The viewer can end as we ask it to close.
            }
        }

        foreach (var viewer in closing)
        {
            var left = 1000 - (int)clock.GetElapsedTime(start).TotalMilliseconds;
            if (left <= 0)
            {
                break;
            }

            try
            {
                viewer.WaitForExit(left);
            }
            catch (Exception e) when (e is InvalidOperationException or Win32Exception)
            {
                // Nothing more to wait for.
            }
        }

        foreach (var viewer in _viewers)
        {
            viewer.Dispose();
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

    /// <summary>Everything, by version, and by development build in one of those.</summary>
    public static string All => Changelog.Join(Sections);

    public static string Since(string version) => Changelog.Since(Sections, version);
}
