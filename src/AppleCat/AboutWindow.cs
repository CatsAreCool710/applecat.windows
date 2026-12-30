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

using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using AppleCat.Core;

namespace AppleCat;

/// <summary>The version, who made it, and what it is made with, with every license.</summary>
internal sealed class AboutWindow : Dialog
{
    /// <summary>One thing that is in AppleCat. The license's text is in a file of that name in Licenses, or in one of its own.</summary>
    internal sealed record Part(string Name, string By, string License, string? File = null)
    {
        public override string ToString() => $"{Name}, {License}";
    }

    internal static Part[] Parts { get; } =
    [
        new("AppleCat", "Copyright © 2026 Jeremiah Ticket", "GPL-3.0"),
        new(".NET, with WPF", "Copyright © .NET Foundation and Contributors", "MIT"),
        new("Acornima", "Copyright © Adam Simon", "BSD-3-Clause"),
        new("AngleSharp", "Copyright © 2013-2027 AngleSharp", "MIT"),
        new("Atkinson Hyperlegible font", "Copyright © 2020 Braille Institute of America, Inc.", "OFL-1.1"),
        new("BouncyCastle.Cryptography", "Copyright © 2000-2026 Legion of the Bouncy Castle Inc.", "MIT"),
        new("CommunityToolkit.Mvvm", "Copyright © .NET Foundation and Contributors", "MIT"),
        new("Emoji names", "Copyright © Unicode, Inc.", "Unicode-3.0"),
        new("ExifLibNet", "Copyright © Özgür Özçıtak", "MIT"),
        new("MetadataExtractor", "Copyright © Drew Noakes", "Apache-2.0"),
        new("Meziantou.Framework.Unicode", "Copyright © Gérald Barré", "MIT"),
        new("Concentus", "Copyright © Xiph.Org Foundation, Skype Limited, CSIRO, Microsoft Corporation, Jean-Marc Valin, Gregory Maxwell, Mark Borgerding, Timothy B. Terriberry and Logan Stromberg", "BSD-3-Clause"),
        new("Concentus.OggFile", "Copyright © Logan Stromberg and Andrew Ward", "MIT"),
        new("Jint", "Copyright © Sebastien Ros", "BSD-2-Clause"),
        new("Libgcrypt", "Copyright © Free Software Foundation, Inc. and g10 Code GmbH", "LGPL-2.1"),
        new("Libgpg-error", "Copyright © g10 Code GmbH", "LGPL-2.1"),
        new("libotr", "Copyright © Ian Goldberg, David Goulet, Rob Smits, Chris Alexander, Willy Lew, Lisa Du and Nikita Borisov", "LGPL-2.1"),
        new("Markdig", "Copyright © Alexandre Mutel", "BSD-2-Clause"),
        new("Microsoft.Data.Sqlite", "Copyright © Microsoft Corporation", "MIT"),
        new("Microsoft.Toolkit.Uwp.Notifications", "Copyright © .NET Foundation and Contributors", "MIT"),
        new("MimeMapping", "Copyright © Matthew Little", "MIT"),
        new("NAudio", "Copyright © Mark Heath", "MIT"),
        new("NuGet.Versioning", "Copyright © Microsoft Corporation", "Apache-2.0"),
        new("NVorbis", "Copyright © Andrew Ward", "MIT"),
        new("NVDA controller client", "Copyright © NV Access Limited and contributors", "LGPL-2.1"),
        new("Sounds", "By Jeremiah Ticket and Storm Dragon. Those that aren't under this license are under AppleCat's own.", "WTFPL"),
        new("OpenDyslexic font", "Copyright © 2019 Abbie Gonzalez, with Reserved Font Name OpenDyslexic", "OFL-1.1", "OFL-1.1 OpenDyslexic"),
        new("SQLitePCLRaw", "Copyright © 2014-2025 SourceGear, LLC. The SQLite library itself is in the public domain.", "Apache-2.0"),
        new("Tolk", "Copyright © Davy Kager", "LGPL-3.0"),
        new("XmpCore", "Copyright © Adobe Systems Incorporated, and Drew Noakes for .NET", "BSD-3-Clause"),
    ];

    private readonly RowList _parts = new("Licenses") { Height = 200, ItemsSource = Parts };
    private readonly string _folder;
    private readonly ChatApp? _app;

    public AboutWindow(Window owner, string folder, ChatApp? app = null)
        : base(owner, "About AppleCat")
    {
        (_folder, _app) = (folder, app);
        var form = new Form();
        form.AddNote($"{VersionText()}\n{(Portable.IsPortable ? "Portable copy" : "")}".TrimEnd()
            + "\n\nAn IRC client for Windows.\nCopyright © 2026 Jeremiah Ticket\n\n"
            + "AppleCat is free software under the GNU General Public License, version 3 or later. It comes without any warranty.\n\n"
            + $"Settings and history: {folder}");
        form.Add("_Made with", _parts);
        _parts.SelectedIndex = 0;
        _parts.Chosen += _ => ShowLicense();
        Fill(form, MakeButton("Show _license", ShowLicense), MakeButton("_Copy version", () => Clipboards.Copy(_app!, VersionText(), "Copied")), MakeButton("_Debug report…", () => TextWindow.ForReport(this, _app!).ShowDialog()), MakeButton("Open data _folder", OpenFolder),
            MakeButton("Close", Close, isDefault: false, isCancel: true));
        Loaded += (_, _) => MoveFocus(new System.Windows.Input.TraversalRequest(System.Windows.Input.FocusNavigationDirection.First));
    }

    /// <summary>What to tell when something is wrong: the versions of AppleCat, .NET and Windows.</summary>
    internal static string VersionText()
    {
        // After a plus, it has the commit it was made from.
        var whole = typeof(AboutWindow).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "";
        var commit = whole.IndexOf('+', StringComparison.Ordinal) is > 0 and var at ? whole[(at + 1)..] : "";
        return $"AppleCat {ChatApp.Version}{(commit.Length >= 7 ? $" ({commit[..7]})" : "")}\n{RuntimeInformation.FrameworkDescription}, {RuntimeInformation.OSDescription}";
    }

    /// <summary>A license's text, or null if its file is gone.</summary>
    internal static string? TextOf(Part part)
    {
        var file = Path.Combine(AppContext.BaseDirectory, "Licenses", (part.File ?? part.License) + ".txt");
        return File.Exists(file) ? $"{part.Name}\n{part.By}\n\n{File.ReadAllText(file)}" : null;
    }

    private void ShowLicense()
    {
        if (_parts.SelectedItem is not Part part)
        {
            return;
        }

        if (TextOf(part) is { } text)
        {
            new TextWindow(this, $"License of {part.Name}", text, false).ShowDialog();
        }
        else
        {
            MessageBox.Show(this, $"The file Licenses\\{part.File ?? part.License}.txt is missing.", Title, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    /// <summary>What to send along when something is wrong. It has no names, addresses or messages.</summary>
    internal static string Report(ChatApp app) => DebugReport.Of(app, VersionText().ReplaceLineEndings("\n").Split('\n')[0], Portable.IsPortable ? "Portable copy" : "Installed copy");

    private void OpenFolder()
    {
        if (Folders.Open(_folder) is { } problem)
        {
            _app?.Announcer.Answer(problem);
        }
    }
}
