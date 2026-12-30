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
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using AppleCat.Core;
using AppleCat.Core.Extensions;

namespace AppleCat;

/// <summary>
/// Asks before a script or plugin is removed, and what becomes of its data. Enter and Escape are both Cancel, since
/// what is deleted is gone.
/// </summary>
internal sealed class RemoveExtensionWindow : Dialog
{
    private bool _deletesData;

    internal RemoveExtensionWindow(Window? owner, ExtensionQuestion question)
        : base(owner, "Remove " + question.Data.Name)
    {
        var form = new Form();
        var note = form.AddNote(question.Text + ". What is deleted can't be brought back.");
        AutomationProperties.SetName(note, "Question");
        List<Button> buttons = [MakeButton(question.Delete is null ? "_" + question.Keep : question.Keep.Replace("keep", "_keep", StringComparison.Ordinal), () => Choose(false))];
        if (question.Delete is { } delete)
        {
            buttons.Add(MakeButton(delete.Replace("delete", "_delete", StringComparison.Ordinal), () => Choose(true)));
        }

        Fill(form, [.. buttons, MakeButton("Cancel", () => { }, isDefault: true, isCancel: true)]);
        Loaded += (_, _) => note.Focus();
    }

    private void Choose(bool deletesData)
    {
        _deletesData = deletesData;
        DialogResult = true;
    }

    /// <summary>Whether its data goes too, or null when it isn't removed.</summary>
    public static bool? For(Window owner, ExtensionQuestion question)
    {
        var window = new RemoveExtensionWindow(owner, question);
        return window.ShowDialog() == true ? window._deletesData : null;
    }
}

/// <summary>What scripts and plugins that were removed left behind, on a tab of the window for them, and how to delete it.</summary>
internal sealed class LeftBehindPage : Form
{
    private const string Named = "Left behind";

    /// <summary>So many are named in the question. The rest is only counted.</summary>
    private const int MostNamed = 10;

    private readonly ChatApp _app;
    private readonly RowList _list = new(Named) { Height = 260, SelectionMode = SelectionMode.Extended };
    private readonly TextBox _state;
    private readonly Button _delete;
    private readonly Button _deleteAll;

    public LeftBehindPage(ChatApp app)
    {
        _app = app;
        Asks = question => MessageBox.Show(Window.GetWindow(this)!, question, Named, MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes;
        Warns = problem => MessageBox.Show(Window.GetWindow(this)!, problem, Named, MessageBoxButton.OK, MessageBoxImage.Warning);
        Children.Add(_list);
        _state = AddNote("");
        _state.Margin = new Thickness(0, 8, 0, 0);
        AutomationProperties.SetName(_state, "About this list");
        _delete = Dialog.MakeButton("_Delete…", () => Delete(Chosen));
        _delete.Margin = new Thickness(0, 4, 0, 0);
        _deleteAll = Dialog.MakeButton("Delete _everything…", () => Delete(All));
        Children.Add(new WrapPanel { Children = { _delete, _deleteAll } });
        _list.SelectionChanged += (_, _) => EnableButtons();
        _list.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Delete && Chosen.Count > 0)
            {
                e.Handled = true;
                Delete(Chosen);
            }
        };
        _list.ContextMenu = ChatWindow.MakeContextMenu(_list, menu =>
        {
            if (Chosen.Count > 0)
            {
                menu.Items.Add(ChatWindow.Item("_Delete…", () => Delete(Chosen)));
            }

            if (All.Count > 0)
            {
                menu.Items.Add(ChatWindow.Item("Delete _everything…", () => Delete(All)));
            }
        });
    }

    /// <summary>Asks before anything is deleted. Tests answer by themselves.</summary>
    internal Func<string, bool> Asks { get; set; }

    /// <summary>Shows what went wrong.</summary>
    internal Action<string> Warns { get; set; }

    internal RowList List => _list;

    /// <summary>What is said about the list, which is why when it is empty.</summary>
    internal string State => _state.Text;

    private IReadOnlyList<string> Chosen => [.. _list.SelectedRows<Row>().Select(r => r.Data.Name)];

    private IReadOnlyList<string> All => [.. _list.Rows<Row>().Select(r => r.Data.Name)];

    /// <summary>Looks again at what there is.</summary>
    public void Refresh()
    {
        var found = _app.Extensions.LeftBehind();
        var (left, problem) = found;
        _list.Refill([.. left.Select(d => new Row(d))], r => r.Data.Name);

        // An empty list has no row to read, so its name says why.
        var nothing = problem is not null ? problem.TrimEnd('.') + "." : left.Count == 0 ? "Nothing is left behind by scripts and plugins that you removed." : "";
        AutomationProperties.SetName(_list, nothing.Length > 0 ? $"{Named}: {nothing}" : Named);
        _state.Text = nothing.Length > 0 ? nothing
            : "These belong to scripts and plugins that you removed. If you install one again, it has its settings and files again, unless you delete them here."
                + (found.Uncounted is { } uncounted ? $" {uncounted.TrimEnd('.')}." : "");
        EnableButtons();
    }

    private void EnableButtons()
    {
        var hadFocus = _delete.IsKeyboardFocused || _deleteAll.IsKeyboardFocused;
        _delete.IsEnabled = Chosen.Count > 0;
        _deleteAll.IsEnabled = _list.Items.Count > 0;
        if (hadFocus && Keyboard.FocusedElement is not Button { IsEnabled: true })
        {
            // Focus would be nowhere once the button is off.
            _list.FocusRow();
        }
    }

    private void Delete(IReadOnlyList<string> names)
    {
        // It can have changed since the list was filled, and what is asked has to be what is deleted.
        Refresh();
        List<ExtensionData> which = [.. _list.Rows<Row>().Select(r => r.Data).Where(d => names.Contains(d.Name, StringComparer.OrdinalIgnoreCase))];
        if (which.Count == 0)
        {
            _app.Announcer.Answer("That is gone already");
            return;
        }

        var title = which.Count == 1 ? $"what {which[0].Name} left behind" : $"what these {which.Count} left behind";
        var question = which.Count == 1 ? $"Delete {title}: {which[0].Words}? This can't be undone."
            : $"Delete {title}? This can't be undone.\n\n{string.Join('\n', which.Take(MostNamed).Select(d => $"{d.Name}: {d.Words}"))}{(which.Count > MostNamed ? $"\nAnd {which.Count - MostNamed} more" : "")}";
        if (!Asks(question))
        {
            return;
        }

        var problem = _app.Extensions.DeleteLeft(which);
        Refresh();
        if (problem is null)
        {
            _app.Announcer.Answer(which.Count == 1 ? $"Deleted {title}" : $"Deleted what {which.Count} scripts and plugins left behind");
        }
        else
        {
            Warns($"Not everything was deleted. {problem.TrimEnd('.')}.");
        }
    }

    private sealed record Row(ExtensionData Data)
    {
        public override string ToString() => $"{Data.Name}, {Data.Kind}: {Data.Words}"
            + (Data.RemovedAt is { } removed ? $", removed on {Wording.Day(removed)}" : Data.ChangedAt is { } changed ? $", last changed on {Wording.Day(changed)}" : "");
    }
}
