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

using System.Security.Cryptography;
using AppleCat.Core;

namespace AppleCat;

/// <summary>
/// Windows encrypts the saved passwords for this user on this computer. The user of a portable copy
/// can have them work wherever its folder goes, and then Windows has to do with their key at most.
/// </summary>
internal static class WindowsSecrets
{
    public static MovableSecrets Open(string folder) => Open(folder, Portable.IsPortable);

    internal static MovableSecrets Open(string folder, bool hasChoice) => new(folder, new("windows", "With Windows, for you on this computer", [new WindowsKeyPlace()])
    {
        OneByOne = static f => new WindowsSecretStore(f),
        WhyUnreachable = static _ => "Windows didn't give the key to them",
        HasChoice = hasChoice,
        // A portable copy is there to be carried around, and Windows opens a key only on this computer.
        Usual = hasChoice ? PasswordStorage.Folder : PasswordStorage.System,
    });

    private sealed class WindowsKeyPlace : IKeyPlace
    {
        private static readonly byte[] _about = "applecat-key"u8.ToArray();

        public string Name => "windows";

        public string? Keep(byte[] key)
        {
            try
            {
                return Convert.ToBase64String(ProtectedData.Protect(key, _about, DataProtectionScope.CurrentUser));
            }
            catch (CryptographicException e)
            {
                ErrorLog.Write(e);
                return null;
            }
        }

        public byte[]? Find(string where)
        {
            try
            {
                return ProtectedData.Unprotect(Convert.FromBase64String(where), _about, DataProtectionScope.CurrentUser);
            }
            catch (Exception e) when (e is CryptographicException or FormatException)
            {
                ErrorLog.Write($"The key to the saved passwords couldn't be read: {e.Message}");
                return null;
            }
        }

        /// <summary>Windows is always there, so a key that it can't read is from another user or computer.</summary>
        public bool Lacks(string where) => Find(where) is null;
    }
}

/// <summary>Keeps passwords in a file that only this Windows user, on this computer, can read.</summary>
internal sealed class WindowsSecretStore(string folder) : SecretFile(folder)
{
    protected override byte[] Protect(byte[] secret, byte[] name) => ProtectedData.Protect(secret, name, DataProtectionScope.CurrentUser);

    protected override byte[] Unprotect(byte[] secret, byte[] name) => ProtectedData.Unprotect(secret, name, DataProtectionScope.CurrentUser);
}
