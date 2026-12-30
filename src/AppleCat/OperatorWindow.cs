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

/// <summary>What the operators of a network can do. The server decides who may, and answers in its window.</summary>
internal sealed class OperatorWindow : Dialog
{
    private readonly ChatApp _app;
    private readonly ChatNetwork _network;

    public OperatorWindow(Window owner, ChatApp app, Conversation where)
        : base(owner, $"IRCop tools: {where.Network.Title}", canResize: true)
    {
        Size(700, 520);
        (_app, _network) = (app, where.Network);
        var pages = new Pages("Categories");
        pages.Add("Operator login", Login());
        pages.Add("Users", Users(where));
        pages.Add("Server bans", Bans());
        pages.Add("Channels", Channels(where));
        pages.Add("Announcements", Announcements());
        pages.Add("Server notices", Notices());
        pages.Add("Server", Server());
        Fill(pages, MakeButton("Close", Close, isCancel: true));
        Loaded += (_, _) => pages.FocusName();
    }

    private void RunOwn(string name, string rest = "") => _ = Commands.RunOwnAsync(_app, _network.Server, name, rest);

    private void Run(string command) => _ = Commands.TypedAsync(_app, _network.Server, "/" + command);

    /// <summary>Asks first, showing what goes to the server.</summary>
    private void Ask(params string[] words)
    {
        var shown = string.Join(' ', words);
        if (ChoiceWindow.Agrees(this, $"Send this to the server?\n\n{shown}", "IRCop tools", "_Send"))
        {
            _ = SendAsync(words);
        }
    }

    internal async Task SendAsync(string[] words)
    {
        if (await _network.SendAsync(words[0], words[1..]))
        {
            _app.Announcer.Answer("Sent");
        }
    }

    /// <summary>What is in a field that has to have one word. Says so if it doesn't.</summary>
    private string? Word(TextBox box, string problem)
    {
        var text = box.Text.Trim();
        if (Field.Word(text) is null && text[0] != ':')
        {
            return text;
        }

        Refuse(problem, box);
        return null;
    }

    private static WrapPanel Buttons(params Button[] buttons)
    {
        var row = new WrapPanel { Margin = new Thickness(0, 0, 0, 12) };
        foreach (var button in buttons)
        {
            button.Margin = new Thickness(0, 0, 8, 4);
            row.Children.Add(button);
        }

        return row;
    }

    private Form Login()
    {
        var f = new Form();
        var name = f.AddText("Operator _name", "");
        var password = f.AddPassword("Pass_word", "");
        f.Children.Add(Buttons(MakeButton("_Log in", () =>
        {
            if (Word(name, "Type your operator name.") is not { } who)
            {
                return;
            }

            if (password.Password.Length == 0)
            {
                Refuse("Type your operator password.", password);
                return;
            }

            Run($"oper {who} {password.Password}");
            password.Clear();
        })));
        return f;
    }

    private Form Users(Conversation where)
    {
        var f = new Form();
        var nick = f.AddText("_Nick", where.Nick);
        var reason = f.AddText("_Reason", "");
        var channel = f.AddText("C_hannel", where.Kind == ConversationKind.Channel ? where.Name : "");
        var newNick = f.AddText("New n_ick", "");
        void With(Action<string> act)
        {
            if (Word(nick, "Type a nick.") is { } who)
            {
                act(who);
            }
        }

        void InChannel(Action<string, string> act) => With(who =>
        {
            if (_network.Rules.ReadChannelName(channel.Text.Trim()) is { } room)
            {
                act(who, room);
            }
            else
            {
                Refuse("Type a channel.", channel);
            }
        });
        f.Children.Add(Buttons(
            MakeButton("_Whois", () => With(who => RunOwn("whois", who))),
            MakeButton("_Disconnect (kill)…", () => With(who => Ask("KILL", who, reason.Text.Trim() is { Length: > 0 } why ? why : "No reason given"))),
            MakeButton("Make _join…", () => InChannel((who, room) => Ask("SAJOIN", who, room))),
            MakeButton("Make _leave…", () => InChannel((who, room) => Ask(reason.Text.Trim() is { Length: > 0 } why ? ["SAPART", who, room, why] : ["SAPART", who, room]))),
            MakeButton("Chan_ge nick…", () => With(who =>
            {
                if (Word(newNick, "Type the new nick.") is { } wanted)
                {
                    Ask("SANICK", who, wanted);
                }
            }))));
        return f;
    }

