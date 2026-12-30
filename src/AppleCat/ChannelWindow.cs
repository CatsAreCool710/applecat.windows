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
using System.Windows.Controls;
using AppleCat.Core;
using AppleCat.Irc.Session;

namespace AppleCat;

/// <summary>For running a channel: its topic and modes, its bans and other lists, and what to do about someone.</summary>
internal sealed class ChannelWindow : Dialog
{
    /// <summary>What a ban can go by, in the order of <see cref="Irc.Protocol.BanKind"/>.</summary>
    internal static readonly string[] BanKinds = ["Host", "Nick", "User and host", "Domain", "Account", "User and domain", "Chosen parts"];

    private static readonly (char Mode, string Label)[] Switches =
    [
        ('i', "_Invite only"), ('m', "_Moderated (only ops and voiced can talk)"), ('n', "_No messages from outside"), ('t', "Only ops change the t_opic"), ('s', "_Secret (not in channel lists)"),
    ];

    private readonly Conversation _channel;
    private readonly Dictionary<char, CheckBox> _switches = [];

    /// <summary>What the server said last, to tell what the user changed since.</summary>
    private readonly Dictionary<char, string> _known = [];
    /// <summary>An entry of a list, with who added it and when, if the server tells.</summary>
    private sealed record ListRow(ChannelListEntry Entry)
    {
        public override string ToString() => Entry.Mask + (Entry.SetBy is { Length: > 0 } by ? $", by {by.Split('!')[0]}" : "") + (Entry.SetAt is { } at ? $", {Wording.Moment(at)}" : "");
    }

    private readonly TextBox _key;
    private readonly TextBox _limit;
    private readonly ComboBox _kind;
    private readonly List<(char Mode, string Name)> _kinds;
    private readonly RowList _entries = new("Entries") { Empty = "No entries", Height = 180 };
    private readonly Button _remove;
    private readonly TextBox _topic;
    private string _knownTopic;
    private readonly List<Button> _onUsers = [];
    private Button _invite = null!;

    /// <summary>What only operators can use.</summary>
    private readonly List<UIElement> _forOperators = [];
    private bool _isCheckWaiting;

    public ChannelWindow(Window owner, Conversation channel, string? nick = null)
        : base(owner, $"Channel tools: {channel.Name}", canResize: true)
    {
        Size(720, 560);
        _channel = channel;
        var form = new Form();
        _knownTopic = channel.FormattedTopic;
        _topic = form.AddText("Topi_c", _knownTopic, hasLines: true);
        _topic.AcceptsReturn = false;
        _topic.TextWrapping = TextWrapping.Wrap;
        var setTopic = MakeButton("Set to_pic", SetTopic);
        setTopic.HorizontalAlignment = HorizontalAlignment.Left;
        setTopic.Margin = new Thickness(0, 0, 0, 12);
        form.Children.Add(setTopic);
        foreach (var (mode, label) in Switches)
        {
            _switches[mode] = form.AddCheck(label, false);
        }

        _key = form.AddText("_Key (blank for none)", "");
        _limit = form.AddText("User _limit (blank for none)", "");
        var apply = MakeButton("_Apply modes", Apply);
        apply.HorizontalAlignment = HorizontalAlignment.Left;
        apply.Margin = new Thickness(0, 0, 0, 12);
        form.Children.Add(apply);

        var rules = channel.Network.Rules;
        _kinds = [('b', "Bans")];
        foreach (var kind in new[] { ('e', "Ban exceptions"), ('I', "Invite exceptions"), ('q', "Mutes") })
        {
            if (rules.ListModes.Contains(kind.Item1, StringComparison.Ordinal))
            {
                _kinds.Add(kind);
            }
        }

        var lists = new Form();
        _kind = lists.AddChoice("_List", _kinds.Select(k => k.Name), 0);
        _kind.SelectionChanged += (_, _) => Load();
        lists.Add("_Entries", _entries);
        var add = MakeButton("_Add…", Add);
        _remove = MakeButton("_Remove", Remove);
        lists.Children.Add(Row(add, _remove));

        var pages = new Pages("Categories");
        pages.Add("Topic and modes", form);
        pages.Add("Bans and other lists", lists);
        pages.Add("Users", Users(nick));
        Fill(pages, MakeButton("Close", Close, isCancel: true));
        // Anyone may change the topic of a channel without +t.
        _forOperators.AddRange([.. _switches.Values, _key, _limit, apply, add, _remove, .. _onUsers]);
        _forOperators.ForEach(c => c.LostKeyboardFocus += (_, _) => CheckSoon());
        Allow();

        if (nick is not null)
        {
            pages.Select(2);
        }

        channel.RulesChanged += Refresh;
        channel.PropertyChanged += OnChannelChanged;
        channel.People.CollectionChanged += OnPeopleChanged;
        Closed += (_, _) =>
        {
            channel.RulesChanged -= Refresh;
            channel.PropertyChanged -= OnChannelChanged;
            channel.People.CollectionChanged -= OnPeopleChanged;
        };
        Loaded += (_, _) =>
        {
            Refresh();
            _ = channel.Network.AskModesAsync(channel);
            Load();
            pages.FocusName();
        };
    }

