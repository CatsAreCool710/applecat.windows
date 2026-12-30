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

internal interface ISpeechOutput : IDisposable
{
    bool IsHeard { get; }
    void UseWindowsVoice(bool use, string name, int speed, int volume, int pitch);
    bool Say(string text, bool interrupts);
    void Silence();
}

/// <summary>
/// Speaks through the screen reader that is running, in speech and braille. Tolk reaches NVDA,
/// JAWS and others whatever program is in front. Narrator, which it doesn't know, gets
/// Windows' own notifications. Windows' own voice speaks only if the user turned that on, and
/// only while there is no screen reader.
/// </summary>
internal sealed class Speech : ISpeaker, IDisposable
{
    private readonly Queue<(string? Text, bool Interrupts, int Turn)> _waiting = new();
    private readonly Thread _thread;
    private readonly System.Windows.Threading.Dispatcher _dispatcher = System.Windows.Threading.Dispatcher.CurrentDispatcher;
    private volatile bool _heard;
    private volatile bool _ended;
    private int _turn;
    private Voice? _next;

    private readonly record struct Voice(bool Use, string Name, int Speed, int Volume, int Pitch);

    public Speech() : this(() => new SpeechOutput()) { }

    internal Speech(Func<ISpeechOutput> make)
    {
        _thread = new Thread(() => Work(make)) { IsBackground = true, Name = "Speech" };
        _thread.Start();
    }

    /// <summary>The window that notifications come from.</summary>
    public UIElement? Source { get; set; }

    public bool IsHeard => _heard;

    public void UseWindowsVoice(Preferences preferences)
    {
        lock (_waiting)
        {
            _next = new Voice(preferences.UsesWindowsVoice, preferences.Voice, preferences.VoiceSpeed, preferences.VoiceVolume, preferences.VoicePitch);
            Monitor.Pulse(_waiting);
        }
    }

    public void Say(string text, bool interrupts)
    {
        if (!string.IsNullOrWhiteSpace(text))
        {
            Add(text, interrupts);
        }
    }

    public void Silence() => Add(null, interrupts: true);

    private void Add(string? text, bool interrupts)
    {
        lock (_waiting)
        {
            if (!_ended)
            {
                if (interrupts)
                {
                    _waiting.Clear();
                    _turn++;
                }

                _waiting.Enqueue((text, interrupts, _turn));
                Monitor.Pulse(_waiting);
            }
        }
    }

    private void Work(Func<ISpeechOutput> make)
    {
        try
        {
            using var output = make();
            while (!_ended)
            {
                try
                {
                    SayNext(output);
                }
                catch (Exception e) when (e is COMException or InvalidOperationException or System.ComponentModel.Win32Exception)
                {
                    _heard = false;
                    ErrorLog.Write(e);
                }

                lock (_waiting)
                {
                    if (!_ended && _next is null && _waiting.Count == 0)
                    {
                        // A screen reader can start or change while nothing is said.
                        Monitor.Wait(_waiting, TimeSpan.FromSeconds(3));
                    }
                }
            }
        }
#pragma warning disable CA1031 // Losing a screen reader mustn't close AppleCat.
        catch (Exception e)
#pragma warning restore CA1031
        {
            _heard = false;
            _ended = true;
            ErrorLog.Write(e);
        }
    }

    private void SayNext(ISpeechOutput output)
    {
        Voice? next;
        lock (_waiting)
        {
            next = _next;
            _next = null;
        }

        if (next is { } voice)
        {
            output.UseWindowsVoice(voice.Use, voice.Name, voice.Speed, voice.Volume, voice.Pitch);
        }

        try
        {
            _heard = output.IsHeard;
        }
        catch (Exception e) when (e is COMException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            _heard = false;
            ErrorLog.Write(e);
        }

        (string? Text, bool Interrupts, int Turn) line;
        lock (_waiting)
        {
            if (_next is not null || !_waiting.TryDequeue(out line))
            {
                return;
            }
        }

        if (line.Text is null)
        {
            output.Silence();
        }
        else if (!output.Say(line.Text, line.Interrupts))
        {
            _dispatcher.BeginInvoke(() => Notify(line.Text, line.Interrupts, line.Turn));
        }
    }

    private void Notify(string text, bool interrupts, int turn)
    {
        if (!_ended && turn == _turn && Source is { } source && AutomationPeer.ListenerExists(AutomationEvents.Notification))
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
        lock (_waiting)
        {
            _ended = true;
            _waiting.Clear();
            Monitor.Pulse(_waiting);
        }

        _ = _thread.Join(TimeSpan.FromSeconds(1));
    }
}

internal sealed partial class SpeechOutput : ISpeechOutput
{
    private readonly bool _hasTolk;
    private WindowsVoice? _voice;
    private bool _hasNarrator;
    private long? _lookedAt;

    public SpeechOutput()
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

    public bool IsHeard => HasTolkReader || (IsNarratorRunning() ? AutomationPeer.ListenerExists(AutomationEvents.Notification) : _voice is not null);

    private bool HasTolkReader => _hasTolk && Tolk_DetectScreenReader() != 0;

    /// <summary>Lets Windows' own voice speak while no screen reader is running, if the user wants that.</summary>
    public void UseWindowsVoice(bool use, string name, int speed, int volume, int pitch)
    {
        if (!use)
        {
            _voice?.Silence();
            _voice?.Dispose();
            _voice = null;
            return;
        }

        _voice ??= WindowsVoice.Make();
        _voice?.Use(name, speed, volume, pitch);
    }

    public bool Say(string text, bool interrupts) => (HasTolkReader && Tolk_Output(text, interrupts))
        || (_voice is not null && !HasTolkReader && !IsNarratorRunning() && _voice.Say(text, interrupts));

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

    [LibraryImport("Tolk.dll")]
    [UnmanagedCallConv(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvCdecl)])]
    [return: MarshalAs(UnmanagedType.I1)]
    private static partial bool Tolk_Silence();

    [LibraryImport("Tolk.dll", StringMarshalling = StringMarshalling.Utf16)]
    [UnmanagedCallConv(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvCdecl)])]
    [return: MarshalAs(UnmanagedType.I1)]
    private static partial bool Tolk_Output(string text, [MarshalAs(UnmanagedType.I1)] bool interrupts);
}
