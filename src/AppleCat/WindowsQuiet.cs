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
using System.Runtime.InteropServices.Marshalling;
using System.Windows.Threading;
using AppleCat.Core;
using Windows.UI.Notifications;
using WinRT;

namespace AppleCat;

/// <summary>Windows can ask for quiet independently of AppleCat's own Do not disturb.</summary>
internal sealed partial class WindowsQuiet : IDisposable
{
    internal const string NeedsIcon = "Keep running when closed needs an icon in the notification area";
    private static readonly NamedSetting<Preferences> Icon = Options.OfSystem("window", "tray_icon",
        "Shows an icon in the notification area. " + NeedsIcon, "on", "off");
    internal static readonly NamedSetting<Preferences> Sounds = Options.OfSystem("do_not_disturb", "dnd_system_sounds",
        "Mutes sounds during Do not disturb in Windows, presentations and full-screen programs", "on", "off");
    internal static readonly NamedSetting<Preferences> Speech = Options.OfSystem("do_not_disturb", "dnd_system_speech",
        "Mutes speech except answers during Do not disturb in Windows, presentations and full-screen programs", "off", "on");

    internal static readonly NamedSetting<Preferences> Tray = Icon with
    {
        Read = p => p.KeepsRunning ? "on" : Icon.Read(p),
        Write = (p, value) =>
        {
            if (!p.KeepsRunning)
            {
                return Icon.Write(p, value);
            }

            var check = new Preferences();
            return Icon.Write(check, value) ?? (Icon.Read(check) == "off" ? NeedsIcon : Icon.Write(p, "on"));
        },
    };

    internal static bool WantsIcon(Preferences p) => Icon.Read(p) == "on";

    internal static void Install(ChatApp app) => app.SystemSettings = [.. app.SystemSettings, Sounds, Speech, Tray];

    internal static void Apply(ChatApp app, int mode, int state)
    {
        // Priority only or alarms only, or a full-screen program or presentation.
        var quiet = mode is 1 or 2 || state is 2 or 3 or 4;
        app.Quiet.SystemMutesSounds = quiet && Sounds.Read(app.Preferences) == "on";
        app.Quiet.SystemMutesSpeech = quiet && Speech.Read(app.Preferences) == "on";
    }

    private readonly ChatApp _app;
    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
    private IMode? _mode;
    private long? _token;
    private int _current;
    private bool _ended;

    internal WindowsQuiet(ChatApp app)
    {
        _app = app;
        if (Windows.Foundation.Metadata.ApiInformation.IsPropertyPresent("Windows.UI.Notifications.ToastNotificationManagerForUser", "NotificationMode"))
        {
            try
            {
                _mode = ToastNotificationManager.GetDefault().As<IMode>();
                _token = Listen(_mode);
            }
            catch (Exception e) when (Unavailable(e))
            {
                ErrorLog.Write(e);
            }
        }

        app.PreferencesChanged += Check;
        Changed();
    }

    private static bool Unavailable(Exception e) => e is COMException or InvalidCastException or InvalidOperationException or UnauthorizedAccessException or NotSupportedException;

    private unsafe long Listen(IMode mode)
    {
        var handler = ComInterfaceMarshaller<IChanged>.ConvertToUnmanaged(new Handler(() => _dispatcher.BeginInvoke(Changed)));
        try
        {
            mode.AddChanged((nint)handler, out var token);
            return token;
        }
        finally
        {
            ComInterfaceMarshaller<IChanged>.Free(handler);
        }
    }

    private void Changed()
    {
        if (!_ended)
        {
            ReadMode();
            Check();
        }
    }

    private void ReadMode()
    {
        try
        {
            _mode?.GetMode(out _current);
        }
        catch (Exception e) when (Unavailable(e))
        {
            _current = 0;
        }
    }

    /// <summary>There is no event for a presentation. Ask when the other notifications are checked.</summary>
    internal void Check()
    {
        if (_mode is not null && _token is null)
        {
            ReadMode();
        }

        Apply(_app, _current, SHQueryUserNotificationState(out var state) == 0 ? StateFor(state, IsInFront()) : 0);
    }

    /// <summary>A full-screen window that asks for quiet can be AppleCat's own, which wants to be heard.</summary>
    internal static int StateFor(int state, bool isOurs) => isOurs && state is (2 or 3) ? 0 : state;

    private static bool IsInFront()
    {
        _ = GetWindowThreadProcessId(GetForegroundWindow(), out var program);
        return program == Environment.ProcessId;
    }

    public void Dispose()
    {
        _ended = true;
        _app.PreferencesChanged -= Check;
        if (_token is { } token)
        {
            try
            {
                _mode?.RemoveChanged(token);
            }
            catch (Exception e) when (Unavailable(e))
            {
                ErrorLog.Write(e);
            }
        }

        _mode = null;
    }

    [LibraryImport("shell32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int SHQueryUserNotificationState(out int state);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint GetForegroundWindow();

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial uint GetWindowThreadProcessId(nint window, out int program);

    // Contract 15 added IToastNotificationManagerForUser3. The Windows 10 reference
    // assembly we build with has the manager but not this interface.
    [ComImport, Guid("3efcb176-6cc1-56dc-973b-251f7aacb1c5"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMode
    {
        void GetIids(out uint count, out nint ids);
        void GetRuntimeClassName(out nint name);
        void GetTrustLevel(out int level);
        void GetMode(out int mode);
        void AddChanged(nint handler, out long token);
        void RemoveChanged(long token);
    }

    // TypedEventHandler<ToastNotificationManagerForUser, object>.
    [GeneratedComInterface, Guid("821bdf6b-029a-5299-93f3-3077b2ee5e33")]
    internal partial interface IChanged
    {
        void Invoke(nint sender, nint args);
    }

    [GeneratedComClass]
    internal sealed partial class Handler(Action changed) : IChanged
    {
        public void Invoke(nint sender, nint args) => changed();
    }
}
