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
using System.Windows;
using System.Windows.Interop;
using AppleCat.Core;

namespace AppleCat;

/// <summary>
/// Where windows are, in the pixels of the screens. WPF's own numbers depend on the scale of the
/// screen that a window is on, so with several screens they put it somewhere else.
/// </summary>
internal static partial class Placement
{
    /// <summary>
    /// Puts a window that isn't shown yet where it was. Windows itself moves it onto a screen
    /// when the one it was on is gone.
    /// </summary>
    public static void Put(Window window, WindowPlace place)
    {
        if (!double.IsFinite(place.Left) || !double.IsFinite(place.Top) || !(place.Width >= 200) || !(place.Height >= 150))
        {
            return;
        }

        var handle = new WindowInteropHelper(window).Handle;
        var data = new Data
        {
            Size = Marshal.SizeOf<Data>(),
            Normal = new Edges { Left = Whole(place.Left), Top = Whole(place.Top), Right = Whole(place.Left + place.Width), Bottom = Whole(place.Top + place.Height) },
        };

        // The first may take it to a screen with another scale, and then its size is changed to
        // fit that. The second, when it is there, leaves the size as it is.
        SetWindowPlacement(handle, in data);
        SetWindowPlacement(handle, in data);
    }

    /// <summary>Notes where a window is, or would be if it weren't maximized or minimized.</summary>
    public static void Keep(Window window, WindowPlace place)
    {
        var data = new Data { Size = Marshal.SizeOf<Data>() };
        if (new WindowInteropHelper(window).Handle is not 0 and var handle && GetWindowPlacement(handle, ref data) && data.Normal.Right > data.Normal.Left)
        {
            (place.Left, place.Top) = (data.Normal.Left, data.Normal.Top);
            (place.Width, place.Height) = (data.Normal.Right - data.Normal.Left, data.Normal.Bottom - data.Normal.Top);
        }
    }

    /// <summary>The room for windows on the screen that a window is on, in its own units.</summary>
    public static Size RoomAt(Window? window)
    {
        var data = new ScreenData { Size = Marshal.SizeOf<ScreenData>() };
        if (window is null || new WindowInteropHelper(window).Handle is not (not 0 and var handle) || !GetMonitorInfo(MonitorFromWindow(handle, 2), ref data))
        {
            return SystemParameters.WorkArea.Size;
        }

        var dpi = System.Windows.Media.VisualTreeHelper.GetDpi(window);
        return new((data.Work.Right - data.Work.Left) / dpi.DpiScaleX, (data.Work.Bottom - data.Work.Top) / dpi.DpiScaleY);
    }

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint MonitorFromWindow(nint window, uint otherwise);

    [LibraryImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial bool GetMonitorInfo(nint monitor, ref ScreenData data);

    /// <summary>MONITORINFO.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct ScreenData
    {
        public int Size;
        public Edges Whole;
        public Edges Work;
        public int Flags;
    }

    private static int Whole(double value) => (int)Math.Clamp(value, -100_000, 100_000);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial bool SetWindowPlacement(nint window, in Data placement);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial bool GetWindowPlacement(nint window, ref Data placement);

    /// <summary>WINDOWPLACEMENT. Zero as the command leaves a window hidden.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct Data
    {
        public int Size;
        public int Flags;
        public int Command;
        public int MinimizedX;
        public int MinimizedY;
        public int MaximizedX;
        public int MaximizedY;
        public Edges Normal;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Edges
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }
}
