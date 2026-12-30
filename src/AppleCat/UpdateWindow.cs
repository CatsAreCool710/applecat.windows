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

using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using AppleCat.Core;

namespace AppleCat;

/// <summary>Tells what is new in a version of AppleCat, and gets and installs it if the user wants that.</summary>
internal sealed class UpdateWindow : Dialog
{
    private readonly ChatApp _app;
    private readonly Updater _updater;
    private readonly Release _release;
    private readonly Action<string> _install;
    private readonly Func<Task> _exit;
    private readonly ProgressBar _progress = new() { Height = 16, Margin = new Thickness(0, 8, 0, 0), Visibility = Visibility.Collapsed };
    private readonly Button _update;
    private readonly Button _later;
    private readonly CancellationToken _stop;

    /// <param name="install">Starts the installer once it is there.</param>
    /// <param name="exit">Ends AppleCat, which the installer waits for.</param>
    /// <param name="startsAgain">Whether the installer starts AppleCat again.</param>
    public UpdateWindow(Window? owner, ChatApp app, Updater updater, Release release, Action<string> install, Func<Task> exit, bool startsAgain = true)
        : base(owner, "Update AppleCat", canResize: true)
    {
        (_app, _updater, _release, _install, _exit) = (app, updater, release, install, exit);
        Size(720, 600);
        AutomationProperties.SetName(_progress, "Download");
        _update = MakeButton(startsAgain ? "_Update and restart" : "_Update and exit", Update, isDefault: true);
        _update.IsEnabled = Updater.CanInstall;
        var skip = MakeButton("_Skip this version", () =>
        {
            app.Announcer.Answer(updater.Skip(release));
            Close();
        });
        Button[] buttons = [_update, skip, MakeButton("Open _web page", () => Browse(release.Page)), _later = MakeButton("Later", Close, isCancel: true)];
        var about = $"You have {updater.Version}." + (release.IsDev ? " This is a development build, which may have bugs." : "")
            + (!Updater.CanInstall ? " This copy wasn't installed and isn't a portable one, so it can't update itself."
                : startsAgain ? "" : " AppleCat was started with a data folder of its own, so it exits to update and doesn't start again by itself. Start it with that folder again in a minute.");
        var page = PageView.For(this, $"AppleCat {release.Version} is available", HelpPage.OfMarkdown($"{about}\n\n{release.Notes}"), l => Browse(new Uri(l)), buttons);
        Fill(Stack(null, page, _progress), buttons);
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
        string? setup = null;

        // A button that is turned off would take focus with it.
        _later.Focus();
        _update.IsEnabled = false;
        _progress.Visibility = Visibility.Visible;
        _app.Announcer.Answer($"Downloading AppleCat {_release.Version}");
        try
        {
            setup = await _updater.GetAsync(_release, new Progress<int>(p => _progress.Value = p), stop);
            stop.ThrowIfCancellationRequested();

            // Asked before the installer runs, which waits for AppleCat to end.
            if (!ChatWindow.MayLeave(this, _app))
            {
                Updater.Discard(setup);
                Close();
                return;
            }

            // This window stays until the installer runs, to tell when it can't.
            _install(setup);
            Close();
            await _exit();
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            Updater.Discard(setup);

            // The window was closed.
            _app.Announcer.Answer("Update canceled");
        }
        catch (Exception e) when (Download.IsTrouble(e) || e is System.ComponentModel.Win32Exception)
        {
            Updater.Discard(setup);
            _progress.Visibility = Visibility.Collapsed;
            _update.IsEnabled = true;
            _update.Focus();
            MessageBox.Show(this, $"AppleCat couldn't be updated: {Download.WordsOf(e)}.", Title, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    /// <summary>Opens a page in the browser.</summary>
    internal static void Browse(Uri page)
    {
        using var _ = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(page.AbsoluteUri) { UseShellExecute = true });
    }
}
