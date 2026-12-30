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

using System.ComponentModel;
using System.Windows;
using System.Windows.Threading;
using AppleCat.Core;

namespace AppleCat;

/// <summary>
/// Conversations with a window of their own, and full screen. Such a window can be on another
/// screen, and does everything the main one does, except for having the list of conversations.
/// The one that the user is at decides what the open conversation is.
/// </summary>
internal sealed partial class ChatWindow
{
    /// <summary>The main window, for one that isn't it.</summary>
    private readonly ChatWindow? _main;

    /// <summary>Those that the main window has made.</summary>
    private readonly List<ChatWindow> _own = [];
    private readonly List<Dialog> _separate = [];
    private Action<ChatWindow>? _openUnseen;
    private readonly WindowPlace _place;
    private bool _isFullScreen;
    private bool _isMaximized;
    private bool _isChangingState;
    private bool _isRestored;
    private bool _isRestoring;

    private ChatWindow Main => _main ?? this;

    /// <summary>The window that the open conversation is in.</summary>
    private ChatWindow Front => Main.OwnWindowOf(_app.Current) ?? Main;

    private IEnumerable<ChatWindow> All => Main._own.Prepend(Main);

    /// <summary>A window came to the front.</summary>
    public event Action<ChatWindow>? CameForward;

    private ChatWindow? OwnWindowOf(Conversation? conversation) => conversation is null ? null : _own.Find(w => w._shown?.Buffer == conversation.Buffer);

    /// <summary>The user is in this window now, and so at its conversation.</summary>
    private void OnFront()
    {
        if (_isRestoring)
        {
            // It is only being opened again, and goes back behind the others.
            return;
        }

        if ((_main is null ? _app.Splits.Here.Shown : _shown) is { } shown)
        {
            _app.Current = shown;
        }

        // After that, or the conversation of another window would count as read.
        _app.IsActive = true;
        _app.Client = this;
        Measure();
        Main.CameForward?.Invoke(this);
        Main.AskAboutCertificates();
    }

    /// <summary>The open conversation changed. The window that has it shows it, and comes to the front if another is there.</summary>
    private void FollowCurrent()
    {
        var next = _app.Current;
        ShowSplits();
        var its = OwnWindowOf(next) ?? this;
        if (_app.IsActive && !its.IsActive && All.Any(w => w.IsActive))
        {
            its.ComeBack();
            its._box.Focus();
        }
    }

    /// <summary>Opens a conversation in a window of its own, or puts it back among the others.</summary>
    internal void ToggleOwnWindow(Conversation conversation)
    {
        if (OwnWindowOf(conversation) is { } window)
        {
            window.Close();
            return;
        }

        Open(conversation, isAsked: true);
    }

    /// <summary>Those that had a window of their own the last time have one again, without coming to the front.</summary>
    private void OpenAgain(Conversation conversation)
    {
        if (!_isExiting && _isRestored && _app.HasOwnWindow(conversation) && OwnWindowOf(conversation) is null && _app.Conversations.Contains(conversation))
        {
            Open(conversation.Talk, isAsked: false);
        }
    }

    private void Open(Conversation conversation, bool isAsked)
    {
        var before = _app.Current;
        var splits = _app.Splits;
        var wasSplit = splits.IsSplit && splits.Of(conversation) is not null;
        var place = _app.GiveOwnWindow(conversation);
        ChatWindow? window = null;
        try
        {
            if (_shown?.Buffer == conversation.Buffer)
            {
                // It lets go first, which keeps what was being written.
                ShowConversation(Another(conversation), isQuiet: true);
            }

            window = new ChatWindow(_app, _folder, this, conversation, place, isUnseen: _openUnseen is not null);
            window.ShowActivated = isAsked;
            _own.Add(window);
            if (_openUnseen is null)
            {
                window.Show();
            }
            else
            {
                _openUnseen(window);
            }
        }
#pragma warning disable CA1031 // Whatever went wrong, don't leave the buffer without a window.
        catch (Exception error)
#pragma warning restore CA1031
        {
            _app.TakeOwnWindow(place);
            if (window is not null && _own.Remove(window))
            {
                window.Close();
            }

            if (_app.Conversations.Contains(conversation.Buffer))
            {
                if (wasSplit)
                {
                    splits.Open(conversation, splits.IsBelow);
                    if (before is not null && _app.Conversations.Contains(before.Buffer))
                    {
                        _app.Current = before;
                    }
                }
                else if (_app.IsAt(conversation) && _shown?.Buffer != conversation.Buffer)
                {
                    ShowConversation(conversation, isQuiet: true);
                }
            }

            Announce($"Couldn't open a window for {conversation.Title}: {error.Message}");
            return;
        }

        if (isAsked)
        {
            window._box.Focus();
        }
        else if (_app.IsAt(conversation))
        {
            // The user is still at the main window.
            _app.Current = _shown;
        }
    }

    /// <summary>A layout notes where the windows are, or makes room for its own.</summary>
    private void OnLayoutStarting(bool isUse)
    {
        KeepPlaces();
        if (isUse)
        {
            _own.ToList().ForEach(w => w.Close());
        }
    }

