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

/// <summary>Keeps passwords in a file that only this Windows user, on this computer, can read.</summary>
internal sealed class WindowsSecretStore(string folder) : SecretFile(folder)
{
    protected override byte[] Protect(byte[] secret, byte[] name) => ProtectedData.Protect(secret, name, DataProtectionScope.CurrentUser);

    protected override byte[] Unprotect(byte[] secret, byte[] name) => ProtectedData.Unprotect(secret, name, DataProtectionScope.CurrentUser);
}
