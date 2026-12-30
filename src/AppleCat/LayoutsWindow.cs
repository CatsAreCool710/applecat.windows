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

/// <summary>The saved layouts: the numbers and pins of the conversations, and which have a window of their own.</summary>
internal sealed class LayoutsWindow : Dialog
{
    private readonly Layouts _layouts;
    private readonly Action<string> _say;
    private readonly RowList _list = new("Layouts") { Height = 220 };

    internal LayoutsWindow(Window owner, ChatApp app)
        : base(owner, "Layouts")
    {
        (_layouts, _say) = (app.Layouts, app.Announcer.Answer);
        var form = new Form();
        form.Add("Saved _layouts", _list);
        form.Children.Add(new WrapPanel
        {
            Children =
            {
                MakeButton("_Use", Use), MakeButton("_Save as…", Save), MakeButton("_Remove", Remove),
                MakeButton("_Keep all numbers", () =>
                {
                    _layouts.KeepNumbers();
                    _say("Every buffer keeps its number");
                }),
                MakeButton("_Number as in the list", () =>
                {
                    _layouts.FreeNumbers();
                    _say("Buffers are numbered as in the list");
                }),
            },
        });
        form.AddNote("A layout has the numbers of the buffers, their pins and their order, which have a window of their own, and which are beside each other. Pins that your bouncer keeps for all your programs aren't changed by it.");
        _list.Chosen += _ => Use();
        Refresh();
        Fill(form, MakeButton("Close", Close, isCancel: true));
        Loaded += (_, _) => _list.FocusRow(_list.Rows<object>().FirstOrDefault());
    }

    private void Refresh() => _list.Refill([.. _layouts.Names], n => n);

    private string? Selected()
    {
        if (_list.SelectedItem is string name)
        {
            return name;
        }

        _say("Nothing selected");
        return null;
    }

    private void Use()
    {
        if (Selected() is { } name)
        {
            // Windows open for it, which would come before this one.
            Close();
            _layouts.Use(name);
            _say("Layout " + name);
        }
    }

    private void Save()
    {
        if (AskWindow.For(this, "Save layout", "_Name", _list.SelectedItem as string ?? "", t => t.Length == 0 ? "Type a name" : null)?.Trim() is { Length: > 0 } name
            && (!_layouts.Has(name)
                || MessageBox.Show(this, $"There is a layout {name} already. Replace it?", Title, MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes))
        {
            _layouts.Save(name);
            Refresh();
            _say($"Layout {name} saved");
        }
    }

    private void Remove()
    {
        if (Selected() is { } name && AgreesToRemove($"Remove the layout {name}?"))
        {
            var removed = _layouts.Remove(name);
            Refresh();
            _say(removed ? $"Layout {name} removed" : $"Layout {name} is gone already");
        }
    }
}
