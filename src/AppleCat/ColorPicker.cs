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
using AppleCat.Core;

namespace AppleCat;

/// <summary>Windows' own dialog for a color.</summary>
internal static unsafe partial class ColorPicker
{
    // Colors of the user's own, kept while AppleCat runs.
    private static readonly uint[] _own = [.. Enumerable.Repeat(0xFFFFFFu, 16)];

    /// <summary>Asks for a color, starting with the one there is. Null when nothing was chosen.</summary>
    public static Rgb? Ask(IntPtr owner, Rgb now)
    {
        fixed (uint* own = _own)
        {
            var data = new Data { Size = (uint)sizeof(Data), Owner = owner, Color = (uint)(now.R | (now.G << 8) | (now.B << 16)), Own = own, Flags = 0x103 };
            return ChooseColor(ref data) == 0 ? null : new Rgb((byte)data.Color, (byte)(data.Color >> 8), (byte)(data.Color >> 16));
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Data
    {
        public uint Size;
        public IntPtr Owner;
        public IntPtr Instance;
        public uint Color;
        public uint* Own;
        public uint Flags;
        public IntPtr Extra;
        public IntPtr Hook;
        public IntPtr Template;
    }

    [LibraryImport("comdlg32.dll", EntryPoint = "ChooseColorW")]
    private static partial int ChooseColor(ref Data data);
}