    private Form Bans()
    {
        var f = new Form();
        var kinds = ServerBans.KindsOf(_network.ServerProgram);
        var kind = f.AddChoice("_Type", kinds.Select(ServerBans.NameOf), 0);
        var target = f.AddText("_Address or nick, such as *@example.com", "");
        var time = f.AddText("Ti_me, such as 30 for minutes, 2h or 1d (blank for good)", "");
        var reason = f.AddText("_Reason", "");
        f.Children.Add(Buttons(
            MakeButton("_Ban…", () =>
            {
                if (Word(target, "Type an address or nick.") is not { } whom)
                {
                    return;
                }

                if (ServerBans.WhyNotTime(time.Text) is { } problem)
                {
                    Refuse(problem + ".", time);
                    return;
                }

                Ask([.. ServerBans.Add(kinds[Math.Max(0, kind.SelectedIndex)], _network.ServerProgram, whom, time.Text, reason.Text)]);
            }),
            MakeButton("Remo_ve ban…", () =>
            {
                if (Word(target, "Type an address or nick.") is { } whom)
                {
                    Ask([.. ServerBans.Remove(kinds[Math.Max(0, kind.SelectedIndex)], _network.ServerProgram, whom)]);
                }
            })));
        return f;
    }

    private Form Channels(Conversation where)
    {
        var f = new Form();
        var channel = f.AddText("C_hannel", where.Kind == ConversationKind.Channel ? where.Name : "");
        var modes = f.AddText("_Modes, such as +o ann", "");
        f.Children.Add(Buttons(MakeButton("_Set modes…", () =>
        {
            var words = modes.Text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (_network.Rules.ReadChannelName(channel.Text.Trim()) is not { } room)
            {
                Refuse("Type a channel.", channel);
            }
            else if (words.Length == 0)
            {
                Refuse("Type the modes.", modes);
            }
            else
            {
                Ask(["SAMODE", room, .. words]);
            }
        })));
        return f;
    }

    private Form Announcements()
    {
        var f = new Form();
        string[] commands = ["WALLOPS", "GLOBOPS", "LOCOPS", "OPERWALL"];
        var kind = f.AddChoice("_To", ["Users who get wallops", "All operators (globops)", "This server's operators (locops)", "All operators (operwall)"], 0);
        var text = f.AddText("_Message", "");
        f.Children.Add(Buttons(MakeButton("_Send…", () =>
        {
            if (text.Text.Trim() is { Length: > 0 } message)
            {
                Ask(commands[Math.Max(0, kind.SelectedIndex)], message);
            }
            else
            {
                Refuse("Type a message.", text);
            }
        })));
        return f;
    }

    /// <summary>Where each kind of notice goes. What is chosen counts at once.</summary>
    private Form Notices()
    {
        var f = new Form();
        f.AddNote("What the server tells its operators can be sorted. A kind can have a window of its own, or be hidden.");
        const string Keys = "unksofrhlt";
        foreach (var (at, kind) in ServerNotices.Kinds.Index())
        {
            var name = ServerNotices.NameOf(kind);
            var letter = name.IndexOf(Keys[at], StringComparison.OrdinalIgnoreCase);
            var choice = f.AddChoice(name.Insert(Math.Max(0, letter), "_"), ["Status window", "A window of its own", "Hidden"], (int)_app.Preferences.NoticePlaces.GetValueOrDefault(kind));
            choice.SelectionChanged += (_, _) =>
            {
                _app.Preferences.NoticePlaces[kind] = (NoticePlace)Math.Max(0, choice.SelectedIndex);
                _app.SaveSoon();
            };
        }

        return f;
    }

    private Form Server()
    {
        var f = new Form();
        f.AddNote("The answers come in the Status window.");
        f.Children.Add(Buttons(
            MakeButton("Who _runs it", () => RunOwn("admin")), MakeButton("_Program", () => RunOwn("info")), MakeButton("_Uptime", () => RunOwn("uptime")),
            MakeButton("_Links", () => RunOwn("links")), MakeButton("_Map", () => RunOwn("map"))));
        var letter = f.AddText("_Statistics letter, such as u or k", "");
        f.Children.Add(Buttons(
            MakeButton("Show statisti_cs", () =>
            {
                if (Word(letter, "Type a letter.") is { } which)
                {
                    RunOwn("stats", which);
                }
            }),
            MakeButton("R_ead the server's settings again…", () => Ask("REHASH"))));
        return f;
    }
}
