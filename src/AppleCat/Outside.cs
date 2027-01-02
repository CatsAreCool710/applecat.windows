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
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using AppleCat.Core;

namespace AppleCat;

/// <summary>Sounds, notifications and the taskbar: what reaches a user who is doing something else.</summary>
internal sealed partial class Outside : IDisposable
{
    private readonly ChatApp _app;
    private readonly Window _window;
    private readonly SoundPlayer _player;
    private readonly TrayIcon _icon;
    private readonly WindowsQuiet _quiet;
    private readonly Notifications _notifications = new();
    private readonly Action _open;
    private Conversation? _notifiedAbout;

    /// <summary>How long the keyboard and mouse have not been used, in any program.</summary>
    public static TimeSpan? IdleTime()
    {
        var info = new LastInput { Size = (uint)Marshal.SizeOf<LastInput>() };
        return GetLastInputInfo(ref info) ? TimeSpan.FromMilliseconds(unchecked((uint)Environment.TickCount - info.Time)) : null;
    }

    /// <summary>How long Windows waits for the second press of a double click, in milliseconds.</summary>
    [LibraryImport("user32.dll", EntryPoint = "GetDoubleClickTime")]
    internal static partial uint DoubleClickTime();

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetLastInputInfo(ref LastInput info);

    [StructLayout(LayoutKind.Sequential)]
    private struct LastInput
    {
        public uint Size;
        public uint Time;
    }

    public Outside(ChatApp app, Window window, Action open, Action settings, Action exit)
    {
        _app = app;
        _player = new SoundPlayer { Hearing = app.Hearing };
        _window = window;
        _open = open;
        _notifications.Chosen += Chosen;
        _notifications.NotSent += (title, text) =>
        {
            _open();
            new TextWindow(_window, title, text).ShowDialog();
        };
        _quiet = new WindowsQuiet(app);
        _icon = new TrayIcon("AppleCat", TrayCommands(app, open, settings, exit));
        _icon.TextChosen += () => Open(_notifiedAbout);
        _icon.Lost += OnLost;
        app.Alerted += OnAlert;
        app.Sounded += OnSound;
        app.SoundTried += OnSoundTried;
        app.FileSounded += OnFileSound;
        app.PreferencesChanged += ShowIcon;
        app.PreferencesChanged += ForgetSounds;
        app.PreferencesChanged += ChooseDevice;
        ChooseDevice();
        ShowIcon();
    }

    internal static TrayIcon.Command[] TrayCommands(ChatApp app, Action open, Action settings, Action exit) =>
        [
            new("Open AppleCat", open),
            new("Do not disturb", () =>
            {
                app.Quiet.Toggle();
                app.Announcer.Answer(app.Quiet.Text);
            }, () => app.Quiet.IsOn),
            new("Settings", settings),
            new("Exit", exit),
        ];

    private void ChooseDevice() => _player.Device = _app.Preferences.SoundDevice;

    /// <summary>Where Windows lets the user choose AppleCat for irc: links.</summary>
    public static void OpenLinkSettings(ChatApp app)
    {
        try
        {
            using var _ = Process.Start(new ProcessStartInfo("ms-settings:defaultapps?registeredAppUser=AppleCat") { UseShellExecute = true });
        }
        catch (System.ComponentModel.Win32Exception e)
        {
            app.Announcer.Answer("Windows settings couldn't be opened: " + e.Message);
        }
    }

    /// <summary>Opens a link in AppleCat or in another program, after what there is to ask about it.</summary>
    /// <param name="openHere">Opens a link to a chat server. Without it, the main window does.</param>
    public static void Browse(ChatApp app, string target, Action<string>? openHere = null) => Browse(app, target,
        question => Agrees(app, target, question),
        openHere ?? (link => Application.Current?.Windows.OfType<ChatWindow>().FirstOrDefault()?.OpenFromElsewhere(link)),
        link =>
        {
            using var _ = Process.Start(new ProcessStartInfo(link) { UseShellExecute = true });
        });

