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

/// <summary>What Windows draws of a window: the title bar in the colors of the theme, and how much shows through it.</summary>
internal static partial class WindowFrame
{
    /// <summary>Keeps the frame of a window as the settings say, from before it is shown until it is closed.</summary>
    /// <param name="mayShowThrough">What is behind it can show. Not for dialogs, whose text is read once and has to be clear.</param>
    public static void Follow(Window window, bool mayShowThrough = false)
    {
        SeeThrough? glass = null;
        void Show()
        {
            if (new WindowInteropHelper(window).Handle is not 0 and var handle)
            {
                Paint(handle, TitleBarColors.Of(Theme.Preferences, Theme.Colors, Theme.IsContrast), Theme.IsContrast);
                glass?.Show(WindowOpacity.Of(Theme.Preferences, Theme.IsContrast));
            }
        }

        window.SourceInitialized += (_, _) =>
        {
            glass = mayShowThrough && HwndSource.FromHwnd(new WindowInteropHelper(window).Handle) is { } source ? new(source) : null;
            Show();
            Theme.Changed += Show;
        };

        // WPF has a say about the title bar too, in between.
        window.Loaded += (_, _) => Show();
        window.Closed += (_, _) => Theme.Changed -= Show;
    }

    private static void Paint(nint handle, TitleBarColors? colors, bool isContrast)
    {
        // What a Windows doesn't know it answers with an error, and leaves the title bar as it is.
        void Set(int attribute, uint value) => _ = Native.DwmSetWindowAttribute(handle, attribute, in value, sizeof(uint));
        static uint Of(Rgb color) => color.R | ((uint)color.G << 8) | ((uint)color.B << 16);
        if (colors is { } its)
        {
            Set(Native.DarkMode, its.IsDark ? 1u : 0);
            Set(Native.CaptionColor, Of(its.Back));
            Set(Native.TextColor, Of(its.Text));
            Set(Native.BorderColor, Of(its.Border));
            return;
        }

        Set(Native.DarkMode, !isContrast && Theme.Colors.IsDark ? 1u : 0);
        Set(Native.CaptionColor, Native.UsualColor);
        Set(Native.TextColor, Native.UsualColor);
        Set(Native.BorderColor, Native.UsualColor);
    }

    /// <summary>
    /// Lets Windows mix a whole window with what is behind it. AllowsTransparency would do it too, but
    /// then the window is drawn without the graphics card, and has no title bar.
    /// </summary>
    internal sealed class SeeThrough
    {
        private readonly HwndSource _source;
        private bool _isOn;

        public SeeThrough(HwndSource source)
        {
            _source = source;
            source.AddHook(OnMessage);
        }

        public void Show(int percent)
        {
            var isWanted = percent < 100;
            if (!isWanted && !_isOn)
            {
                return;
            }

            var handle = _source.Handle;
            var style = Native.GetWindowLong(handle, Native.ExtendedStyle);
            if (_isOn != isWanted)
            {
                _isOn = isWanted;
                _ = Native.SetWindowLong(handle, Native.ExtendedStyle, isWanted ? style | Native.Layered : style & ~Native.Layered);
            }

            if (isWanted)
            {
                _ = Native.SetLayeredWindowAttributes(handle, 0, (byte)Math.Round(percent * 2.55), Native.ByAlpha);
            }
            else
            {
                _ = Native.RedrawWindow(handle, 0, 0, Native.Everything);
            }
        }

        /// <summary>WPF takes this style away again whenever a style changes. This comes after it.</summary>
        private nint OnMessage(nint window, int message, nint which, nint styles, ref bool isHandled)
        {
            if (_isOn && message == Native.StyleChanging && (int)which == Native.ExtendedStyle)
            {
                // The new one is the second of two.
                Marshal.WriteInt32(styles, sizeof(int), Marshal.ReadInt32(styles, sizeof(int)) | Native.Layered);
                isHandled = true;
            }

            return 0;
        }
    }

    internal static partial class Native
    {
        public const int DarkMode = 20;
        public const int BorderColor = 34;
        public const int CaptionColor = 35;
        public const int TextColor = 36;
        public const uint UsualColor = 0xFFFFFFFF;
        public const int ExtendedStyle = -20;
        public const int Layered = 0x80000;
        public const int StyleChanging = 0x7C;
        public const uint ByAlpha = 2;

        /// <summary>Also the frame and what is inside.</summary>
        public const uint Everything = 0x1 | 0x4 | 0x80 | 0x400;

        [LibraryImport("dwmapi.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        public static partial int DwmSetWindowAttribute(nint window, int attribute, in uint value, int size);

        [LibraryImport("user32.dll", EntryPoint = "GetWindowLongW")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        public static partial int GetWindowLong(nint window, int which);

        [LibraryImport("user32.dll", EntryPoint = "SetWindowLongW")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        public static partial int SetWindowLong(nint window, int which, int value);

        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        public static partial bool SetLayeredWindowAttributes(nint window, uint key, byte alpha, uint flags);

        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        public static partial bool GetLayeredWindowAttributes(nint window, out uint key, out byte alpha, out uint flags);

        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        public static partial bool RedrawWindow(nint window, nint part, nint region, uint flags);
    }
}
