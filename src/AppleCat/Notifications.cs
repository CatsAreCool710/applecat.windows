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
using System.Security.Cryptography;
using System.Text;
using AppleCat.Core;
using Microsoft.Toolkit.Uwp.Notifications;
using Windows.UI.Notifications;

namespace AppleCat;

/// <summary>
/// The notifications of Windows: one for each conversation, with a box to reply in. They go away
/// once the conversation is read, and all of them when AppleCat ends.
/// </summary>
internal sealed class Notifications
{
    private readonly Dictionary<string, Alert> _shown = [];
    private bool _hasFailed;

    public Notifications() => Try(() => ToastNotificationManagerCompat.OnActivated += e =>
        System.Windows.Application.Current?.Dispatcher.BeginInvoke(() => Used(e)));

    /// <summary>One was opened, or one of its buttons pressed: what it was about, what to do, and what was typed.</summary>
    public event Action<Alert?, string, string>? Chosen;

    /// <summary>Shows it, or returns false when Windows can't.</summary>
    public bool Show(Alert alert, bool hasSeveralNetworks, bool popsUp)
    {
        var key = KeyOf(alert);
        try
        {
            var toast = new ToastContentBuilder().AddArgument("key", key).AddText(alert.Title).AddText(alert.Text)
                .AddAudio(new ToastAudio { Silent = true });
            if (hasSeveralNetworks && alert.Conversation.Kind != ConversationKind.Server)
            {
                toast.AddAttributionText(alert.Conversation.Network.Title);
            }

            if (alert.CanReply)
            {
                toast.AddInputTextBox("reply", "", "Reply")
                    .AddButton(new ToastButton().SetContent("Reply").AddArgument("do", "reply").SetTextBoxId("reply").SetBackgroundActivation());
            }

            if (alert.Conversation.IsTalk)
            {
                toast.AddButton(new ToastButton().SetContent("Mark as read").AddArgument("do", "read").SetBackgroundActivation())
                    .AddButton(new ToastButton().SetContent("Mute for 1 hour").AddArgument("do", "mute").SetBackgroundActivation());
            }

            toast.Show(t =>
            {
                (t.Tag, t.Group, t.SuppressPopup) = (key, "AppleCat", !popsUp);
            });
            _shown[key] = alert;
            return true;
        }
        catch (Exception e) when (IsOfWindows(e))
        {
            Failed(e);
            return false;
        }
    }

    /// <summary>What Windows says about showing ours, or null when it can't be asked.</summary>
    public static NotificationSetting? Allowed()
    {
        try
        {
            return ToastNotificationManagerCompat.CreateToastNotifier().Setting;
        }
        catch (Exception e) when (IsOfWindows(e))
        {
            return null;
        }
    }

    /// <summary>What stops them in Windows, or that nothing does.</summary>
    internal static string Describe(NotificationSetting? allowed) => allowed switch
    {
        NotificationSetting.Enabled => "Windows shows notifications of AppleCat",
        NotificationSetting.DisabledForApplication => "Windows has notifications of AppleCat turned off, in its settings under System, Notifications",
        NotificationSetting.DisabledForUser => "Windows has all notifications turned off, in its settings under System, Notifications",
        NotificationSetting.DisabledByGroupPolicy => "Whoever manages this computer has turned notifications off",
        _ => "Windows doesn't say whether it shows notifications of AppleCat",
    };

    /// <summary>Takes away those about what was read since.</summary>
    public void Clean(bool isActive)
    {
        // One that was tried out is about nothing that could be read.
        foreach (var (key, alert) in _shown.Where(s => s.Value.Kind != AlertKind.Test).ToList())
        {
            if (alert.Conversation.IsTalk ? alert.Conversation.Unread == 0 && alert.Kind != AlertKind.Reaction || isActive && alert.Conversation == alert.Conversation.Network.App.Current : isActive)
            {
                _shown.Remove(key);
                Try(() => ToastNotificationManagerCompat.History.Remove(key, "AppleCat"));
            }
        }
    }

    /// <summary>Takes away what Windows keeps for our notifications.</summary>
    public static void Forget()
    {
        try
        {
            ToastNotificationManagerCompat.Uninstall();
        }
#pragma warning disable CA1031 // Windows' own code. Whatever goes wrong there, nothing is lost.
        catch (Exception e)
#pragma warning restore CA1031
        {
            ErrorLog.Write(e);
        }
    }

    /// <summary>Takes all away. A portable copy leaves nothing in the registry either.</summary>
    public void End(bool isPortable)
    {
        if (_shown.Count > 0)
        {
            _shown.Clear();
            Try(ToastNotificationManagerCompat.History.Clear);
        }

        if (isPortable)
        {
            Forget();
        }
    }

    private void Used(ToastNotificationActivatedEventArgsCompat e)
    {
        var arguments = ToastArguments.Parse(e.Argument);
        var alert = arguments.TryGetValue("key", out var key) ? _shown.GetValueOrDefault(key) : null;
        if (key is not null)
        {
            _shown.Remove(key);
        }

        Chosen?.Invoke(alert, arguments.TryGetValue("do", out var what) ? what : "open", e.UserInput.TryGetValue("reply", out var reply) ? reply as string ?? "" : "");
    }

    /// <summary>Windows takes no more than 64 characters, and names can be longer.</summary>
    private static string KeyOf(Alert alert) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
        $"{alert.Conversation.Network.Config.Id}\n{alert.Conversation.Kind}\n{alert.Conversation.Name}\n{(alert.Conversation.IsTalk ? "" : alert.Kind)}")), 0, 16);

    private void Try(Action action)
    {
        try
        {
            action();
        }
        catch (Exception e) when (IsOfWindows(e))
        {
            Failed(e);
        }
    }

    private void Failed(Exception e)
    {
        if (!_hasFailed)
        {
            _hasFailed = true;
            ErrorLog.Write(e);
        }
    }

    private static bool IsOfWindows(Exception e) =>
        e is COMException or InvalidOperationException or UnauthorizedAccessException or IOException or ArgumentException or TypeLoadException or System.Security.SecurityException;
}
