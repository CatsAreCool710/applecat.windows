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

using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using AppleCat.Core;

namespace AppleCat;

/// <summary>
/// Speaks through the screen reader that is running, in speech and braille. Tolk reaches NVDA,
/// JAWS and others whatever program is in front. Narrator, which it doesn't know, gets
/// Windows' own notifications. Windows' own voice speaks only if the user turned that on, and
/// only while there is no screen reader.
/// </summary>
internal sealed partial class Speech : ISpeaker, IDisposable
{
    private readonly bool _hasTolk;
    private WindowsVoice? _voice;
    private bool _hasNarrator;
    private long? _lookedAt;

    public Speech()
    {
        try
        {
            Tolk_TrySAPI(false);
            Tolk_Load();
            _hasTolk = true;
        }
        catch (Exception e) when (e is DllNotFoundException or BadImageFormatException or EntryPointNotFoundException)
        {
            ErrorLog.Write(e);
        }
    }

    /// <summary>The window that notifications come from.</summary>
    public UIElement? Source { get; set; }

    public bool IsHeard => HasTolkReader || (IsNarratorRunning() ? AutomationPeer.ListenerExists(AutomationEvents.Notification) : _voice is not null);

    private bool HasTolkReader => _hasTolk && Tolk_DetectScreenReader() != 0;

    /// <summary>Lets Windows' own voice speak while no screen reader is running, if the user wants that.</summary>
    public void UseWindowsVoice(Preferences preferences)
    {
        if (!preferences.UsesWindowsVoice)
        {
            _voice?.Silence();
            _voice?.Dispose();
            _voice = null;
            return;
        }

        _voice ??= WindowsVoice.Make();
        _voice?.Use(preferences.Voice, preferences.VoiceSpeed, preferences.VoiceVolume, preferences.VoicePitch);
    }

    public void Say(string text, bool interrupts)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        // Asked each time: a screen reader can start or change while we run.
        if ((HasTolkReader && Tolk_Output(text, interrupts)) || (_voice is not null && !HasTolkReader && !IsNarratorRunning() && _voice.Say(text, interrupts)))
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

    public void Silence()
    {
        if (_hasTolk)
        {
            Tolk_Silence();
        }

        _voice?.Silence();
    }

    private bool IsNarratorRunning()
    {
        // Looking through all programs takes a moment, too long for each of many lines.
        if (_lookedAt is null || Stopwatch.GetElapsedTime(_lookedAt.Value) > TimeSpan.FromSeconds(3))
        {
            var found = Process.GetProcessesByName("Narrator");
            _hasNarrator = found.Length > 0;
            _lookedAt = Stopwatch.GetTimestamp();
            Array.ForEach(found, p => p.Dispose());
        }

        return _hasNarrator;
    }

    public void Dispose()
    {
        _voice?.Dispose();
        if (_hasTolk)
        {
            Tolk_Unload();
        }
    }

    [LibraryImport("Tolk.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory)]
    [UnmanagedCallConv(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvCdecl)])]
    private static partial void Tolk_Load();

    [LibraryImport("Tolk.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory)]
    [UnmanagedCallConv(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvCdecl)])]
    private static partial void Tolk_Unload();

    [LibraryImport("Tolk.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory)]
    [UnmanagedCallConv(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvCdecl)])]
    private static partial void Tolk_TrySAPI([MarshalAs(UnmanagedType.I1)] bool isAllowed);

    [LibraryImport("Tolk.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory)]
    [UnmanagedCallConv(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvCdecl)])]
    private static partial nint Tolk_DetectScreenReader();

    [LibraryImport("Tolk.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory)]
    [UnmanagedCallConv(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvCdecl)])]
    [return: MarshalAs(UnmanagedType.I1)]
    private static partial bool Tolk_Silence();

    [LibraryImport("Tolk.dll", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory)]
    [UnmanagedCallConv(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvCdecl)])]
    [return: MarshalAs(UnmanagedType.I1)]
    private static partial bool Tolk_Output(string text, [MarshalAs(UnmanagedType.I1)] bool interrupts);
}
