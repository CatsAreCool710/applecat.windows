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

using System.Collections.Immutable;
using System.Windows;
using System.Windows.Controls;
using AppleCat.Core;

namespace AppleCat;

/// <summary>Every mention of the user, or every link, from all conversations. Enter goes to a mention, and opens a link.</summary>
internal sealed class FoundWindow : Dialog
{
    /// <summary>The mention that was gone to last, so that the next time starts there.</summary>
    private static FoundLine? _last;

    private readonly ChatApp _app;
    private readonly Conversation? _here;
    private readonly bool _isLinks;
    private readonly TextBox _filter;
    private readonly ComboBox? _where;
    private readonly RowList _list;
    private ImmutableArray<FoundLine> _mentions = [];
    private ImmutableArray<FoundLink> _links = [];

    internal FoundWindow(Window? owner, ChatApp app, Conversation? here, bool isLinks)
        : base(owner, isLinks ? "Links" : "Mentions of you", canResize: true)
    {
        Size(760, 560);
        (_app, _here, _isLinks) = (app, here, isLinks);
        var form = new Form();
        _filter = form.AddText("_Filter", "");
        if (isLinks && here?.IsTalk == true)
        {
            _where = form.AddChoice("_In", [here.Title, "Everywhere"], 0);
            _where.SelectionChanged += async (_, _) =>
            {
                if (await LoadAsync())
                {
                    _app.Announcer.Answer(Count);
                }
            };
        }

        Closed += (_, _) => _search++;
        _list = new RowList(Title) { MinHeight = 200 };
        _list.Chosen += _ => Use(isOpened: _isLinks);
        _list.ContextMenu = ChatWindow.MakeContextMenu(_list, FillMenu);
        _filter.TextChanged += (_, _) => Refresh();
        WhenTypingPauses(_filter, () => _app.Announcer.Answer(Count));
        Button[] buttons = isLinks
            ? [MakeButton("_Open link", () => Use(isOpened: true)), MakeButton("_Go to message", () => Use(isOpened: false)), MakeButton("_Copy link", Copy), MakeButton("Close", Close, isCancel: true)]
            : [MakeButton("_Go to message", () => Use(isOpened: false)), MakeButton("_Copy message", Copy), MakeButton("Close", Close, isCancel: true)];
        Fill(WithList(form, _list, new Border()), buttons);
        Loaded += (_, _) => _list.FocusRow(_list.Rows<Hit>().FirstOrDefault(h => h.Found == _last) ?? _list.Rows<object>().FirstOrDefault());
    }

    /// <summary>The message to go to.</summary>
    public event Action<FoundLine>? Opened;

    /// <summary>A link to open, and the conversation and network that it is from.</summary>
    public event Action<FoundLink>? LinkOpened;

    /// <summary>Filled before it is shown, so that focus has a row to go to.</summary>
    public static async Task<FoundWindow> MakeAsync(Window? owner, ChatApp app, Conversation? here, bool isLinks)
    {
        var made = new FoundWindow(owner, app, here, isLinks);
        await made.LoadAsync();
        return made;
    }

    private string Count => Wording.Count(_list.Items.Count, _isLinks ? "link" : "mention", _isLinks ? "links" : "mentions");

    public bool IsEmpty => _list.Items.Count == 0;

    internal Func<Conversation?, Task<ImmutableArray<FoundLink>>>? ReadLinks { get; init; }

    private int _search;

    private async Task<bool> LoadAsync()
    {
        var search = ++_search;
        if (_isLinks)
        {
            var where = _where?.SelectedIndex == 0 ? _here : null;
            _links = [];
            Refresh();
            _list.Empty = "Loading links";
            var links = await (ReadLinks?.Invoke(where) ?? _app.Finding.LinksAsync(where));
            if (search != _search)
            {
                return false;
            }

            _links = links;
        }
        else
        {
            _mentions = await _app.Finding.MentionsAsync();
        }

        Refresh();
        return true;
    }

    private void Refresh()
    {
        // Two networks can both have a #cats.
        var networks = _app.Networks.Count > 1 ? _app.Networks.ToDictionary(n => n.Config.Id, n => n.Title) : [];
        var words = _filter.Text.Trim();
        _list.Empty = words.Length > 0 ? "Nothing found" : _isLinks ? "No links" : "No mentions";
        bool Fits(object row) => words.Length == 0 || row.ToString()!.Contains(words, StringComparison.CurrentCultureIgnoreCase);
        Hit HitOf(FoundLine found) => new(found, true, networks.GetValueOrDefault(found.NetworkId, ""));
        if (_isLinks)
        {
            var hasPlace = _where?.SelectedIndex != 0;
            _list.Refill([.. _links.Select((l, i) => new LinkRow(l, hasPlace ? HitOf(l.Message).Place : "", i)).Where(Fits)], r => r.Number);
        }
        else
        {
            _list.Refill([.. _mentions.Select(HitOf).Where(Fits)], h => h.Found);
        }
    }

    private void Use(bool isOpened)
    {
        if (isOpened && _list.SelectedItem is LinkRow row)
        {
            LinkOpened?.Invoke(row.Link);
        }
        else if (((_list.SelectedItem as Hit)?.Found ?? (_list.SelectedItem as LinkRow)?.Link.Message) is { } message)
        {
            _last = _isLinks ? _last : message;
            Opened?.Invoke(message);
        }
    }

    private void Copy()
    {
        if (_list.SelectedItem is LinkRow row)
        {
            Clipboards.Copy(_app, row.Link.Target, "Copied " + Wording.Shorten(row.Link.Target, 100));
        }
        else if (_list.SelectedItem is Hit hit)
        {
            Clipboards.Copy(_app, hit.ToString(), "Copied");
        }
    }

    private void FillMenu(ContextMenu menu)
    {
        if (_list.SelectedItem is null)
        {
            return;
        }

        if (_isLinks)
        {
            menu.Items.Add(ChatWindow.Item("_Open link", () => Use(isOpened: true)));
        }

        menu.Items.Add(ChatWindow.Item("_Go to message", () => Use(isOpened: false)));
        menu.Items.Add(ChatWindow.Item(_isLinks ? "_Copy link" : "_Copy message", Copy));
    }

    private sealed record LinkRow(FoundLink Link, string Place, int Number)
    {
        public override string ToString() =>
            $"{Link.Target}, {Link.Message.Line.Sender}{(Place.Length > 0 ? $" in {Place}" : "")}, {Wording.Moment(Link.Message.Line.Time)}";
    }
}
