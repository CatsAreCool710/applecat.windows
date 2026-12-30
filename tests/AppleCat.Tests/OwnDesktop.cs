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

using System.Runtime.InteropServices;

namespace AppleCat.Tests;

/// <summary>
/// A desktop that nobody sees, for the windows of the tests. On the one in use they send thousands of
/// events in a second to a screen reader, which then no longer follows the keyboard in other programs.
/// </summary>
internal static class OwnDesktop
{
    private const uint AllRights = 0x10000000;

    private delegate uint Start(nint nothing);

    private static Start? _start;

    /// <summary>
    /// Runs something on a new thread for windows, with the desktop as its own. Only a thread without
    /// windows can go to another desktop, and those of .NET get one with COM before anything runs on them.
    /// </summary>
    /// <param name="run">Is told whether it has that desktop. Where it can't, the tests run as they would otherwise.</param>
    public static void Run(Action<bool> run)
    {
        _start = _ =>
        {
            // It is gone when the program ends, which closes the handle.
            var desktop = CreateDesktop($"AppleCat.Tests.{Environment.ProcessId}", 0, 0, 0, AllRights, 0);
            var isThere = desktop != 0 && SetThreadDesktop(desktop);
            Marshal.ThrowExceptionForHR(OleInitialize(0));

            // A key that is down right now would stay down here, where nobody lets go of it.
            isThere = isThere && SetKeyboardState(new byte[256]);
            run(isThere);
            return 0;
        };
        var thread = CreateThread(0, 0, _start, 0, 0, out var _);
        if (thread == 0)
        {
            throw new System.ComponentModel.Win32Exception();
        }

        CloseHandle(thread);
    }

    [DllImport("user32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetKeyboardState(byte[] keys);

    [DllImport("ole32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int OleInitialize(nint nothing);

    [DllImport("kernel32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern nint CreateThread(nint security, nint stack, Start start, nint nothing, uint flags, out uint id);

    [DllImport("kernel32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(nint handle);

    [DllImport("user32.dll", EntryPoint = "CreateDesktopW", CharSet = CharSet.Unicode, SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern nint CreateDesktop(string name, nint device, nint mode, uint flags, uint access, nint security);

    [DllImport("user32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetThreadDesktop(nint desktop);
}
