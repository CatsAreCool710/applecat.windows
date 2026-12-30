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
using System.Windows.Controls;
using AppleCat.Core;

namespace AppleCat;

/// <summary>The messages that the user kept. Enter goes to one, as long as the history has it.</summary>
internal sealed class BookmarksWindow : Dialog
{
    private readonly ChatApp _app;
    private readonly TextBox _filter;
    private readonly RowList _list = new("Bookmarks") { Empty = "No bookmarks here. The menu of a message can add one", MinHeight = 200 };
    private ImmutableArray<Bookmark> _all = [];

    internal BookmarksWindow(System.Windows.Window? owner, ChatApp app)
        : base(owner, "Bookmarks", canResize: true)
    {
        Size(760, 560);
        _app = app;
        var form = new Form();
        _filter = form.AddText("_Filter", "");
        _filter.TextChanged += (_, _) => Refresh();
        WhenTypingPauses(_filter, () => _app.Announcer.Answer(Count));
        _list.Chosen += _ => GoTo();
        _list.ContextMenu = ChatWindow.MakeContextMenu(_list, FillMenu);
        Fill(
            WithList(form, _list, new Border()),
            MakeButton("_Go to message", GoTo),
            MakeButton("_Note…", ChangeNote),
            MakeButton("_Copy message", Copy),
            MakeButton("_Remove", Remove),
            MakeButton("Close", Close, isCancel: true));
        app.Bookmarks.Changed += OnChanged;
        Closed += (_, _) => app.Bookmarks.Changed -= OnChanged;
        Loaded += (_, _) => _list.FocusRow(_list.Rows<object>().FirstOrDefault());
    }

    /// <summary>The message to go to.</summary>
    public event Action<FoundLine>? Opened;

    public bool IsEmpty => _all.IsEmpty;

    private string Count => Wording.Count(_list.Items.Count, "bookmark", "bookmarks");

    public async Task LoadAsync()
    {
        _all = await _app.Bookmarks.ListAsync();
        Refresh();
    }

    private void OnChanged() => _ = Dispatcher.InvokeAsync(LoadAsync);

    private void Refresh()
    {
        var words = _filter.Text.Trim();
        _list.Refill([.. _all.Where(b => words.Length == 0 || b.ToString().Contains(words, StringComparison.CurrentCultureIgnoreCase))], b => b.Id);
    }

    private Bookmark? Selected()
    {
        if (_list.SelectedItem is Bookmark bookmark)
        {
            return bookmark;
        }

        _app.Announcer.Answer("Nothing selected");
        return null;
    }

    private void GoTo()
    {
        if (Selected() is { } bookmark)
        {
            Opened?.Invoke(bookmark.Found);
        }
    }

    private void ChangeNote()
    {
        if (Selected() is { } bookmark && AskWindow.For(this, "Note", "_Note (blank for none)", bookmark.Note) is { } note)
        {
            _app.Bookmarks.Note(bookmark, note);
        }
    }

    private void Copy()
    {
        if (Selected() is { } bookmark)
        {
            Clipboards.Copy(_app, bookmark.ToString(), "Copied");
        }
    }

    private void Remove()
    {
        if (Selected() is { } bookmark && AgreesToRemove($"Remove this bookmark?\n\n{bookmark}"))
        {
            _app.Bookmarks.Remove(bookmark);
            _app.Announcer.Answer("Bookmark removed");
        }
    }

    private void FillMenu(ContextMenu menu)
    {
        if (_list.SelectedItem is null)
        {
            return;
        }

        menu.Items.Add(ChatWindow.Item("_Go to message", GoTo));
        menu.Items.Add(ChatWindow.Item("_Note…", ChangeNote));
        menu.Items.Add(ChatWindow.Item("_Copy message", Copy));
        menu.Items.Add(ChatWindow.Item("_Remove", Remove));
    }
}
