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

using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using AppleCat.Core;

namespace AppleCat;

/// <summary>Tells what is new in a version of AppleCat, and gets and installs it if the user wants that.</summary>
internal sealed partial class UpdateWindow : Dialog
{
    private readonly ChatApp _app;
    private readonly Updater _updater;
    private readonly Release _release;
    private readonly Func<string, Task> _install;
    private readonly ProgressBar _progress = new() { Height = 16, Margin = new Thickness(0, 0, 0, 8), Visibility = Visibility.Collapsed };
    private readonly Button _update;
    private readonly CancellationToken _stop;

    /// <param name="install">Is given the installer once it is there, and ends AppleCat.</param>
    public UpdateWindow(Window? owner, ChatApp app, Updater updater, Release release, Func<string, Task> install)
        : base(owner, "Update AppleCat")
    {
        (_app, _updater, _release, _install) = (app, updater, release, install);
        var form = new Form();
        var note = form.AddNote($"AppleCat {release.Version} is available{(release.IsDev ? ", a development build that may have bugs" : "")}. You have {updater.Version}."
            + (Updater.CanInstall ? "" : "\n\nThis copy wasn't installed and isn't a portable one, so it can't update itself.")
            + $"\n\n{Plain(release.Notes)}".TrimEnd());
        note.MaxLines = 20;
        note.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        AutomationProperties.SetName(note, "What is new");
        AutomationProperties.SetName(_progress, "Download");
        form.Children.Add(_progress);
        _update = MakeButton("_Update and restart", Update, isDefault: true);
        _update.IsEnabled = Updater.CanInstall;
        var skip = MakeButton("_Skip this version", () =>
        {
            app.Settings.SkippedVersion = release.Version;
            app.SaveSoon();
            app.Announcer.Answer($"You won't be told of {release.Version} again. Check for updates still has it");
            Close();
        });
        Fill(form, _update, MakeButton("Show with _headings", () => HelpWindow.Show(this, $"What's new in AppleCat {release.Version}", HelpPage.OfMarkdown(release.Notes), l => Browse(new Uri(l)))),
            skip, MakeButton("Open _web page", () => Browse(release.Page)), MakeButton("Later", Close, isCancel: true));
        Loaded += (_, _) => note.Focus();
        var source = new CancellationTokenSource();
        _stop = source.Token;
        Closed += (_, _) =>
        {
            source.Cancel();
            source.Dispose();
        };
    }

    private async void Update()
    {
        var stop = _stop;
        _update.IsEnabled = false;
        _progress.Visibility = Visibility.Visible;
        _app.Announcer.Answer($"Downloading AppleCat {_release.Version}");
        try
        {
            var setup = await _updater.GetAsync(_release, new Progress<int>(p => _progress.Value = p), stop);
            stop.ThrowIfCancellationRequested();
            Close();
            await _install(setup);
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            // The window was closed.
            _app.Announcer.Answer("Update canceled");
        }
        catch (Exception e) when (Download.IsTrouble(e) || e is System.ComponentModel.Win32Exception)
        {
            _progress.Visibility = Visibility.Collapsed;
            _update.IsEnabled = true;
            MessageBox.Show(this, $"AppleCat couldn't be updated: {Download.WordsOf(e)}.", Title, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    /// <summary>Opens a page in the browser.</summary>
    internal static void Browse(Uri page)
    {
        using var _ = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(page.AbsoluteUri) { UseShellExecute = true });
    }

    /// <summary>Release notes without the signs of Markdown, which would only be in the way when read.</summary>
    internal static string Plain(string notes)
    {
        var text = Links().Replace(notes.ReplaceLineEndings("\n"), "$1");
        text = Headings().Replace(text, "");
        return Signs().Replace(text, "").Trim();
    }

    [GeneratedRegex(@"\[([^\[\]]*)\]\([^()\s]*\)")]
    private static partial Regex Links();

    [GeneratedRegex("^#+ +", RegexOptions.Multiline)]
    private static partial Regex Headings();

    [GeneratedRegex(@"\*\*|`")]
    private static partial Regex Signs();
}
