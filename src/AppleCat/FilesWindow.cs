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
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using AppleCat.Core;
using Microsoft.Win32;

namespace AppleCat;

/// <summary>Files that go straight to people and come from them.</summary>
internal sealed class FilesWindow : Dialog
{
    private readonly ChatApp _app;
    private readonly RowList _list = new("File transfers and direct chats");
    private readonly Button _accept;
    private readonly Button _stop;
    private readonly Button _show;
    private readonly Button _clear;

    // Slowly, as a screen reader may read the row again each time that it changes.
    private readonly DispatcherTimer _clock = new() { Interval = TimeSpan.FromSeconds(10) };

    public FilesWindow(Window owner, ChatApp app)
        : base(owner, "File transfers and direct chats", canResize: true)
    {
        _app = app;
        _accept = MakeButton("_Accept", Accept);
        _stop = MakeButton("_Decline", Stop);
        _show = MakeButton("Show in _folder", () => Show(Transfer!.Path));
        _clear = MakeButton("_Clear finished", _app.Files.Clear);
        Fill(_list, _accept, _stop, _show, _clear, MakeButton("Close", Close, isCancel: true));
        Size(620, 400);
        _list.SelectionChanged += (_, _) => ShowSelected();
        _list.Chosen += _ => Choose();
        _list.ContextMenu = ChatWindow.MakeContextMenu(_list, FillMenu);
        app.Files.Changed += Refresh;
        app.DirectChats.Changed += Refresh;
        _clock.Tick += (_, _) => _list.Redraw();
        _clock.Start();
        Closed += (_, _) =>
        {
            app.Files.Changed -= Refresh;
            app.DirectChats.Changed -= Refresh;
            _clock.Stop();
        };
        Refresh();
        Loaded += (_, _) => _list.FocusRow();
    }

    private FileTransfer? Transfer => _list.SelectedItem as FileTransfer;

    private DirectChat? Chat => _list.SelectedItem as DirectChat;

    private void Accept()
    {
        if (Transfer is { } transfer)
        {
            _ = _app.Files.AcceptAsync(transfer);
        }
        else if (Chat is { } chat)
        {
            _ = _app.DirectChats.AcceptAsync(chat);
        }
    }

    private void Stop()
    {
        if (Transfer is { } transfer)
        {
            _app.Files.Stop(transfer);
        }
        else if (Chat is { } chat)
        {
            _app.DirectChats.Close(chat);
        }
    }

    private void Refresh()
    {
        List<object> now = [.. _app.DirectChats.All.Reverse(), .. _app.Files.All.Reverse()];
        if (!now.SequenceEqual(_list.Rows<object>()))
        {
            var hadFocus = _accept.IsKeyboardFocused || _stop.IsKeyboardFocused || _clear.IsKeyboardFocused;
            _list.Refill(now, t => t);
            if (hadFocus)
            {
                _list.FocusRow();
            }
        }

        _list.Redraw();
        ShowSelected();
    }

    private void ShowSelected()
    {
        // A button that has focus and can't be used any more would leave the keyboard nowhere.
        var transfer = Transfer;
        var isOffered = transfer?.State == TransferState.Offered || Chat?.State == DirectChatState.Offered;
        var isGoing = transfer is { IsOver: false } || Chat is not null;
        var isLeft = (_accept.IsKeyboardFocused && !isOffered) || (_stop.IsKeyboardFocused && !isGoing);
        _accept.IsEnabled = isOffered;
        _stop.IsEnabled = isGoing;
        _stop.Content = isOffered || !isGoing ? "_Decline" : "_Stop";
        _show.IsEnabled = transfer?.IsHere == true;
        _clear.IsEnabled = _app.Files.All.Any(t => t.IsOver);
        if (isLeft)
        {
            _list.FocusRow();
        }
    }

    /// <summary>What can be done with the selected one, the same as with the buttons.</summary>
    private void FillMenu(ContextMenu menu)
    {
        void Add(string title, Action run) => menu.Items.Add(ChatWindow.Item(title, run));
        if (_accept.IsEnabled)
        {
            Add("_Accept", Accept);
        }

        if (OpenChat is { } chat)
        {
            Add("_Open chat", () => GoTo(chat));
        }

        if (_stop.IsEnabled)
        {
            Add((string)_stop.Content, Stop);
        }

        if (_show.IsEnabled)
        {
            Add("Show in _folder", () => Show(Transfer!.Path));
        }

        if (_clear.IsEnabled)
        {
            Add("_Clear finished", _app.Files.Clear);
        }
    }

    private Conversation? OpenChat => Chat is { State: DirectChatState.Open } open ? open.Network.Find(open.Name) : null;

    private void GoTo(Conversation chat)
    {
        Close();
        _app.Current = chat;
    }

    private void Choose()
    {
        if (_accept.IsEnabled)
        {
            Accept();
        }
        else if (OpenChat is { } chat)
        {
            GoTo(chat);
        }
        else if (_show.IsEnabled)
        {
            Show(Transfer!.Path);
        }
    }

    /// <summary>Shows a file where it is. What someone sent isn't opened from here.</summary>
    internal static void Show(string path)
    {
        var start = new ProcessStartInfo("explorer.exe") { UseShellExecute = false, Arguments = $"/select,\"{path}\"" };
        using var _ = Process.Start(start);
    }

    /// <summary>Asks for files and offers them to someone.</summary>
    public static void Send(Window owner, ChatApp app, ChatNetwork network, string nick)
    {
        var dialog = new OpenFileDialog { Title = $"Send files to {nick}", Multiselect = true };
        if (dialog.ShowDialog(owner) == true)
        {
            foreach (var file in dialog.FileNames)
            {
                _ = app.Files.OfferAsync(network, nick, file);
            }
        }
    }

    /// <summary>Connects what Windows has for this: its folder for downloads, and its mark on what comes from others.</summary>
    public static void Prepare(FileTransfers files)
    {
        if (Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders", "{374DE290-123F-4565-9164-39C4925E467B}", null)
            is string { Length: > 0 } folder && Path.IsPathFullyQualified(folder))
        {
            files.UsualFolder = folder;
        }

        files.Received += path =>
        {
            try
            {
                // Windows then warns before it runs a program, as with one from the web.
                File.WriteAllText(path + ":Zone.Identifier", "[ZoneTransfer]\r\nZoneId=3\r\n");
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
            {
                // Some drives can't hold it.
            }
        };
    }
}
