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
using System.Windows.Controls;
using AppleCat.Core;

namespace AppleCat;

/// <summary>What goes into a backup.</summary>
internal sealed class BackupWindow : Dialog
{
    private readonly CheckBox _history;
    private readonly PasswordBox _password;
    private readonly PasswordBox _again;

    public BackupWindow(Window? owner)
        : base(owner, "Back up")
    {
        var form = new Form();
        form.AddNote("Settings and scripts are always in the backup.");
        _history = form.AddCheck("_History (not encrypted)", true);
        form.AddNote("Saved passwords and encryption keys are only in it when you type a password for the backup. You need that password to restore them.");
        _password = form.AddPassword("_Password for the backup (blank to leave saved passwords out)", null);
        _again = form.AddPassword("Password _again", null);
        Fill(form, MakeButton("_Save backup…", Accept, isDefault: true), MakeButton("Cancel", () => { }, isCancel: true));
        Loaded += (_, _) => _history.Focus();
    }

    public bool HasHistory => _history.IsChecked == true;

    public string Password => _password.Password;

    private void Accept()
    {
        if (_password.Password != _again.Password)
        {
            Refuse("The two passwords are not the same.", _again);
            return;
        }

        DialogResult = true;
    }
}

/// <summary>Asks whether to use a backup, and for its password.</summary>
internal sealed class RestoreWindow : Dialog
{
    private readonly PasswordBox? _password;

    public RestoreWindow(Window? owner, BackupContents contents)
        : base(owner, "Restore")
    {
        var what = "settings" + (contents.HasScripts ? ", scripts" : "") + (contents.HasHistory ? ", history" : "");
        var form = new Form();
        var note = form.AddNote($"This replaces: {what}. AppleCat restarts to do it. What you have now is kept in the folder {Backup.Replaced}, beside your settings, until the next time you restore.");
        if (contents.HasPasswords)
        {
            _password = form.AddPassword("_Password of the backup (blank to leave saved passwords as they are)", null);
        }
        else
        {
            form.AddNote("There are no saved passwords in this backup.");
        }

        Fill(form, MakeButton("_Restore and restart", () => DialogResult = true, isDefault: true), MakeButton("Cancel", () => { }, isCancel: true));
        Loaded += (_, _) => note.Focus();
    }

    public string Password => _password?.Password ?? "";
}
