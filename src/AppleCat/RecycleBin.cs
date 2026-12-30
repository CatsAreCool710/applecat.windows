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

namespace AppleCat;

/// <summary>Where Windows keeps deleted files for a while.</summary>
internal static unsafe partial class RecycleBin
{
    public const string Name = "the Recycle Bin";

    /// <summary>
    /// Puts a file there. On a drive that has none, such as a USB stick, it is left alone, as Windows would delete it for good
    /// without a word. When the bin is turned off for the drive, the file is gone, and the answer is false too.
    /// </summary>
    public static bool Take(string file)
    {
        try
        {
            var path = Path.GetFullPath(file);
            if (!File.Exists(path) || new DriveInfo(path).DriveType != DriveType.Fixed)
            {
                return false;
            }

            var before = CountOn(path);

            // A list of names that ends with an empty one.
            fixed (char* names = path + "\0")
            {
                // Can be undone, and shows and asks nothing.
                var work = new Work { What = 3, From = names, Flags = 0x40 | 0x10 | 0x4 | 0x400 };
                return SHFileOperation(&work) == 0 && work.IsAborted == 0 && !File.Exists(path) && CountOn(path) > before;
            }
        }
        catch (Exception e) when (e is ArgumentException or IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static long CountOn(string path)
    {
        var held = new Held { Size = (uint)sizeof(Held) };
        return SHQueryRecycleBin(Path.GetPathRoot(path), &held) == 0 ? held.Files : 0;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Held
    {
        public uint Size;
        public long Bytes;
        public long Files;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Work
    {
        public nint Window;
        public uint What;
        public char* From;
        public char* To;
        public ushort Flags;
        public int IsAborted;
        public nint Names;
        public char* Title;
    }

    [LibraryImport("shell32.dll", EntryPoint = "SHFileOperationW")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int SHFileOperation(Work* work);

    [LibraryImport("shell32.dll", EntryPoint = "SHQueryRecycleBinW", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int SHQueryRecycleBin(string? drive, Held* held);
}
