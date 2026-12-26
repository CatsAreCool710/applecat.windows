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
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using AppleCat.Core;

namespace AppleCat;

/// <summary>
/// Speaks through the screen reader that is running, in speech and braille. Tolk reaches NVDA,
/// JAWS and others whatever program is in front. Narrator, which it doesn't know, gets
/// Windows' own notifications.
/// </summary>
internal sealed partial class Speech : ISpeaker, IDisposable
{
    private readonly bool _hasTolk;

    public Speech()
    {
        try
        {
            // No second voice over the user's own: without a screen reader there is no speech.
            Tolk_TrySAPI(false);
            Tolk_Load();
            _hasTolk = true;
        }
        catch (Exception e) when (e is DllNotFoundException or BadImageFormatException or EntryPointNotFoundException)
        {
            Log.Write(e);
        }
    }

    /// <summary>The window that notifications come from.</summary>
    public UIElement? Source { get; set; }

    public void Say(string text, bool interrupts)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        // Asked each time: a screen reader can start or change while we run.
        if (_hasTolk && Tolk_DetectScreenReader() != 0 && Tolk_Output(text, interrupts))
        {
            return;
        }

        if (Source is { } source && AutomationPeer.ListenerExists(AutomationEvents.Notification))
        {
            UIElementAutomationPeer.CreatePeerForElement(source)?.RaiseNotificationEvent(
                interrupts ? AutomationNotificationKind.ActionCompleted : AutomationNotificationKind.Other,
                interrupts ? AutomationNotificationProcessing.ImportantMostRecent : AutomationNotificationProcessing.All,
                text,
                "AppleCat");
        }
    }

    public void Dispose()
    {
        if (_hasTolk)
        {
            Tolk_Unload();
        }
    }

    [LibraryImport("Tolk.dll")]
    [UnmanagedCallConv(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvCdecl)])]
    private static partial void Tolk_Load();

    [LibraryImport("Tolk.dll")]
    [UnmanagedCallConv(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvCdecl)])]
    private static partial void Tolk_Unload();

    [LibraryImport("Tolk.dll")]
    [UnmanagedCallConv(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvCdecl)])]
    private static partial void Tolk_TrySAPI([MarshalAs(UnmanagedType.I1)] bool isAllowed);

    [LibraryImport("Tolk.dll")]
    [UnmanagedCallConv(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvCdecl)])]
    private static partial nint Tolk_DetectScreenReader();

    [LibraryImport("Tolk.dll", StringMarshalling = StringMarshalling.Utf16)]
    [UnmanagedCallConv(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvCdecl)])]
    [return: MarshalAs(UnmanagedType.I1)]
    private static partial bool Tolk_Output(string text, [MarshalAs(UnmanagedType.I1)] bool interrupts);
}