    /// <param name="agrees">Asks, with No as the default.</param>
    /// <param name="openOutside">Hands a link to Windows.</param>
    internal static void Browse(ChatApp app, string target, Func<string, bool> agrees, Action<string> openHere, Action<string> openOutside)
    {
        var opening = app.OpeningOf(target);
        if (opening.Problem is { } problem)
        {
            app.Announcer.Answer(problem);
            return;
        }

        if (opening.Question is { } question && !agrees(question))
        {
            return;
        }

        if (opening.IsHere)
        {
            openHere(opening.Target);
            return;
        }

        try
        {
            openOutside(opening.Target);
        }
        catch (System.ComponentModel.Win32Exception e)
        {
            app.Announcer.Answer("The link couldn't be opened: " + e.Message);
        }
    }

    private static bool Agrees(ChatApp app, string target, string question)
    {
        var title = app.WarningAbout(target) is null ? "Open link" : "Suspicious link";
        var owner = Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive);
        return (owner is null ? MessageBox.Show(question, title, MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No)
            : MessageBox.Show(owner, question, title, MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No)) == MessageBoxResult.Yes;
    }

    public void Dispose()
    {
        _app.Alerted -= OnAlert;
        _app.Sounded -= OnSound;
        _app.SoundTried -= OnSoundTried;
        _app.FileSounded -= OnFileSound;
        _app.PreferencesChanged -= ShowIcon;
        _app.PreferencesChanged -= ForgetSounds;
        _app.PreferencesChanged -= ChooseDevice;
        _quiet.Dispose();
        _icon.Dispose();
        _notifications.End(Portable.DataBeside(Portable.ProgramFolder) is not null);
        _player.Dispose();
    }

    public bool HasIcon => _icon.IsVisible;

    private void OnLost()
    {
        if (!_window.IsVisible && _window.IsLoaded)
        {
            _window.ShowActivated = false;
            _window.WindowState = WindowState.Minimized;
            _window.Show();
        }
    }

    public void StillRunning(string text)
    {
        if (!_notifications.StillRunning(text))
        {
            _notifiedAbout = null;
            _icon.ShowText("AppleCat", text);
        }
    }

    private void ShowIcon()
    {
        _icon.IsVisible = WindowsQuiet.Tray.Read(_app.Preferences) == "on";
        if (!_icon.IsVisible)
        {
            OnLost();
        }
    }

    private void OnAlert(Alert alert)
    {
        var p = _app.Preferences;
        if (alert.Kind != AlertKind.Test && (alert.IsSeen || (_app.IsActive && (!p.NotifiesInFront || _app.Sees(alert.Conversation)))))
        {
            return;
        }

        if (p.FlashesTaskbar)
        {
            Flash();
        }

        if (!p.ShowsNotifications)
        {
            return;
        }

        var isTaken = _notifications.Show(alert, _app.Networks.Count(n => n.IsConnected) > 1, p.PopsUpSpoken || !alert.IsSpoken);
        var atIcon = !isTaken && _icon.ShowText(alert.Title, alert.Text);
        if (atIcon)
        {
            // The old kind, for a Windows that has the others turned off or broken.
            _notifiedAbout = About(alert);
        }

        var at = _app.Wording.Time(_app.Clock.GetUtcNow());
        _last = isTaken ? $"Windows took the last one at {at}"
            : atIcon ? $"Windows refused the last one at {at}, so the icon in the notification area showed it" : $"Windows refused the last one at {at}";
    }

    private string _last = "None came since AppleCat started";

    /// <summary>What to go to from it. One that was tried out is about nothing.</summary>
    private static Conversation? About(Alert? alert) => alert is { Kind: not AlertKind.Test } ? alert.Conversation : null;

    /// <summary>For /notifications status.</summary>
    public string Describe() => string.Join('\n', Notifications.Describe(Notifications.Allowed()), _last,
        _app.Preferences.FlashesTaskbar ? "The taskbar button flashes too" : "The taskbar button doesn't flash");

    /// <summary>Takes away the notifications about what was read since.</summary>
    public void Clean()
    {
        _quiet.Check();
        _notifications.Clean();
        if (_notifiedAbout?.IsClosed == true)
        {
            _notifiedAbout = null;
        }
    }

    private void Open(Conversation? where)
    {
        if (where is not null && _app.Conversations.Contains(where.Buffer))
        {
            _app.Current = where;
        }

        _open();
    }

    private void Chosen(Alert? alert, string what, string text)
    {
        switch (what)
        {
            case "reply" when alert is not null && text.Trim().Length > 0:
                _ = alert.ReplyAsync(text);
                break;
            case "read" when alert is not null:
                alert.Conversation.MarkAllRead();
                _app.Announcer.Answer($"{alert.Conversation.SpokenTitle} marked as read");
                break;
            case "mute" when alert is not null:
                alert.Conversation.NotificationsMutedUntil = _app.Clock.GetUtcNow().AddHours(1);
                _app.Announcer.Answer($"{alert.Conversation.SpokenTitle}: notifications off for 1 hour");
                break;
            case "read" or "mute":
                break;
            default:
                Open(About(alert));
                break;
        }
    }

    /// <summary>Plays a sound as it would be with some choices, whatever the switches say.</summary>
    public void Play(SoundEvent sound, IReadOnlyDictionary<SoundEvent, string> files, int volume) => _player.Play(sound, files, volume);

    private IReadOnlyDictionary<SoundEvent, string>? _soundFiles;

    private void OnSound(SoundEvent sound) =>
        Play(sound, _soundFiles ??= SoundThemes.FilesOf(_app.DataFolder, _app.Preferences.SoundTheme, _app.Preferences.SoundFiles), _app.Preferences.SoundVolume);

    private void OnSoundTried(SoundEvent sound, IReadOnlyDictionary<SoundEvent, string> files) => Play(sound, files, _app.Preferences.SoundVolume);

    private void OnFileSound(string path, string about) => _player.Play(path, _app.Preferences.SoundVolume);

    private void ForgetSounds() => _soundFiles = null;

    private void Flash()
    {
        var info = new FlashInfo
        {
            Size = (uint)Marshal.SizeOf<FlashInfo>(),
            Window = new WindowInteropHelper(_window).Handle,
            Flags = 2 | 12, // The taskbar button, until the window comes to the front.
            Count = 3,
        };
        FlashWindowEx(in info);
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool FlashWindowEx(in FlashInfo info);

    [StructLayout(LayoutKind.Sequential)]
    private struct FlashInfo
    {
        public uint Size;
        public nint Window;
        public uint Flags;
        public uint Count;
        public uint Timeout;
    }
}