    /// <summary>What the main window shows when a conversation leaves it.</summary>
    private Conversation? Another(Conversation than)
    {
        bool IsHere(Conversation? c) => c is not null && c.Buffer != than.Buffer && PaneOf(c) is null && !_app.HasOwnWindow(c) && _app.Conversations.Contains(c.Buffer);
        return IsHere(_app.Previous) ? _app.Previous : IsHere(than.Network.Server) ? than.Network.Server : _app.Conversations.FirstOrDefault(IsHere);
    }

    /// <summary>Conversations came or went. Once for all of them, as moving one is both.</summary>
    private void OnConversationsChanged() => Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
    {
        if (_isExiting)
        {
            return;
        }

        var all = _app.Conversations.ToList();
        foreach (var window in _own.Where(w => w._shown is { } its && !all.Contains(its.Buffer)).ToList())
        {
            window.Close();
        }

        if (_shown is not null && !all.Contains(_shown.Buffer))
        {
            ShowConversation(OwnWindowOf(_app.Current) is null ? _app.Current : Another(_shown));
        }

        all.ForEach(OpenAgain);
    });

    /// <summary>A window of a conversation closes. Unless AppleCat ends, the conversation goes back to the main one.</summary>
    private void OnOwnClosed()
    {
        _app.PreferencesChanged -= UsePreferences;
        _app.Extensions.Changed -= UseExtensions;
        _app.Extensions.StatusChanged -= ShowState;
        _app.Avatars.Came -= OnPictureCame;
        _app.ColorsChanged -= OnPictureCame;
        _app.Sounded -= OnSounded;
        _app.SoundTried -= OnSoundTried;
        _app.FileSounded -= OnFileSounded;
        Theme.Changed -= OnThemeChanged;
        _clock.Stop();
        if (Main._isExiting)
        {
            return;
        }

        // Letting go of it keeps what was being written.
        var its = _shown!;
        ShowConversation(null, isQuiet: true);
        if (_app.Client == this)
        {
            _app.Client = Main;
        }

        if (!Main._own.Remove(this))
        {
            // Opening it failed. The main window is putting the buffer back.
            return;
        }

        _app.TakeOwnWindow(_place);

        if (_app.Conversations.Contains(its.Buffer))
        {
            if (_app.Splits.Of(its) is null)
            {
                Main.ShowConversation(its);
            }

            _app.Current = its;
            if (_app.IsActive)
            {
                Main.ComeBack();
            }
        }
    }

    // ---- Where it is.

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        Placement.Put(this, _place);
    }

    /// <summary>Once it is shown: one that is maximized can't be shown without taking focus.</summary>
    private void Restore()
    {
        if (_isRestored || WindowState == WindowState.Minimized)
        {
            // Started by Windows. The rest waits until the user comes.
            return;
        }

        _isRestored = true;
        _isMaximized = _place.IsMaximized;
        var before = All.FirstOrDefault(w => w.IsActive);
        _isRestoring = !ShowActivated;
        if (_place.IsFullScreen)
        {
            SetFullScreen(true);
        }
        else if (_isMaximized)
        {
            WindowState = WindowState.Maximized;
        }

        if (_isRestoring && before is not null && !before.IsActive)
        {
            // Windows brings a window to the front when it is maximized.
            before.Activate();
        }

        _isRestoring = false;
        if (_main is null)
        {
            OnConversationsChanged();
        }
    }

    /// <summary>Shows the main window. Quietly, it is only on the taskbar, or in the notification area when it can stay there.</summary>
    public void ShowFirst(bool isQuiet)
    {
        if (!isQuiet)
        {
            Show();
            return;
        }

        (ShowActivated, WindowState) = (false, WindowState.Minimized);
        Show();
        if (_app.Preferences.KeepsRunning && _outside?.HasIcon == true)
        {
            Hide();
        }
    }

    /// <summary>The whole of the screen that the window is on, without a title and over the taskbar.</summary>
    private void SetFullScreen(bool isFull)
    {
        _isChangingState = true;
        _isFullScreen = isFull;

        // From normal, or Windows leaves room for the taskbar.
        WindowState = WindowState.Normal;
        WindowStyle = isFull ? WindowStyle.None : WindowStyle.SingleBorderWindow;
        ResizeMode = isFull ? ResizeMode.NoResize : ResizeMode.CanResize;
        if (isFull || _isMaximized)
        {
            WindowState = WindowState.Maximized;
        }

        _isChangingState = false;
    }

    protected override void OnStateChanged(EventArgs e)
    {
        base.OnStateChanged(e);
        if (!_isRestored && IsLoaded && !_isChangingState && WindowState != WindowState.Minimized)
        {
            ShowActivated = true;
            Restore();
            return;
        }

        if (!_isChangingState && !_isFullScreen && WindowState != WindowState.Minimized)
        {
            _isMaximized = WindowState == WindowState.Maximized;
        }
    }

    /// <summary>The window of the dialog or message that has to be answered first, or null.</summary>
    private static nint? Blocking
    {
        get
        {
            var all = Application.Current.Windows.OfType<Window>().Where(w => w.IsVisible)
                .Select(w => new System.Windows.Interop.WindowInteropHelper(w).Handle).Where(h => h != 0).ToList();
            if (all.TrueForAll(Native.IsWindowEnabled))
            {
                return null;
            }

            // A message belongs to a window that it turned off, and isn't one of ours.
            var last = all.Select(Native.GetLastActivePopup).LastOrDefault(Native.IsWindowEnabled);
            return last != 0 ? last : null;
        }
    }

    /// <summary>Shows the window and brings it to the front.</summary>
    private void ComeBack()
    {
        if (Blocking is { } dialog)
        {
            // Windows gives a window no keys while a dialog waits for an answer.
            _ = Native.SetForegroundWindow(dialog);
            return;
        }

        Show();
        if (WindowState == WindowState.Minimized)
        {
            WindowState = _isFullScreen || _isMaximized ? WindowState.Maximized : WindowState.Normal;
        }

        Activate();
    }

    /// <summary>Notes where the windows are, for the next time.</summary>
    public void KeepPlaces()
    {
        foreach (var window in All)
        {
            window.KeepPlace();
        }
    }

    private void KeepPlace()
    {
        _panes.ForEach(p => p.Box.KeepDraft());
        if (!_isRestored)
        {
            return;
        }

        Placement.Keep(this, _place);
        (_place.IsMaximized, _place.IsFullScreen) = (_isMaximized, _isFullScreen);
    }

    private bool _isAskingToExit;

    /// <summary>Exits, unless the user wants to be asked and says no.</summary>
    internal async Task AskToExitAsync(Func<bool>? ask = null, Action? front = null)
    {
        if (_isAskingToExit)
        {
            if (front is not null)
            {
                front();
            }
            else
            {
                var owner = new System.Windows.Interop.WindowInteropHelper(this).Handle;
                _ = Native.SetForegroundWindow(Native.GetLastActivePopup(owner));
            }

            return;
        }

        _isAskingToExit = true;
        try
        {
            if (ask?.Invoke() ?? (!_app.Preferences.AsksBeforeExit || !_app.Networks.Any(n => n.IsConnected)
                || MessageBox.Show(this, "You are still connected. Exit AppleCat?", "AppleCat", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes))
            {
                await ExitAsync();
            }
        }
        finally
        {
            _isAskingToExit = false;
        }
    }

    /// <summary>Looks for a newer AppleCat because the user asked, and shows it or says that there is none.</summary>
    private async Task CheckForUpdatesAsync()
    {
        var updater = Main._updater!;
        Announce("Checking for updates");
        if (await updater.CheckAsync() is { } problem)
        {
            Announce(problem);
        }
        else if (updater.Found is not { } found)
        {
            Announce(updater.NoneNewer);
        }
        else if (IsVisible)
        {
            ShowUpdate(found);
        }
    }

    private void ShowUpdate(Release found) => new UpdateWindow(this, _app, Main._updater!, found,
        Install, Main.LeaveOnceAsync, StartsAgain).ShowDialog();

    /// <summary>Whether the installer can start AppleCat again: it can't tell it to use another data folder.</summary>
    private bool StartsAgain => _folder == Program.Read([]).Folder;

    private void Install(string setup) => Updater.Install(setup, StartsAgain);

    internal void RememberWindow(Dialog window)
    {
        var open = Main._separate;
        open.Add(window);
        window.Closed += (_, _) => open.Remove(window);
    }

    private void CloseSeparate()
    {
        foreach (var window in Main._separate.ToList())
        {
            window.Close();
        }
    }

    internal void CloseWindows()
    {
        CloseSeparate();
        foreach (var window in OwnedWindows.OfType<Window>().ToList())
        {
            window.Close();
        }
    }

    private const string StillRunning = "AppleCat is still running, in the notification area";
    private bool _toldWhere;

    internal bool MayHide(bool hasIcon, Action<string> notify)
    {
        if (!hasIcon)
        {
            WindowState = WindowState.Minimized;
            Announce("AppleCat minimized because Windows couldn't show the icon in the notification area");
            return false;
        }

        if (!_toldWhere)
        {
            _toldWhere = true;
            notify(StillRunning);
        }

        return true;
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (Main._isExiting)
        {
            return;
        }

        KeepPlaces();
        _app.SaveSoon();
        if (_main is not null)
        {
            return;
        }

        e.Cancel = true;
        if (_app.Preferences.KeepsRunning)
        {
            Dispatcher.BeginInvoke(() =>
            {
                CloseWindows();
                if (_outside is null || !MayHide(_outside.HasIcon, _outside.StillRunning))
                {
                    return;
                }

                Hide();
                _app.IsActive &= _own.Any(w => w.IsActive);
                Announce(_own.Count > 0 ? "Main window closed" : StillRunning);
            });
        }
        else
        {
            // Once this is over: a window can't be hidden while it is closing.
            Dispatcher.BeginInvoke(() => _ = AskToExitAsync());
        }
    }
}
