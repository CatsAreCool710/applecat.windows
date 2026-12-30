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
    private static void Main(string[] args)
    {
        // Everything is saved and closed by now. Returning would wait for threads that a plugin left
        // behind, and AppleCat would go on without a window.
        Environment.Exit(Run(args));
    }

    private static int Run(string[] args)
    {
        if (args is [var only] && Serve(only) is { } result)
        {
            return result;
        }

        var isQuiet = args is [Registration.Quietly, ..];
        var (folder, link) = Read(args);
        try
        {
            Directory.CreateDirectory(folder);
            ErrorLog.Path = Path.Combine(folder, "errors.log");

            // AppleCat starts in the folder of a package that is opened, and what is in there, such as
            // downloads, must not be taken for a part of the program.
            _ = Native.SetDllDirectory("");
            Folders.GoHome();
            AppDomain.CurrentDomain.UnhandledException += (_, e) => Crash(e.ExceptionObject);
            TaskScheduler.UnobservedTaskException += (_, e) =>
            {
                e.SetObserved();
                ErrorLog.Write(e.Exception);
                Application.Current?.Dispatcher.BeginInvoke(() => Tell(e.Exception.GetBaseException()));
            };
            using var instance = SingleInstance.Start(folder, link ?? "", isQuiet: isQuiet);
            if (instance is null)
            {
                return 0;
            }

            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            app.DispatcherUnhandledException += OnMistake;
            app.Exit += (_, _) => Problems.Flush(long.MaxValue);
            app.Startup += (_, _) =>
            {
                try
                {
                    Start(folder, link, instance, isQuiet);
                }
                catch (Exception e)
                {
                    Fail(e, folder);
                    app.Shutdown(1);
                }
            };
            var code = app.Run();
            if (StartsAgain && Environment.ProcessPath is { } program)
            {
                // It waits until this one is gone.
                using var _ = System.Diagnostics.Process.Start(program, folder == Read([]).Folder ? [] : ["--data", folder]);
            }

            return code;
        }
        catch (Exception e)
        {
            Fail(e, folder);
            return 1;
        }
    }

    /// <summary>A folder as Windows' programs read it back: a \\ before the last quote would make that a part of the name.</summary>
    internal static string Quoted(string folder) => folder.EndsWith('\\') ? $"\"{folder}\\\"" : $"\"{folder}\"";

    internal static string RestartArguments(string folder, bool background)
    {
        var data = folder.Length == 0 ? "" : $"--data {Quoted(folder)}";
        return background ? data.Length == 0 ? Registration.Quietly : $"{Registration.Quietly} {data}" : data;
    }

    /// <summary>Set to start again after ending.</summary>
    public static bool StartsAgain { get; set; }

    /// <summary>
    /// What the installer and uninstaller ask for, without a window. Only when nothing else was
    /// given: others write links, which come alone too, but never look like this.
    /// </summary>
    private static int? Serve(string what)
    {
        switch (what)
        {
            case SingleInstance.QuitText:
                SingleInstance.Quit(Read([]).Folder);
                return 0;
            case "--open-links-if-free":
                return Registration.Try(Registration.Own.OpenLinksIfFree) is null ? 0 : 1;
            case "--open-links":
                return Registration.Try(() => Registration.Own.OpenLinks(true)) is null ? 0 : 1;
            case "--open-packages":
                return Registration.Try(() => Registration.Own.OpenPackages(true)) is null ? 0 : 1;
            case "--start-with-windows":
                return Registration.Try(() => Registration.Own.StartWithWindows(true)) is null ? 0 : 1;
            case "--delete-data":
                return OwnData.Delete(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AppleCat")).Count == 0 ? 0 : 1;
            case "--unregister":
                Notifications.Forget();
                return Registration.Try(() =>
                {
                    Registration.Own.OpenLinks(false);
                    Registration.Own.OpenPackages(false);
                    Registration.Own.StartWithWindows(false);
                }) is null ? 0 : 1;
            default:
                return null;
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
            else if (IconMenu.Read(args.AsSpan(i)) is { } call)
            {
                link = call;
                break;
            }
            else if (IsPackage(args[i]))
            {
                link = Path.GetFullPath(args[i]);
                break;
            }
            else if (args[i].StartsWith("irc:", StringComparison.OrdinalIgnoreCase) || args[i].StartsWith("ircs:", StringComparison.OrdinalIgnoreCase))
            {
                // Others write links, so nothing after one is an option, not even after one that is wrong.
                link = IrcLink.Parse(args[i]) is null ? null : args[i];
                break;
            }
        }

        return (folder, link);
    }

    /// <summary>Whether it is a file with a script or plugin to install.</summary>
    internal static bool IsPackage(string text) =>
        text.EndsWith(AppleCat.Core.Extensions.ExtensionPackage.Ending, StringComparison.OrdinalIgnoreCase) && File.Exists(text);

    private static void Start(string folder, string? link, SingleInstance instance, bool isQuiet)
    {
        string? problem = null;
        try
        {
            Backup.Finish(folder);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // What it has done so far stays, and the next start goes on with the rest.
            ErrorLog.Write(e);
            problem = "The backup isn't completely restored yet. AppleCat tries again when it next starts. " + e.Message;
        }

        var store = new SettingsStore(folder);
        var (settings, promises) = store.LoadForStartAsync().GetAwaiter().GetResult();
        var speech = new Speech();
        var history = new HistoryStore(Path.Combine(folder, "history.db"));
        var chat = new ChatApp(settings, store, new WindowsSecretStore(folder), promises, history, speech)
        {
            DataFolder = folder,
            SystemSettings = Portable.IsPortable ? [IconMenu.InPortable] : [],
            MayCheckForUpdates = true,
            BouncerPlace = "open Bouncer in the AppleCat menu, or ",
            UsualLogFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "AppleCat logs"),
            Pause = static async () => await Dispatcher.Yield(DispatcherPriority.Background),
        };
        WindowsQuiet.Install(chat);
        chat.Extensions.Trash = new(RecycleBin.Name, RecycleBin.Take);
        chat.Failed += ErrorLog.Write;
        _chat = chat;

        // Windows starts it again after a crash, or after a restart for updates. The link that it was
        // opened with this time isn't opened once more then.
        var ownFolder = folder == Read([]).Folder ? "" : folder;
        void Restart(bool background) => _ = Native.RegisterApplicationRestart(RestartArguments(ownFolder, background), 0);
        Restart(isQuiet);
        FilesWindow.Prepare(chat.Files);
        chat.PreferencesChanged += () => speech.UseWindowsVoice(settings.Preferences);
        speech.UseWindowsVoice(settings.Preferences);
        Theme.Start(settings.Preferences);
        Dialog.App = chat;
        var window = new ChatWindow(chat, folder);
        speech.Source = window;
        window.CameForward += front => speech.Source = front;
        Application.Current.MainWindow = window;
        var watch = new WindowWatch(folder, TimeProvider.System, answer => window.Dispatcher.InvokeAsync(answer), ErrorLog.Write,
            id => ((IClientActions)window).Actions.Any(action => action.Name == id));
        Watch = watch;
        chat.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ChatApp.Current))
            {
                watch.Doing("changing buffers", chat.Current?.Kind);
            }
        };
        var timer = new System.Threading.Timer(_ =>
        {
            if (Native.QueryUnbiasedInterruptTime(out var awake))
            {
                watch.Check((long)(awake / 10000), System.Diagnostics.Debugger.IsAttached);
            }
        }, null, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1));
        Application.Current.Exit += (_, _) =>
        {
            timer.Dispose();
            Watch = null;
        };
        Application.Current.Exit += (_, _) =>
        {
            speech.Dispose();
            _iconMenu?.End(Portable.IsPortable);
        };
        Application.Current.SessionEnding += (_, e) =>
        {
            if (!e.Cancel)
            {
                e.Cancel = !window.EndWithWindows();
            }
        };
        window.Exiting += instance.StopListening;
        _ = instance.ListenAsync(text => window.Called(text));
        void Changed() => Restart(!window.IsVisible || window.WindowState == WindowState.Minimized);
        window.StateChanged += (_, _) => Changed();
        window.IsVisibleChanged += (_, _) => Changed();
        window.ShowFirst(isQuiet);
        window.Begin(store.ReadingProblem, problem, link);
        _iconMenu = new IconMenu(chat, folder == Read([]).Folder ? "" : folder);
        _ = Task.Run(() => Updater.CleanAsync(folder));
    }

    internal static WindowWatch? Watch { get; private set; }

    private static ChatApp? _chat;
    private static IconMenu? _iconMenu;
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
        [LibraryImport("kernel32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool QueryUnbiasedInterruptTime(out ulong time);

        [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        public static partial int RegisterApplicationRestart(string arguments, int flags);

        [LibraryImport("kernel32.dll", EntryPoint = "SetDllDirectoryW", StringMarshalling = StringMarshalling.Utf16)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool SetDllDirectory(string folder);
    }

    private static readonly WindowProblems Problems = new(ErrorLog.Write);
    private static DispatcherTimer? _flush;

    private static void Flush(object? sender, EventArgs e)
    {
        Problems.Flush(Environment.TickCount64);
        if (!Problems.HasAny)
        {
            _flush?.Stop();
        }
    }

    private static void StopAfterMistakes()
    {
        try
        {
            _chat?.Rescue(TimeSpan.FromSeconds(3));
        }
        catch (Exception e)
        {
            ErrorLog.Write(e);
        }

        MessageBox.Show(
            "The same error has stopped the window from working. AppleCat has tried to save your messages and will close. More about it is in errors.log.",
            "AppleCat", MessageBoxButton.OK, MessageBoxImage.Error);
        Application.Current.Shutdown(1);
    }

    private static void OnMistake(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        // Something small going wrong shouldn't cost the user their conversations.
        e.Handled = true;
        if (Application.Current.MainWindow is ChatWindow { IsLoaded: true })
        {
            Problems.Add(e.Exception, Environment.TickCount64, StopAfterMistakes);
            if (!Problems.Ending)
            {
                _flush ??= new DispatcherTimer(TimeSpan.FromSeconds(1), DispatcherPriority.Background, Flush, Application.Current.Dispatcher);
                _flush.Start();
                Tell(e.Exception);
            }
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
