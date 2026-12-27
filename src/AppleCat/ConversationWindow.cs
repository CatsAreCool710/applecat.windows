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
using System.Windows.Controls;
using AppleCat.Core;

namespace AppleCat;

/// <summary>The settings of one conversation.</summary>
internal sealed class ConversationWindow : Dialog
{
    private readonly Conversation _conversation;
    private readonly List<Action> _apply = [];
    private readonly List<(TextBox Text, Action<Levels> Keep)> _levels = [];
    private readonly Pages _pages;

    public ConversationWindow(Window owner, Conversation conversation)
        : base(owner, $"Settings of {conversation.Title}", canResize: true)
    {
        Size(760, 520);
        _conversation = conversation;
        _pages = new Pages("Settings");
        _pages.Add("Speech and alerts", Alerts());
        _pages.Add("Lines", Lines());
        if (conversation.IsTalk)
        {
            _pages.Add("History", History());
        }

        Fill(_pages, MakeButton("OK", Accept, isDefault: true), MakeButton("Cancel", () => { }, isCancel: true));
        Loaded += (_, _) => _pages.FocusName();
    }

    private void Choice(Form form, string label, string[] choices, int value, Action<int> keep)
    {
        var box = form.AddChoice(label, choices, value);
        _apply.Add(() =>
        {
            // Leave what wasn't touched, such as something that is off until a time.
            if (box.SelectedIndex != value)
            {
                keep(box.SelectedIndex);
            }
        });
    }

    private void Muted(Form form, string label, DateTimeOffset? until, Action<DateTimeOffset?> keep)
    {
        var now = DateTimeOffset.UtcNow;
        List<string> choices = ["On", "Off", "Off for 1 hour", "Off for 8 hours"];
        var value = until is null ? 0 : 1;
        if (until is { } time && time != DoNotDisturb.Always)
        {
            value = choices.Count;
            choices.Add("Off until " + Wording.Until(time, now));
        }

        Choice(form, label, [.. choices], value, v => keep(v switch
        {
            0 => null,
            1 => DoNotDisturb.Always,
            2 => DateTimeOffset.UtcNow.AddHours(1),
            _ => DateTimeOffset.UtcNow.AddHours(8),
        }));
    }

    private Form Alerts()
    {
        var (f, c) = (new Form(), _conversation);
        Choice(f, "_Speech", [c.Kind != ConversationKind.Window && c.Network.Config.Speech != SpeechChoice.Default ? $"As set for {c.Network.Title}" : "While it is open", "Always, also in the background", "Never, except mentions"], (int)c.Speech, v => c.Speech = (SpeechChoice)v);
        Muted(f, "S_ounds", c.SoundsMutedUntil, v => c.SoundsMutedUntil = v);
        Muted(f, "_Notifications", c.NotificationsMutedUntil, v => c.NotificationsMutedUntil = v);
        NoticeLevel[] levels = [NoticeLevel.Default, NoticeLevel.Everything, NoticeLevel.Mentions, NoticeLevel.Nothing];
        Choice(f, "_Which messages", [c.Kind != ConversationKind.Window && c.Network.Config.Notices != NoticeLevel.Default ? $"As set for {c.Network.Title}" : "As in the settings", "Everything", "Mentions only", "Nothing"], Array.IndexOf(levels, c.Notices), v => c.Notices = levels[v]);
        if (c.Kind == ConversationKind.Channel)
        {
            var words = f.AddText("_Highlight words here, besides those of the network and the settings, one on each line",
                string.Join(Environment.NewLine, c.MentionWords), hasLines: true);
            _apply.Add(() => c.MentionWords = SettingsWindow.Lines(words.Text));
        }

        return f;
    }

    private Form Lines()
    {
        var (f, c) = (new Form(), _conversation);
        if (c.Kind == ConversationKind.Channel)
        {
            var texts = f.AddText("_Hide messages with these texts, one on each line. With a * in it, a text is what the whole message is like. Mentions still show",
                string.Join(Environment.NewLine, c.Filters), hasLines: true);
            _apply.Add(() => c.Filters = SettingsWindow.Lines(texts.Text));
        }

        _levels.Add((LevelsWindow.AddField(this, f, "Lines that _aren't shown here", c.Hidden), v => c.Hidden = v));
        _levels.Add((LevelsWindow.AddField(this, f, "_Lines it takes besides its own", c.Levels), v => c.Levels = v));
        return f;
    }

    private Form History()
    {
        var (f, c) = (new Form(), _conversation);
        foreach (var (name, label) in new[] { ("history", "_Keep its messages on this computer"), ("log", "_Write it to a text file") })
        {
            var setting = Options.Here.First(s => s.Name == name);
            string[] choices = ["default", "on", "off"];
            Choice(f, label, ["As in the settings", "Yes", "No"], Array.IndexOf(choices, setting.Read(c)), v => setting.Write(c, choices[v]));
        }

        return f;
    }

    private void Accept()
    {
        foreach (var (text, keep) in _levels)
        {
            var levels = Levels.None;
            if (LevelText.Change(text.Text, ref levels) is not null)
            {
                _pages.GoTo(text);
                LevelsWindow.Check(this, text, out _);
                return;
            }

            _apply.Add(() => keep(levels));
        }

        _apply.ForEach(a => a());
        _conversation.Network.App.ApplyPreferences();
        DialogResult = true;
    }
}
