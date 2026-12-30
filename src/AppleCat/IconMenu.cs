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

using System.IO;
using System.Windows;
using System.Windows.Shell;
using System.Windows.Threading;
using AppleCat.Core;

namespace AppleCat;

/// <summary>
/// The menu of AppleCat's icon on the taskbar and in the Start menu: the buffers used last, and Do not
/// disturb. Windows keeps it and shows it, and an entry starts AppleCat, which tells the one that is running.
/// </summary>
internal sealed class IconMenu
{
    /// <summary>Turns Do not disturb on or off.</summary>
    public const string Quiet = "--do-not-disturb";

    /// <summary>Goes to a buffer. The next word says which.</summary>
    public const string GoTo = "--go";

    private readonly ChatApp _app;
    private readonly string _folder;
    private readonly DispatcherTimer _timer;
    private string _shown = "";

    /// <param name="app">The core.</param>
    /// <param name="folder">Where the data is when it isn't where it usually is, or empty.</param>
    public IconMenu(ChatApp app, string folder)
    {
        (_app, _folder) = (app, folder);

        // Windows writes a file for each change, so going through many buffers makes one of them.
        _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(3) };
        _timer.Tick += (_, _) => Show();
        _timer.Start();
    }

    /// <summary>What an entry says and what it starts AppleCat with.</summary>
    internal sealed record Entry(string Title, string Arguments, bool IsBuffer);

    /// <summary>
    /// Whether a portable copy has buffers in the menu. Windows would keep their names on a computer that may be someone
    /// else's, so only when the user turned that on in this copy.
    /// </summary>
    internal static NamedSetting<Preferences> InPortable { get; } = Options.OfSystem("window", "icon_menu_portable",
        "Whether the menu of the program's icon has recent buffers in a portable copy too. Windows can remember their names on that computer", "off", "on");

    /// <summary>What the menu has.</summary>
    internal static IReadOnlyList<Entry> Entries(ChatApp app, string folder, bool isPortable)
    {
        var data = folder.Length == 0 ? "" : $"--data {Program.Quoted(folder)} ";
        return
        [
            .. app.RecentBuffers(isPortable && InPortable.Read(app.Preferences) != "on" ? 0 : app.Preferences.IconMenuBuffers).Select(c => new Entry(
                c.Kind == ConversationKind.Window ? c.Title : $"{c.Title}, {c.Network.Title}", $"{data}{GoTo} {PlaceOf(c)}", true)),
            new Entry("Do not disturb, on or off", data + Quiet, false),
        ];
    }

    /// <summary>One word for a buffer, whatever its name has in it.</summary>
    private static string PlaceOf(Conversation c) => $"{(c.Kind == ConversationKind.Window ? "" : Uri.EscapeDataString(c.Network.Config.Id))}/{Uri.EscapeDataString(c.Name)}";

    /// <summary>What these words of a start ask for, as one text for the AppleCat that is running, or null.</summary>
    public static string? Read(ReadOnlySpan<string> args) => args switch
    {
        [Quiet, ..] => Quiet,
        [GoTo, var place, ..] => $"{GoTo} {place}",
        _ => null,
    };

    /// <summary>Whether a text is what <see cref="Read"/> makes.</summary>
    public static bool IsCall(string text) => text == Quiet || text.StartsWith(GoTo + " ", StringComparison.Ordinal);

    /// <summary>The buffer that a call wants, or null when it isn't there any more.</summary>
    public static Conversation? Find(ChatApp app, string call) =>
        call.StartsWith(GoTo + " ", StringComparison.Ordinal) ? app.AllConversations.FirstOrDefault(c => PlaceOf(c) == call[(GoTo.Length + 1)..])?.Buffer : null;

    /// <summary>A portable copy takes its menu away at the end, as its notifications.</summary>
    public void End(bool isPortable)
    {
        _timer.Stop();
        if (!isPortable || _shown.Length == 0 || Application.Current is not { } application)
        {
            return;
        }

        try
        {
            JumpList.SetJumpList(application, new JumpList());
        }
        catch (Exception e) when (e is IOException or InvalidOperationException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException)
        {
            ErrorLog.Write(e);
        }
    }

    private void Show()
    {
        var entries = Entries(_app, _folder, Portable.IsPortable);
        var now = string.Join('\n', entries);
        if (now == _shown || Application.Current is not { } application || Environment.ProcessPath is not { } program)
        {
            return;
        }

        _shown = now;
        try
        {
            var menu = new JumpList();
            menu.JumpItems.AddRange(entries.Select(e => new JumpTask
            {
                Title = e.Title,
                Arguments = e.Arguments,
                ApplicationPath = program,
                IconResourcePath = program,
                WorkingDirectory = Portable.ProgramFolder,
                CustomCategory = e.IsBuffer ? "Recent buffers" : null,
            }));
            JumpList.SetJumpList(application, menu);
        }
        catch (Exception e) when (e is IOException or InvalidOperationException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException)
        {
            // It is a shortcut to what is in the window too.
            ErrorLog.Write(e);
        }
    }
}