/// <summary>One AppleCat for each data folder. A second one hands over what it was asked to open.</summary>
internal sealed partial class SingleInstance : IDisposable
{
    /// <summary>A file that only the running AppleCat has open, with how to reach it.</summary>
    public const string LockName = "running.lock";

    private readonly string _name;
    private readonly Mutex _mutex;
    private readonly FileStream? _lock;
    private readonly CancellationTokenSource _end = new();

    public SingleInstance(string folder)
    {
        var id = SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(folder).ToUpperInvariant()));
        _name = "AppleCat-" + Convert.ToHexString(id, 0, 8);
        _mutex = new Mutex(initiallyOwned: false, "Local\\" + _name, out var isNew);
        if (!isNew)
        {
            return;
        }

        // The same folder can have two paths, through a link to it, and be used from another session
        // of Windows. The file is one for all of them, so only who gets it is the first.
        var path = Path.Combine(folder, LockName);
        for (var tries = 0; !IsFirst && tries < 40; tries++)
        {
            try
            {
                _lock = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read, 0, FileOptions.DeleteOnClose);
                IsFirst = true;
            }
            catch (DirectoryNotFoundException)
            {
                // Nobody can be there.
                IsFirst = true;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                _problem = e;
                if (Reach(path) is { } other)
                {
                    (_name, _problem) = (other, null);
                    return;
                }

                // It is just starting and hasn't written its name yet, or just ending.
                Thread.Sleep(50);
            }
        }

        try
        {
            _lock?.Write(Encoding.UTF8.GetBytes(_name));
        }
        catch (IOException e)
        {
            // The disk is full. The file is ours all the same.
            ErrorLog.Write(e);
        }
    }

    /// <summary>Why this one couldn't have the file, when nobody who has it could be found either.</summary>
    private readonly Exception? _problem;

    /// <summary>The name of the one that has the file open, or null when nobody has, or it hasn't written that yet.</summary>
    private static string? Reach(string path)
    {
        try
        {
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(file);
            return reader.ReadToEnd() is { Length: > 0 and < 100 } name && name.StartsWith("AppleCat-", StringComparison.Ordinal) ? name : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public bool IsFirst { get; }

    internal static bool HandOver(string text, bool isQuiet, Func<string, bool> call) => (isQuiet && text.Length == 0) || call(text);

    /// <summary>
    /// Starts, or gives null after handing over to the one that is running. One that is just
    /// ending doesn't answer, so that is waited for: two at once would spoil each other's files.
    /// </summary>
    public static SingleInstance? Start(string folder, string text, Action? waits = null, bool isQuiet = false)
    {
        var started = Stopwatch.GetTimestamp();
        while (true)
        {
            var instance = new SingleInstance(folder);
            if (instance.IsFirst)
            {
                return instance;
            }

            using (instance)
            {
                if (instance._problem is { } problem)
                {
                    throw new IOException("AppleCat can't have its data folder for itself. " + problem.Message, problem);
                }

                if (HandOver(text, isQuiet, instance.Call))
                {
                    return null;
                }
            }

            waits?.Invoke();
            if (Stopwatch.GetElapsedTime(started) > TimeSpan.FromSeconds(20))
            {
                throw new IOException("AppleCat is already running, but doesn't answer.");
            }
        }
    }

    /// <summary>Asks the one that is running to end, for the installer.</summary>
    public const string QuitText = "--quit";

    public static void Quit(string folder)
    {
        using var instance = new SingleInstance(folder);
        if (!instance.IsFirst)
        {
            instance.Call(QuitText);
        }
    }

    /// <summary>Lets the next one wait for us to end, instead of handing over to us.</summary>
    public void StopListening() => _end.Cancel();

    /// <summary>
    /// Asks the one that is running to come to the front, and to open a link if there is one.
    /// False when it doesn't confirm that: one that is closing can still be reached for a moment.
    /// </summary>
    public bool Call(string text)
    {
        try
        {
            // Windows only lets a program that was just started give away the front.
            AllowSetForegroundWindow(-1);
            using var pipe = new NamedPipeClientStream(".", _name, PipeDirection.InOut, PipeOptions.CurrentUserOnly | PipeOptions.Asynchronous);
            pipe.Connect(2000);
            var bytes = Encoding.UTF8.GetBytes(text);
            pipe.Write([.. BitConverter.GetBytes(bytes.Length), .. bytes]);
            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            return pipe.ReadAsync(new byte[1], limit.Token).AsTask().GetAwaiter().GetResult() == 1;
        }
        catch (Exception e) when (e is TimeoutException or OperationCanceledException)
        {
            return false;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            ErrorLog.Write(e);
            return false;
        }
    }

    public async Task ListenAsync(Action<string> called)
    {
        while (!_end.IsCancellationRequested)
        {
            try
            {
                using var pipe = new NamedPipeServerStream(
                    _name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.CurrentUserOnly | PipeOptions.Asynchronous);
                await pipe.WaitForConnectionAsync(_end.Token);
                using var limit = CancellationTokenSource.CreateLinkedTokenSource(_end.Token);
                limit.CancelAfter(TimeSpan.FromSeconds(3));
                var head = new byte[4];
                await pipe.ReadExactlyAsync(head, limit.Token);
                var text = new byte[Math.Clamp(BitConverter.ToInt32(head), 0, 65536)];
                await pipe.ReadExactlyAsync(text, limit.Token);
                if (_end.IsCancellationRequested)
                {
                    return;
                }

                called(Encoding.UTF8.GetString(text));
                await pipe.WriteAsync(new byte[] { 1 }, limit.Token);
            }
            catch (OperationCanceledException)
            {
                // Closing, or whoever called said nothing.
            }
#pragma warning disable CA1031 // Without this, no second start would reach this window any more.
            catch (Exception e)
#pragma warning restore CA1031
            {
                ErrorLog.Write(e);
                await Task.Delay(1000);
            }
        }
    }

    public void Dispose()
    {
        _end.Cancel();
        _lock?.Dispose();
        _mutex.Dispose();
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AllowSetForegroundWindow(int process);
}