    /// <summary>Sends the topic with its colors, when it was changed.</summary>
    private void SetTopic()
    {
        var topic = _topic.Text.Trim();
        if (topic == _channel.FormattedTopic.Trim())
        {
            _channel.Network.App.Announcer.Answer("The topic is the same as before");
            return;
        }

        _ = _channel.Network.SetTopicAsync(_channel.Name, topic);
    }

    private void OnChannelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is "" or nameof(Conversation.Topic))
        {
            // What the user is writing stays.
            var now = _channel.FormattedTopic;
            if (_topic.Text == _knownTopic && now != _knownTopic)
            {
                _topic.Text = now;
            }

            _knownTopic = now;
        }
    }

    private void OnPeopleChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e) => CheckSoon();

    /// <summary>Someone with another status leaves the list and comes back into it, so it is only looked at after that, and once for many.</summary>
    private void CheckSoon()
    {
        if (!_isCheckWaiting)
        {
            _isCheckWaiting = true;
            Dispatcher.BeginInvoke(() =>
            {
                _isCheckWaiting = false;
                Allow();
            });
        }
    }

    private void Allow()
    {
        var isOperator = _channel.IsOperator;
        foreach (var control in _forOperators)
        {
            // Focus would be gone from one that is turned off, so that waits until the user leaves it.
            control.IsEnabled = isOperator || (control == _invite && !_channel.HasMode('i')) || control.IsKeyboardFocusWithin;
        }
    }

    private static WrapPanel Row(params Button[] buttons)
    {
        var row = new WrapPanel { Margin = new Thickness(0, 0, 0, 12) };
        foreach (var button in buttons)
        {
            button.Margin = new Thickness(0, 0, 8, 4);
            row.Children.Add(button);
        }

        return row;
    }

    /// <summary>What operators do to someone. It all goes through the commands, which say what came of it.</summary>
    private Form Users(string? who)
    {
        var f = new Form();
        var nick = f.AddText("_Nick or mask", who ?? "");
        var reason = f.AddText("_Reason (blank for default)", "");
        var app = _channel.Network.App;
        var by = f.AddChoice("Ban b_y", BanKinds, (int)_channel.Network.Preferences.BanType);
        var time = f.AddText("T_ime, such as 30 for minutes, 2h or 1d (blank for good)", "");
        string[] kinds = ["-host", "-nick", "-user", "-domain", "-account", "-normal", "-custom"];
        void Do(string command, bool hasOptions, bool hasReason, bool canBeMask = false)
        {
            var name = nick.Text.Trim();
            if (Field.Word(name) is not null || (!canBeMask && name.IndexOfAny(['!', '@', '*']) >= 0))
            {
                Refuse(canBeMask ? "Type a nick or a mask, such as *!*@host." : "Type a nick.", nick);
                return;
            }

            if (hasOptions && ServerBans.WhyNotTime(time.Text) is { } problem)
            {
                Refuse(problem + ".", time);
                return;
            }

            var options = hasOptions ? $"{kinds[Math.Max(0, by.SelectedIndex)]} {(time.Text.Trim() is { Length: > 0 } t ? $"-time {t} " : "")}" : "";
            _ = Commands.RunOwnAsync(app, _channel, command, $"{options}{name}{(hasReason ? " " + reason.Text.Trim() : "")}".TrimEnd());
        }

        _onUsers.AddRange(
        [
            MakeButton("_Kick", () => Do("kick", false, true)), MakeButton("_Ban", () => Do("ban", true, false, canBeMask: true)),
            MakeButton("Kick _and ban", () => Do("kickban", true, true)), MakeButton("_Mute", () => Do("mute", true, false, canBeMask: true)),
            MakeButton("_Unban", () => Do("unban", false, false, canBeMask: true)), MakeButton("Unmut_e", () => Do("unmute", false, false, canBeMask: true)),
            MakeButton("_Op", () => Do("op", false, false)), MakeButton("_Deop", () => Do("deop", false, false)),
            MakeButton("_Voice", () => Do("voice", false, false)), MakeButton("Devoi_ce", () => Do("devoice", false, false)),
            _invite = MakeButton("Invi_te", () => Do("invite", false, false)),
        ]);
        f.Children.Add(Row([.. _onUsers]));
        return f;
    }

    private char Kind => _kinds[Math.Max(0, _kind.SelectedIndex)].Mode;

    private void Load()
    {
        Refresh();
        _ = _channel.Network.AskListAsync(_channel, Kind);
    }

    private void Refresh()
    {
        Allow();
        foreach (var (mode, box) in _switches)
        {
            var now = _channel.HasMode(mode);
            if (box.IsChecked == (_known.GetValueOrDefault(mode, "") == "on"))
            {
                box.IsChecked = now;
            }

            _known[mode] = now ? "on" : "";
        }

        // What the user changed and didn't apply yet stays.
        foreach (var (mode, box) in new[] { ('k', _key), ('l', _limit) })
        {
            var now = _channel.ModeValue(mode) ?? "";
            if (box.Text == _known.GetValueOrDefault(mode, "") && box.Text != now)
            {
                box.Text = now;
            }

            _known[mode] = now;
        }

        var masks = _channel.EntriesOf(Kind).Select(e => new ListRow(e)).ToList();
        if (!masks.SequenceEqual(_entries.Rows<ListRow>()))
        {
            _entries.Refill(masks, m => (Kind, m.Entry.Mask));
            _channel.Network.App.Announcer.Answer(Wording.Count(masks.Count, "entry", "entries"));
        }
    }

    private void Apply()
    {
        var limit = _limit.Text.Trim();
        if (limit.Length > 0 && !(int.TryParse(limit, out var users) && users > 0))
        {
            Refuse("The limit is a number, such as 50.", _limit);
            return;
        }

        if (_key.Text.Any(char.IsWhiteSpace))
        {
            Refuse("A key can't have spaces.", _key);
            return;
        }

        _ = _channel.Network.SetModesAsync(_channel, _switches.ToDictionary(s => s.Key, s => s.Value.IsChecked == true), _key.Text, limit);
    }

    private async void Add()
    {
        if (AskWindow.For(this, "Add to " + _kinds[Math.Max(0, _kind.SelectedIndex)].Name.ToLowerInvariant(), "_Nick or mask",
            whyNot: m => m.Length == 0 || m.Any(char.IsWhiteSpace) ? "Type a nick or a mask, such as *!*@host" : null)?.Trim() is { } mask)
        {
            if (Kind is var kind and ('e' or 'I'))
            {
                await AddExceptionAsync(kind, mask);
                await _channel.Network.AskListAsync(_channel, kind);
                return;
            }

            _ = _channel.Network.ChangeListAsync(_channel, Kind, mask.IndexOfAny(['!', '@', '*', '$', '~', ':']) < 0 ? mask + "!*@*" : mask, isAdded: true);
        }
    }

    internal Task<bool> AddExceptionAsync(char kind, string mask) =>
        Commands.RunOwnAsync(_channel.Network.App, _channel, kind == 'e' ? "exceptions" : "invites", $"add {_channel.Name} {mask}");

    private void Remove()
    {
        if (_entries.SelectedItem is ListRow row)
        {
            _ = _channel.Network.ChangeListAsync(_channel, Kind, row.Entry.Mask, isAdded: false);
        }
        else
        {
            _channel.Network.App.Announcer.Answer("Nothing selected");
        }
    }
}
