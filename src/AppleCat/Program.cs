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
using System.Windows.Threading;
using AppleCat.Core;
using AppleCat.Irc.Protocol;

namespace AppleCat;

/// <summary>
/// Starts AppleCat. It can be given an irc: link to open, and <c>--data FOLDER</c> to keep its
/// settings and history somewhere else. A <see cref="Portable"/> copy has them beside it.
/// </summary>
internal static partial class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        // The installer starts the program to let it finish installing or removing. Then this doesn't return.
        Velopack.VelopackApp.Build().SetAutoApplyOnStartup(false).Run();
        var (folder, link) = Read(args);
        try
        {
            Directory.CreateDirectory(folder);
            ErrorLog.Path = Path.Combine(folder, "errors.log");
            AppDomain.CurrentDomain.UnhandledException += (_, e) => Crash(e.ExceptionObject);
            TaskScheduler.UnobservedTaskException += (_, e) =>
            {
                e.SetObserved();
                ErrorLog.Write(e.Exception);
                Application.Current?.Dispatcher.BeginInvoke(() => Tell(e.Exception.GetBaseException()));
            };
            using var instance = SingleInstance.Start(folder, link ?? "");
            if (instance is null)
            {
                return 0;
            }

            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            app.DispatcherUnhandledException += OnMistake;
            app.Startup += (_, _) =>
            {
                try
                {
                    Start(folder, link, instance);
                }
                catch (Exception e)
                {
                    Fail(e, folder);
                    app.Shutdown(1);
                }
            };
            return app.Run();
        }
        catch (Exception e)
        {
            Fail(e, folder);
            return 1;
        }
    }

    internal static (string Folder, string? Link) Read(string[] args)
    {
        var folder = Portable.DataBeside(Portable.ProgramFolder)
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AppleCat");
        string? link = null;
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] == "--data" && i + 1 < args.Length)
            {
                folder = Path.GetFullPath(args[++i]);
            }
            else if (IrcLink.Parse(args[i]) is not null)
            {
                // Others write links, so nothing after one is an option.
                link = args[i];
                break;
            }
        }

        return (folder, link);
    }

    private static void Start(string folder, string? link, SingleInstance instance)
    {
        var store = new SettingsStore(folder);
        var settings = store.Load();
        var speech = new Speech();
        var history = new HistoryStore(Path.Combine(folder, "history.db"));
        var chat = new ChatApp(settings, store, new WindowsSecretStore(folder), new PromiseStore(folder), history, speech)
        {
            DataFolder = folder,
            UsualLogFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "AppleCat logs"),
            Pause = static async () => await Dispatcher.Yield(DispatcherPriority.Background),
        };
        chat.Failed += ErrorLog.Write;
        _chat = chat;

        // Windows starts it again after a crash, or after a restart for updates.
        _ = Native.RegisterApplicationRestart(string.Join(' ', Environment.GetCommandLineArgs().Skip(1).Select(a => $"\"{a}\"")), 0);
        FilesWindow.Prepare(chat.Files);
        chat.PreferencesChanged += () => speech.UseWindowsVoice(settings.Preferences.UsesWindowsVoice);
        speech.UseWindowsVoice(settings.Preferences.UsesWindowsVoice);
        Theme.Start(settings.Preferences);
        var window = new ChatWindow(chat, folder);
        speech.Source = window;
        window.CameForward += front => speech.Source = front;
        Application.Current.MainWindow = window;
        Application.Current.Exit += (_, _) => speech.Dispose();
        Application.Current.SessionEnding += (_, _) =>
        {
            window.EndWithWindows();
        };
        window.Exiting += instance.StopListening;
        _ = instance.ListenAsync(text => window.Called(text));
        window.Show();
        window.Begin(store.Problem, store.IsOlder, link);
    }

    private static ChatApp? _chat;
    private static (string Text, long At) _told;

    /// <summary>Nothing can stop AppleCat from ending now, so what was said goes to the disk first.</summary>
    private static void Crash(object what)
    {
        ErrorLog.Write(what.ToString() ?? "");
        try
        {
            _chat?.Rescue(TimeSpan.FromSeconds(3));
        }
        catch (Exception e)
        {
            ErrorLog.Write(e);
        }
    }

    /// <summary>Says a mistake that was got over. The same one again and again is said only now and then.</summary>
    private static void Tell(Exception e)
    {
        if (Application.Current?.MainWindow is ChatWindow { IsLoaded: true } window
            && (_told.Text != e.Message || Environment.TickCount64 - _told.At > 30_000))
        {
            _told = (e.Message, Environment.TickCount64);
            window.Announce($"AppleCat error: {e.Message}");
        }
    }

    private static partial class Native
    {
        [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        public static partial int RegisterApplicationRestart(string arguments, int flags);
    }

    private static void OnMistake(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        // Something small going wrong shouldn't cost the user their conversations.
        ErrorLog.Write(e.Exception);
        e.Handled = true;
        if (Application.Current.MainWindow is ChatWindow { IsLoaded: true })
        {
            Tell(e.Exception);
        }
        else
        {
            Fail(e.Exception, Path.GetDirectoryName(ErrorLog.Path) ?? "");
            Application.Current.Shutdown(1);
        }
    }

    private static void Fail(Exception e, string folder)
    {
        ErrorLog.Write(e);
        MessageBox.Show(
            $"AppleCat couldn't start: {e.Message}\n\nMore about it is in errors.log in {folder}.",
            "AppleCat", MessageBoxButton.OK, MessageBoxImage.Error);
    }
}
