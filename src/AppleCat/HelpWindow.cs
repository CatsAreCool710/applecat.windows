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
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using AppleCat.Core;

namespace AppleCat;

/// <summary>A page with headings, such as the commands by category. It stays open beside the others.</summary>
internal sealed class HelpWindow : Window
{
    private static readonly Dictionary<string, HelpWindow> Open = [];

    private HelpWindow(Window owner, string title, string body, Action<string> openLink)
    {
        var page = new WebBrowser();
        Title = title;
        Owner = owner;
        (Width, Height) = (860, 640);
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        AutomationProperties.SetName(page, title);
        Content = page;
        page.Navigating += (_, e) =>
        {
            // The page itself has no address. A link in it opens in the browser.
            if (e.Uri is { IsAbsoluteUri: true, Scheme: not "about" } link)
            {
                e.Cancel = true;
                if (link.Scheme is "http" or "https")
                {
                    openLink(link.AbsoluteUri);
                }
            }
        };
        page.LoadCompleted += (_, _) => page.Focus();
        Loaded += (_, _) => page.NavigateToString(HelpPage.Document(title, body, Style()));

        // The page takes the keys before the window can see them.
        ComponentDispatcher.ThreadPreprocessMessage += OnMessage;
        Closed += (_, _) =>
        {
            ComponentDispatcher.ThreadPreprocessMessage -= OnMessage;
            Open.Remove(title);
            page.Dispose();
        };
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

    private void OnMessage(ref MSG message, ref bool isHandled)
    {
        const int KeyDown = 0x100;
        const int Escape = 0x1B;
        if (!isHandled && IsActive && message.message == KeyDown && message.wParam == Escape)
        {
            isHandled = true;
            Close();
        }
    }

    /// <summary>The colors and text size that the rest of AppleCat has.</summary>
    private static new string Style()
    {
        static string Of(string name)
        {
            var color = ((SolidColorBrush)Application.Current.Resources[name]).Color;
            return $"#{color.R:X2}{color.G:X2}{color.B:X2}";
        }

        var size = (16 * Theme.Scale).ToString("0", CultureInfo.InvariantCulture);
        return $"body{{background:{Of(Theme.Back)};color:{Of(Theme.Text)};font:{size}px/1.5 'Segoe UI',sans-serif;margin:1em 2em;max-width:50em}}"
            + $"a{{color:{Of(Theme.Text)}}}h1{{font-size:1.7em}}h2{{font-size:1.4em;margin-top:1.6em;border-bottom:1px solid {Of(Theme.Line)}}}h3{{font-size:1.1em;margin-bottom:.2em}}p{{margin:.3em 0}}";
    }
}

/// <summary>AppleCat's help file: the guides, every command and the keyboard shortcuts.</summary>
internal static class HelpFile
{
    private static string FilePath { get; } = Path.Combine(AppContext.BaseDirectory, "AppleCat.chm");

    /// <summary>Opens it. False when this copy came without it.</summary>
    public static bool Show()
    {
        if (!File.Exists(FilePath))
        {
            return false;
        }

        // In a program of its own, so that nothing in it can hold up the chat.
        using var _ = Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "hh.exe"))
        {
            UseShellExecute = false,
            ArgumentList = { FilePath },
        });
        return true;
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
