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

using System.IO;
using System.Windows;
using System.Windows.Controls;
using AppleCat.Core;
using AppleCat.Core.Extensions;

namespace AppleCat;

/// <summary>Shows what a package of a script or plugin says about itself, and installs it if the user wants that.</summary>
internal sealed class InstallWindow : Dialog
{
    private readonly ChatApp _app;
    private readonly ExtensionPackage _package;
    private bool _isBusy;
    private readonly CheckBox? _loads;

    public InstallWindow(Window? owner, ChatApp app, ExtensionPackage package)
        : base(owner!, $"Install {package.Info.Name}")
    {
        _app = app;
        _package = package;
        var form = new Form();
        var note = form.AddNote(TextOf(app.Extensions, package));
        System.Windows.Automation.AutomationProperties.SetName(note, "Details");
        if (app.Extensions.WhyNot(package) is not null)
        {
            Fill(form, MakeButton("Close", Close, isCancel: true));
        }
        else
        {
            if (app.Extensions.Find(package.Info.Name) is null)
            {
                _loads = form.AddCheck("_Load it now and each time AppleCat starts", true);
            }

            Fill(form, MakeButton(app.Extensions.Has(package) ? "_Replace" : "_Install", () => _ = InstallAsync(), isDefault: true), MakeButton("Cancel", Close, isCancel: true));
        }

        Loaded += (_, _) => note.Focus();
    }

    /// <summary>Opens a package and asks about it. Says so when it can't be read.</summary>
    public static void Open(Window owner, ChatApp app, string path)
    {
        try
        {
            new InstallWindow(owner, app, ExtensionPackage.Open(path)).ShowDialog();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            MessageBox.Show(owner, e.Message, Path.GetFileName(path), MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    internal static string TextOf(ExtensionList all, ExtensionPackage package)
    {
        var info = package.Info;
        var lines = new List<string> { $"{info.Name}{(info.Version.Length > 0 ? " " + info.Version : "")}, {info.Kind}" };
        if (info.About.Length > 0)
        {
            lines.Add(info.About);
        }

        lines.Add("");
        lines.Add("Author: " + (info.Author.Length > 0 ? info.Author : "not given"));
        lines.Add("License: " + (info.License.Length > 0 ? info.License : "not given"));
        if (info.Website.Length > 0)
        {
            lines.Add("Website: " + info.Website);
        }

        lines.Add("Uses: " + (info.IsPlugin ? "anything, as every plugin can" : package.Uses.Count == 0 ? "nothing outside AppleCat" : string.Join(", ", package.Uses)));
        if (info.Places.Length > 0)
        {
            lines.Add(info.Places);
        }

        lines.AddRange(info.Libraries.Where(l => all.WhyNoLibrary(l) is not null).Select(l => $"Gets the library {l.Name} from AppleCat's site, which it needs"));
        lines.AddRange(info.Files.Select(f => $"Comes with {f}"));
        if (all.WhyNot(package) is { } problem)
        {
            lines.Add("");
            lines.Add($"It can't be installed: {problem}.");
        }
        else
        {
            if (all.Has(package))
            {
                var old = all.InfoOf(info.Name, info.IsPlugin).Version;
                lines.Add($"Replaces: {(old.Length > 0 ? "version " + old : "the one you have")}. Its settings are kept");
                if (ExtensionChange.For(info.Changes.Where(c => old.Length == 0 || ProgramVersion.IsNewer(c.Version, old)), ClientKind.Gui) is { Length: > 0 } changes)
                {
                    lines.Add("");
                    lines.Add(ExtensionChange.TextOf(changes));
                }
            }

            lines.Add("");
            lines.Add("These details come from the package, and nobody has checked them. Only install what you trust.");
        }

        return string.Join('\n', lines);
    }

    private async Task InstallAsync()
    {
        // Libraries that it needs may have to be fetched, and pressing it again meanwhile does nothing.
        if (_isBusy)
        {
            return;
        }

        _isBusy = true;
        var problem = await _app.Catalog.InstallAsync(_package, _loads?.IsChecked == true);
        _isBusy = false;
        if (!IsLoaded)
        {
            return;
        }

        if (problem is not null)
        {
            MessageBox.Show(this, problem, Title, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var name = _package.Info.Name;
        Close();
        _app.Announcer.Answer(_app.Extensions.Find(name) is null ? $"{name} installed" : $"{name} installed and loaded");
    }
}
