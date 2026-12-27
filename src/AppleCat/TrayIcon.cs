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
using System.Windows.Interop;

namespace AppleCat;

/// <summary>AppleCat's icon in the notification area, with a menu. Windows' own functions, since WPF has none for it.</summary>
internal sealed unsafe partial class TrayIcon : IDisposable
{
    private const int Callback = 0x8001;
    private const uint Add = 0, Modify = 1, Remove = 2, TakeFocus = 3, UseVersion = 4;

    private readonly string _name;
    private readonly (string Title, Action Run)[] _menu;
    private readonly HwndSource _window;
    private readonly uint _taskbarCreated = RegisterWindowMessage("TaskbarCreated");
    private bool _isVisible;

    /// <param name="menu">What the menu has. A click or Enter on the icon does the first.</param>
    public TrayIcon(string name, params (string Title, Action Run)[] menu)
    {
        (_name, _menu) = (name, menu);

        // Never shown, but a real window: only those are told when the taskbar starts anew.
        _window = new HwndSource(new HwndSourceParameters(name) { WindowStyle = 0, Width = 0, Height = 0 });
        _window.AddHook(OnMessage);
    }

    /// <summary>The text shown last was chosen.</summary>
    public event Action? TextChosen;

    public bool IsVisible
    {
        get => _isVisible;
        set
        {
            if (value != _isVisible)
            {
                _isVisible = value;
                Send(value ? Add : Remove);
            }
        }
    }

    /// <summary>A notification of the old kind.</summary>
    public void ShowText(string title, string text) => Send(Modify, title, text);

    public void Dispose()
    {
        IsVisible = false;
        _window.Dispose();
    }

    private void Send(uint what, string title = "", string text = "")
    {
        var data = new Data { Size = (uint)sizeof(Data), Window = _window.Handle, Id = 1 };
        if (what is Add or Modify)
        {
            // From the program's own file, in the size that the notification area has.
            data.Flags = 0x87;
            data.Callback = Callback;
            data.Icon = LoadImage(GetModuleHandle(null), 32512, 1, GetSystemMetrics(49), GetSystemMetrics(50), 0x8000);
            Put(_name, data.Tip, 128);
            if (text.Length > 0)
            {
                data.Flags |= 0x10;
                Put(title, data.Title, 64);
                Put(text, data.Text, 256);
            }
        }

        _ = NotifyIcon(what, ref data);
        if (what == Add)
        {
            data.Version = 4;
            _ = NotifyIcon(UseVersion, ref data);
        }
    }

    private static void Put(string text, char* to, int size)
    {
        var length = Math.Min(text.Length, size - 1);
        text.AsSpan(0, length).CopyTo(new Span<char>(to, size));
        to[length] = '\0';
    }

    private IntPtr OnMessage(IntPtr window, int message, IntPtr first, IntPtr second, ref bool isHandled)
    {
        if (message == (int)_taskbarCreated && _isVisible)
        {
            Send(Add);
        }
        else if (message == Callback)
        {
            isHandled = true;
            switch ((int)(second & 0xFFFF))
            {
                case 0x400 or 0x401:
                    // A click, or Enter or Space.
                    _menu[0].Run();
                    break;
                case 0x7B:
                    ShowMenu((short)(first & 0xFFFF), (short)((first >> 16) & 0xFFFF));
                    break;
                case 0x405:
                    TextChosen?.Invoke();
                    break;
            }
        }

        return IntPtr.Zero;
    }

    private void ShowMenu(int x, int y)
    {
        var menu = CreatePopupMenu();
        for (var i = 0; i < _menu.Length; i++)
        {
            _ = AppendMenu(menu, 0, i + 1, _menu[i].Title);
        }

        // Without this, the menu wouldn't close when the user goes elsewhere.
        _ = SetForegroundWindow(_window.Handle);
        var chosen = TrackPopupMenu(menu, 0x182, x, y, _window.Handle, IntPtr.Zero);
        _ = DestroyMenu(menu);
        if (chosen > 0)
        {
            _menu[chosen - 1].Run();
        }
        else if (_isVisible)
        {
            Send(TakeFocus);
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct Data
    {
        public uint Size;
        public IntPtr Window;
        public uint Id;
        public uint Flags;
        public uint Callback;
        public IntPtr Icon;
        public fixed char Tip[128];
        public uint State;
        public uint StateMask;
        public fixed char Text[256];
        public uint Version;
        public fixed char Title[64];
        public uint InfoFlags;
        public Guid Item;
        public IntPtr BalloonIcon;
    }

    [LibraryImport("shell32.dll", EntryPoint = "Shell_NotifyIconW")]
    private static partial int NotifyIcon(uint what, ref Data data);

    [LibraryImport("user32.dll", EntryPoint = "RegisterWindowMessageW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint RegisterWindowMessage(string name);

    [LibraryImport("user32.dll", EntryPoint = "LoadImageW")]
    private static partial IntPtr LoadImage(IntPtr module, IntPtr name, uint kind, int width, int height, uint flags);

    [LibraryImport("kernel32.dll", EntryPoint = "GetModuleHandleW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial IntPtr GetModuleHandle(string? name);

    [LibraryImport("user32.dll")]
    private static partial int GetSystemMetrics(int which);

    [LibraryImport("user32.dll")]
    private static partial IntPtr CreatePopupMenu();

    [LibraryImport("user32.dll", EntryPoint = "AppendMenuW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int AppendMenu(IntPtr menu, uint flags, IntPtr id, string text);

    [LibraryImport("user32.dll", EntryPoint = "TrackPopupMenuEx")]
    private static partial int TrackPopupMenu(IntPtr menu, uint flags, int x, int y, IntPtr window, IntPtr options);

    [LibraryImport("user32.dll")]
    private static partial int DestroyMenu(IntPtr menu);

    [LibraryImport("user32.dll")]
    private static partial int SetForegroundWindow(IntPtr window);
}
