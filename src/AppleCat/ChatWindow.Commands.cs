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

using System.ComponentModel;
using System.IO;
using System.Windows.Threading;
using AppleCat.Core;

namespace AppleCat;

/// <summary>What commands have the window do, where the menus open a dialog for it.</summary>
internal sealed partial class ChatWindow
{
    async Task<ClientAnswer> IClientActions.RestoreBackupAsync(string path, string password)
    {
        if (!MayLeave(this, _app))
        {
            return new(false, StaysOpen);
        }

        await PrepareRestoreAsync(path, password);
        ExitSoon();
        return new(true, "The backup is ready. AppleCat restarts to use it");
    }

    async Task<ClientAnswer> IClientActions.CopyPortableAsync(string folder, bool hasData, PasswordStorage? passwords)
    {
        if (await Portable.WhyNotAsync(Portable.ProgramFolder, _folder, folder) is { } problem)
        {
            return new(false, problem);
        }

        try
        {
            var password = "";
            if (passwords == PasswordStorage.Password)
            {
                if (await ChatApp.AskNewPasswordAsync(this) is not { } typed)
                {
                    return new(false, "No copy made");
                }

                password = typed;
            }

            return new(true, await CopyToAsync(folder, hasData, passwords, password));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            ErrorLog.Write(e);
            return new(false, "The copy couldn't be finished: " + e.Message);
        }
    }

    async Task<ClientAnswer> IClientActions.UpdateAsync()
    {
        if (!Updater.CanInstall)
        {
            return new(false, "This copy wasn't installed and isn't a portable one, so it can't update itself");
        }

        var updater = Main._updater!;
        if (await updater.CheckAsync() is { } problem)
        {
            return new(false, problem);
        }

        if (updater.Found is not { } found)
        {
            return new(true, updater.NoneNewer);
        }

        Announce($"Downloading AppleCat {found.Version}");
        string? setup = null;
        try
        {
            setup = await updater.GetAsync(found, new Progress<int>(), CancellationToken.None);
            if (!MayLeave(this, _app))
            {
                Updater.Discard(setup);
                return new(false, StaysOpen);
            }

            Install(setup);
        }
        catch (Exception e) when (Download.IsTrouble(e) || e is Win32Exception)
        {
            Updater.Discard(setup);
            return new(false, $"AppleCat couldn't be updated: {Download.WordsOf(e)}");
        }

        ExitSoon();
        return new(true, StartsAgain ? $"AppleCat restarts to update to {found.Version}"
            : $"AppleCat exits to update to {found.Version}. Start it again with your data folder in a minute");
    }

    async Task<ClientAnswer> IClientActions.SkipUpdateAsync()
    {
        var updater = Main._updater!;
        return updater.Found is null && await updater.CheckAsync() is { } problem ? new(false, problem)
            : new(true, updater.Found is { } found ? updater.Skip(found) : updater.NoneNewer);
    }

    bool IClientActions.ShowInFolder(string path) => Folders.Show(path) is null;

    private const string StaysOpen = "AppleCat stays open";

    /// <summary>Exits once the command that wants it has answered.</summary>
    private void ExitSoon() => Dispatcher.BeginInvoke(DispatcherPriority.Background, () => _ = Main.LeaveOnceAsync());

    private async Task PrepareRestoreAsync(string path, string password)
    {
        await PrepareBackupAsync(_app, _folder, path, password);
        Program.StartsAgain = true;
    }

    internal static Task PrepareBackupAsync(ChatApp app, string folder, string path, string password) =>
        Backup.PrepareAsync(path, folder, password, f => app.Secrets is MovableSecrets own ? own.OpenNext(f) : WindowsSecrets.Open(f), app.Settings.AgreedLimits);

    private TaskCompletionSource? _copying;

    internal Task CopyFinished => Main._copying?.Task ?? Task.CompletedTask;

    internal async Task WhileCopyingAsync(Func<Task> make)
    {
        if (Main._isExiting)
        {
            throw new IOException("AppleCat is closing");
        }

        if (Main._copying is not null)
        {
            throw new IOException("A portable copy is being made already");
        }

        var done = Main._copying = new(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            await make();
        }
        finally
        {
            Main._copying = null;
            done.SetResult();
        }
    }

    internal static async Task<string?> SaveBeforeCopyAsync(ChatApp app) =>
        await app.SaveNowAsync() is { } problem ? "Settings couldn't be saved: " + problem : null;

    /// <summary>Makes a portable copy, and gives what to say about it.</summary>
    /// <param name="passwords">Where the copy has the key to its saved passwords, or null for the same as here.</param>
    private async Task<string> CopyToAsync(string folder, bool hasData, PasswordStorage? passwords = null, string password = "")
    {
        var isForAnyone = false;
        await WhileCopyingAsync(async () =>
        {
            if (hasData && await SaveBeforeCopyAsync(_app) is { } problem)
            {
                throw new IOException(problem);
            }

            if (Main._isExiting)
            {
                throw new IOException("AppleCat is closing");
            }

            await Portable.MakeAsync(Portable.ProgramFolder, folder, hasData ? _folder : null, _folder, _app.History, copied: data =>
            {
                if (passwords is { } place && _app.Secrets is MovableSecrets own && own.ChangeCopy(data, place, password) is { } wrong)
                {
                    throw new IOException(wrong);
                }

                isForAnyone = passwords == PasswordStorage.Folder && _app.Secrets.Names.Count > 0;
            });
        });

        return "Portable copy created in " + folder + (isForAnyone ? ". Anyone who has it can use your saved passwords" : "") + (await Task.Run(() => Portable.HasRuntime) ? "" : ". It needs .NET 11 on the computer it runs on");
    }
}
