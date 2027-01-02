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
/// Starts AppleCat. It can be given an irc: link to open, and options as in <see cref="Usage"/>. A <see cref="Portable"/> copy has them beside it.
/// </summary>
internal static partial class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        // Everything is saved and closed by now. Returning would wait for threads that a plugin left
        // behind, and AppleCat would go on without a window.
        var code = Run(args, out var folder);
        if (!StartsAgain && TemporaryData.IsOne(folder) && TemporaryData.Delete(folder) is { } problem)
        {
            Show($"{folder} couldn't be deleted: {problem.Message}", isProblem: true);
        }

        Environment.Exit(code);
    }

    /// <summary>What <c>--help</c> says.</summary>
    internal const string Usage = $"""
        Usage: AppleCat [OPTION]... [irc: LINK or PACKAGE]

        {StartOptions.Usage}
          --data FOLDER  keeps settings, history and passwords in that folder
          --background   starts minimized, or in the notification area if AppleCat
                         keeps running when it is closed. --quiet is the same
          --quit         closes the AppleCat that is running
          -v, --version  says which version this is
          -h, --help     says this
        """;

    /// <summary>
    /// Shows a text without the main window. It goes to the file or program that reads what AppleCat
    /// writes, when there is one. A program with windows has no console to write to.
    /// </summary>
    private static void Show(string text, bool isProblem = false)
    {
        // 1 is a file, and 3 a pipe.
        if (Native.GetFileType(Native.GetStdHandle(isProblem ? -12 : -11)) is 1 or 3)
        {
            (isProblem ? Console.Error : Console.Out).WriteLine(text);
            return;
        }

        MessageBox.Show(InBox(text), "AppleCat", MessageBoxButton.OK, isProblem ? MessageBoxImage.Error : MessageBoxImage.None);
    }

    /// <summary>The columns of a console are only gaps in a message box, so each option gets one line.</summary>
    internal static string InBox(string text) =>
        Gaps().Replace(text.ReplaceLineEndings("\n").Replace("\n                 ", " ", StringComparison.Ordinal), " ").Replace("\n ", "\n", StringComparison.Ordinal);

    [System.Text.RegularExpressions.GeneratedRegex(" {2,}")]
    private static partial System.Text.RegularExpressions.Regex Gaps();

    /// <param name="folder">The data folder that was used, or nothing.</param>
    private static int Run(string[] args, out string folder)
    {
        folder = "";
        if (args is [var only] && Serve(only) is { } result)
        {
            return result;
        }

        string? link;
        StartOptions options;
        try
        {
            (folder, link) = Read(args, out options);
        }
        catch (Exception e) when (e is FormatException or ArgumentException or IOException or NotSupportedException)
        {
            Show(e.Message, isProblem: true);
            return 2;
        }

        if (options.AsksForHelp || options.AsksForVersion)
        {
            Show(options.AsksForHelp ? Usage : "AppleCat " + ChatApp.Version);
            return 0;
        }

        if (options.Quits)
        {
            SingleInstance.Quit(folder);
            return 0;
        }

        return Run(folder, link, options);
    }

    private static int Run(string folder, string? link, StartOptions options)
    {
        var isQuiet = options.IsQuiet;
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
            using var instance = SingleInstance.Start(folder, link ?? (options.HasWishes ? options.ToText() : ""), isQuiet: isQuiet);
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
                    Start(folder, link, instance, options);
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

    internal static (string Folder, string? Link) Read(string[] args) => Read(args, out _);

    /// <exception cref="FormatException">An option is wrong, and the message says what.</exception>
    internal static (string Folder, string? Link) Read(string[] args, out StartOptions options)
    {
        // What the menu of AppleCat's icon asks for comes after the folder.
        string? call = null;
        var own = args.Length;
        for (var i = 0; i < args.Length && args[i].StartsWith('-'); i++)
        {
            if (args[i] == "--data")
            {
                i++;
            }
            else if (IconMenu.Read(args.AsSpan(i)) is { } asked)
            {
                (call, own) = (asked, i);
                break;
            }
        }

        options = StartOptions.Read(args[..own], ItemOf);
        if (options is { IsTemporary: true, Quits: false, Folder: null })
        {
            options = options with { Folder = TemporaryData.Make() };
        }

        var folder = options.Folder ?? Portable.DataBeside(Portable.ProgramFolder)
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AppleCat");
        return (folder, call ?? (options.Items is [var item, ..] ? item : null));
    }

    private static string? ItemOf(string text) => IsPackage(text) ? Path.GetFullPath(text) : IrcLink.Parse(text) is null ? null : text;

    /// <summary>Whether it is a file with a script or plugin to install.</summary>
    internal static bool IsPackage(string text) =>
        text.EndsWith(AppleCat.Core.Extensions.ExtensionPackage.Ending, StringComparison.OrdinalIgnoreCase) && File.Exists(text);

    private static void Start(string folder, string? link, SingleInstance instance, StartOptions options)
    {
        var isQuiet = options.IsQuiet;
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
        var chat = new ChatApp(settings, store, WindowsSecrets.Open(folder), promises, history, speech)
        {
            DataFolder = folder,
            SystemSettings = Portable.IsPortable ? [IconMenu.InPortable] : [],
            MayCheckForUpdates = true,
            BouncerPlace = "open Bouncer in the AppleCat menu, or ",
            UsualLogFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "AppleCat logs"),
            Pause = static async () => await Dispatcher.Yield(DispatcherPriority.Background),
        };
        speech.Hearing = chat.Hearing;
        chat.Take(options);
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
        window.Begin(store.ReadingProblem, problem, link, options);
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

        [LibraryImport("kernel32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        public static partial nint GetStdHandle(int which);

        [LibraryImport("kernel32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        public static partial int GetFileType(nint file);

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
