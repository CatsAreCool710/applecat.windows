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
using System.Windows.Threading;
using AppleCat.Core;

namespace AppleCat;

/// <summary>
/// Speaks through the screen reader that is running, in speech and braille. Tolk reaches NVDA,
/// JAWS and others whatever program is in front. Narrator, which it doesn't know, gets
/// Windows' own notifications. Windows' own voice speaks only if the user turned that on, and
/// only while there is no screen reader.
/// </summary>
internal sealed class Speech : ISpeaker, IDisposable
{
    private readonly Dispatcher _window = Dispatcher.CurrentDispatcher;
    private readonly ScreenReaders _readers = new();
    private readonly ReaderThread _thread;

    public Speech() => _thread = new ReaderThread(_readers, (text, interrupts, isCurrent) => _window.BeginInvoke(() =>
    {
        if (isCurrent())
        {
            Notify(text, interrupts);
        }
    }));

    /// <summary>Is told what took each text, and what nothing took.</summary>
    public Hearing? Hearing
    {
        get => _thread.Hearing;
        set => _thread.Hearing = value;
    }

    /// <summary>The window that notifications come from.</summary>
    public UIElement? Source { get; set; }

    public bool IsHeard => _thread.IsRunning || (_readers.HasNarrator && AutomationPeer.ListenerExists(AutomationEvents.Notification));

    /// <summary>Lets Windows' own voice speak while no screen reader is running, if the user wants that.</summary>
    public void UseWindowsVoice(Preferences preferences)
    {
        // The preferences can change before the thread comes to it.
        var (isUsed, name, speed, volume, pitch) = (preferences.UsesWindowsVoice, preferences.Voice, preferences.VoiceSpeed, preferences.VoiceVolume, preferences.VoicePitch);
        _thread.Prepare(() => _readers.UseVoice(isUsed, name, speed, volume, pitch));
    }

    public void Say(string text, bool interrupts)
    {
        if (!string.IsNullOrWhiteSpace(text))
        {
            _thread.Say(text, interrupts);
        }
    }

    public void Silence() => _thread.Silence();

    private void Notify(string text, bool interrupts)
    {
        if (Source is { } source && AutomationPeer.ListenerExists(AutomationEvents.Notification))
        {
            UIElementAutomationPeer.CreatePeerForElement(source)?.RaiseNotificationEvent(
                interrupts ? AutomationNotificationKind.ActionCompleted : AutomationNotificationKind.Other,
                interrupts ? AutomationNotificationProcessing.ImportantMostRecent : AutomationNotificationProcessing.All,
                text,
                "AppleCat");
            Hearing?.TakenBy(_readers.HasNarrator ? "Narrator" : "A program that listens to Windows' notifications");
        }
        else
        {
            Hearing?.NotTaken(text, _readers.HasNarrator ? "Narrator is running, but didn't ask for it" : _thread.IsRunning ? $"{_readers.Name} didn't take it" : "no screen reader was found");
        }
    }

    public void Dispose() => _thread.Dispose();
}

/// <summary>The screen reader that is running, or else Windows' own voice.</summary>
internal sealed class ScreenReaders : IReader
{
    private readonly Tolk _tolk = new();
    private WindowsVoice? _voice;
    private volatile bool _hasNarrator;
    private volatile string _name = "The screen reader";
    private long? _lookedAt;

    /// <summary>It was running when it was last looked for. It is told in another way.</summary>
    public bool HasNarrator => _hasNarrator;

    public string Name => _name;

    public void Start() => _tolk.Start();

    public bool IsRunning()
    {
        LookForNarrator();
        if (_tolk.Running() is { } name)
        {
            _name = name;
            return true;
        }

        if (_voice is null || _hasNarrator)
        {
            return false;
        }

        _name = "Windows' own voice";
        return true;
    }

    public bool Say(string text, bool interrupts) => _tolk.IsRunning() ? _tolk.Say(text, interrupts) : _voice?.Say(text, interrupts) == true;

    public void Silence()
    {
        if (_tolk.IsRunning())
        {
            _tolk.Silence();
        }

        _voice?.Silence();
    }

    public void UseVoice(bool isUsed, string name, int speed, int volume, int pitch)
    {
        if (!isUsed)
        {
            _voice?.Silence();
            _voice?.Dispose();
            _voice = null;
            return;
        }

        _voice ??= WindowsVoice.Make();
        _voice?.Use(name, speed, volume, pitch);
    }

    private void LookForNarrator()
    {
        // Looking through all programs takes a moment, too long for each of many lines.
        if (_lookedAt is null || Stopwatch.GetElapsedTime(_lookedAt.Value) > TimeSpan.FromSeconds(3))
        {
            var found = Process.GetProcessesByName("Narrator");
            _hasNarrator = found.Length > 0;
            _lookedAt = Stopwatch.GetTimestamp();
            Array.ForEach(found, p => p.Dispose());
        }
    }

    public void Stop()
    {
        _voice?.Dispose();
        _tolk.Stop();
    }
}

/// <summary>Tolk, which has to be used from the thread that loaded it.</summary>
internal sealed partial class Tolk : IReader
{
    private bool _isLoaded;

    public void Start()
    {
        try
        {
            Tolk_TrySAPI(false);
            Tolk_Load();
            _isLoaded = true;
        }
        catch (Exception e) when (e is DllNotFoundException or BadImageFormatException or EntryPointNotFoundException)
        {
            ErrorLog.Write(e);
        }
    }

    public bool IsRunning() => _isLoaded && Tolk_DetectScreenReader() != 0;

    public string Name => Running() ?? "The screen reader";

    /// <summary>The name of the screen reader that is running, or null.</summary>
    public string? Running() => _isLoaded ? Marshal.PtrToStringUni(Tolk_DetectScreenReader()) : null;

    public bool Say(string text, bool interrupts) => Tolk_Output(text, interrupts);

    public void Silence() => Tolk_Silence();

    public void Stop()
    {
        if (_isLoaded)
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
