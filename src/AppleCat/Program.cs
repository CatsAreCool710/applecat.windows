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

using System.Windows;
using System.Windows.Threading;
using AppleCat.Core;

namespace AppleCat;

/// <summary>
/// Starts AppleCat. It can be given an irc: link to open, and <c>--data FOLDER</c> to keep its
/// settings and history somewhere else. A folder named Data beside the program does the same.
/// </summary>
internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        var (folder, link) = Read(args);
        try
        {
            Directory.CreateDirectory(folder);
            Log.Path = Path.Combine(folder, "errors.log");
            AppDomain.CurrentDomain.UnhandledException += (_, e) => Log.Write(e.ExceptionObject.ToString() ?? "");
            TaskScheduler.UnobservedTaskException += (_, e) => Log.Write(e.Exception);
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
        var beside = Path.Combine(AppContext.BaseDirectory, "Data");
        var folder = Directory.Exists(beside) ? beside
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AppleCat");
        string? link = null;
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] == "--data" && i + 1 < args.Length)
            {
                folder = Path.GetFullPath(args[++i]);
            }
            else if (IrcLink.Parse(args[i]) is not null)
            {
                link = args[i];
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
        chat.Failed += Log.Write;
        FilesWindow.Prepare(chat.Files);
        chat.PreferencesChanged += () => speech.UseWindowsVoice(settings.Preferences.UsesWindowsVoice);
        speech.UseWindowsVoice(settings.Preferences.UsesWindowsVoice);
        Theme.Start(settings.Preferences);
        var window = new MainWindow(chat, folder);
        speech.Source = window;
        Application.Current.MainWindow = window;
        Application.Current.Exit += (_, _) => speech.Dispose();
        Application.Current.SessionEnding += (_, _) =>
        {
            window.KeepPlace();
            chat.SaveNow();
        };
        window.Exiting += instance.StopListening;
        _ = instance.ListenAsync(text => window.Called(text));
        window.Show();
        window.Begin(store.Problem, link);
    }

    private static void OnMistake(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        // Something small going wrong shouldn't cost the user their conversations.
        Log.Write(e.Exception);
        e.Handled = true;
        if (Application.Current.MainWindow is MainWindow { IsLoaded: true } window)
        {
            window.Announce($"Something went wrong in AppleCat: {e.Exception.Message}");
        }
        else
        {
            Fail(e.Exception, Path.GetDirectoryName(Log.Path) ?? "");
            Application.Current.Shutdown(1);
        }
    }

    private static void Fail(Exception e, string folder)
    {
        Log.Write(e);
        MessageBox.Show(
            $"AppleCat couldn't start: {e.Message}\n\nMore about it is in errors.log in {folder}.",
            "AppleCat", MessageBoxButton.OK, MessageBoxImage.Error);
    }
}
