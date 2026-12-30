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

namespace AppleCat;

/// <summary>What some keys do: something from the menus, or a command.</summary>
/// <param name="Does">The name of an action, such as search, or a command with its slash. /bind takes the same.</param>
internal sealed record Shortcut(string Keys, string Does, string Name, AppAction? Action)
{
    public override string ToString() => $"{Name}: {KeyText.Shown(Keys)}";
}

/// <summary>The shortcuts while they are being changed.</summary>
internal sealed class ShortcutEdits(IReadOnlyList<AppAction> actions, Preferences preferences)
{
    /// <summary>The keys of actions that aren't the usual ones, by the names of those.</summary>
    public Dictionary<string, string> OfActions { get; } = new(preferences.Keys);

    /// <summary>Commands by their keys.</summary>
    public Dictionary<string, string> OfCommands { get; } = Shortcuts.CommandsFor(preferences, ClientKind.Gui);

    public KeyMap Map => new(actions, OfActions, OfCommands.Keys);

    /// <summary>All that is bound: what the menus can do, in their order, and then commands by their keys.</summary>
    public IReadOnlyList<Shortcut> All
    {
        get
        {
            var map = Map;
            return
            [
                .. actions.Select(a => (Action: a, Keys: map.KeysOf(a))).Where(a => a.Keys is not null).Select(a => new Shortcut(a.Keys!, a.Action.Id, a.Action.Name, a.Action)),
                .. OfCommands.OrderBy(k => k.Key, StringComparer.Ordinal).Select(k => new Shortcut(k.Key, k.Value, NameOf(k.Value), null)),
            ];
        }
    }

    /// <summary>What to call a command, or an action that has more than one shortcut.</summary>
    private string NameOf(string command) => Commands.HasSecret(command) ? "A command with a password in it"
        : actions.FirstOrDefault(a => command.Equals("/" + a.Id, StringComparison.OrdinalIgnoreCase))?.Name ?? command;

    /// <summary>What someone typed, as it is kept: the name of an action, or a command. Null when it is neither.</summary>
    public string? Read(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        text = text.Trim();
        return text is ['/', not ' ', ..] ? text
            : (actions.FirstOrDefault(a => a.Id.Equals(text, StringComparison.OrdinalIgnoreCase)) ?? actions.FirstOrDefault(a => a.Name.Equals(text, StringComparison.OrdinalIgnoreCase)))?.Id;
    }

    /// <summary>What has these keys now, or null.</summary>
    public string? WhatHas(string keys) => Map.Find(keys)?.Name ?? (OfCommands.TryGetValue(keys, out var command) ? NameOf(command) : KeyText.ByNumber(keys));

    /// <summary>Gives something keys, which nothing else has then. <paramref name="old"/> is the shortcut that this one was before.</summary>
    public void Bind(string does, string keys, Shortcut? old = null)
    {
        if (old is not null)
        {
            Remove(old);
        }

        if (Map.Find(keys) is { } other)
        {
            OfActions[other.Id] = "";
        }

        OfCommands.Remove(keys);
        var action = actions.FirstOrDefault(a => a.Id == does);
        if (action is not null && Map.KeysOf(action) is null)
        {
            if (keys == KeyText.Canon(action.UsualKeys))
            {
                OfActions.Remove(action.Id);
            }
            else
            {
                OfActions[action.Id] = keys;
            }
        }
        else
        {
            // Its first keys are in the menu. Any more are kept as those of a command, which every action is.
            OfCommands[keys] = action is null ? does : "/" + action.Id;
        }
    }

    public void Remove(Shortcut its)
    {
        ArgumentNullException.ThrowIfNull(its);
        if (its.Action is { } action)
        {
            OfActions[action.Id] = "";
        }
        else
        {
            OfCommands.Remove(its.Keys);
        }
    }

    /// <summary>Whether it usually has other keys.</summary>
    public static bool CanReset(Shortcut its) => its.Action is { } action && KeyText.Canon(action.UsualKeys) is { } usual && usual != its.Keys;

    /// <summary>Gives every action its usual keys, unless a command has them.</summary>
    public void ResetAll()
    {
        var terminal = OfActions.Where(a => a.Key.StartsWith(Shortcuts.TerminalPrefix, StringComparison.Ordinal)).ToList();
        Shortcuts.ResetAll(OfActions, OfCommands.Keys, keys => Map.Find(keys)?.Id);
        foreach (var (name, keys) in terminal)
        {
            OfActions[name] = keys;
        }
    }
}

/// <summary>Something that a shortcut can be for. Its text is what goes into the field.</summary>
internal sealed record BindChoice(string Text, string Name, string Place, string Keys)
{
    public const string OfCommands = "Commands";

    /// <summary>Everything there is: what is in each menu, what scripts and plugins add, and all commands.</summary>
    public static IReadOnlyList<BindChoice> All(IReadOnlyList<AppAction> actions, IReadOnlyList<(string Title, string[] Ids)> menus, ChatApp? app, ShortcutEdits keys)
    {
        var map = keys.Map;
        BindChoice Of(AppAction action, string place) =>
            new(action.Id, action.Name, place, action.Gesture.Length > 0 ? action.Gesture : map.KeysOf(action) is { } its ? KeyText.Shown(its) : "");
        var inMenus = menus.SelectMany(m => m.Ids).ToHashSet();
        return
        [
            .. menus.SelectMany(m => m.Ids.Select(id => actions.FirstOrDefault(a => a.Id == id)).OfType<AppAction>().Select(a => Of(a, m.Title.Replace("_", "", StringComparison.Ordinal) + " menu"))).DistinctBy(c => c.Text),
            .. actions.Where(a => !a.IsAdded && !inMenus.Contains(a.Id)).Select(a => Of(a, "Not in a menu")),
            .. actions.Where(a => a.IsAdded).Select(a => Of(a, "Scripts and plugins")),
            .. (app is null ? [] : Commands.ForKeys(app)).Select(c => new BindChoice(c.Command, $"{c.Command.TrimEnd()}: {c.About}", c.From.Length > 0 ? c.From + " commands" : OfCommands, "")),
        ];
    }

    public override string ToString() => $"{Name}, {Place}{(Keys.Length > 0 ? ", " + Keys : "")}";
}

/// <summary>Adds or changes a shortcut: what it does, which can be typed or chosen from a list, and its keys.</summary>
internal sealed class ShortcutWindow : Dialog
{
    private readonly ShortcutEdits _all;
    private readonly Shortcut? _old;
    private readonly Func<IReadOnlyList<BindChoice>> _choices;
    private readonly Action<string>? _say;
    private readonly TextBox _does;
    private readonly TextBox _keys;
    private readonly Button _press;

    public ShortcutWindow(Window? owner, ShortcutEdits all, Shortcut? old, Func<IReadOnlyList<BindChoice>> choices, Action<string>? say = null)
        : base(owner, old is null ? "Add shortcut" : "Change shortcut")
    {
        (_all, _old, _choices, _say) = (all, old, choices, say);
        var form = new Form();
        _does = form.AddText("_Action, or a command such as /away Lunch", old?.Does ?? "");
        form.Children.Add(Row(MakeButton("Choose from a _list…", Choose)));
        _keys = form.AddText("_Shortcut, such as Ctrl+Shift+A or F8, C", old is null ? "" : KeyText.Shown(old.Keys));
        form.Children.Add(Row(_press = MakeButton("_Press it…", Press)));
        Fill(form, MakeButton("OK", Accept, isDefault: true), MakeButton("Cancel", () => { }, isCancel: true));
        Loaded += (_, _) => _does.Focus();
    }

    /// <summary>What it does and its keys, as they are kept, after OK.</summary>
    public (string Does, string Keys)? Its { get; private set; }

    private static WrapPanel Row(Button button)
    {
        button.Margin = new Thickness(0);
        return new WrapPanel { Margin = new Thickness(0, 0, 0, 12), Children = { button } };
    }

    private void Choose()
    {
        if (BindChoiceWindow.For(this, _choices(), _say) is not { } chosen)
        {
            return;
        }

        _does.Text = chosen.Text;
        if (chosen.Text.EndsWith(' '))
        {
            // The rest of the command is still to be typed.
            _does.Focus();
            _does.CaretIndex = _does.Text.Length;
        }
        else
        {
            _press.Focus();
        }
    }

    private void Press()
    {
        if (KeysWindow.For(this) is { } keys)
        {
            _keys.Text = KeyText.Shown(keys);
            _keys.Focus();
        }
    }

    private void Accept()
    {
        if (_all.Read(_does.Text) is not { } does)
        {
            Refuse(_does.Text.Trim().Length == 0 ? "Type a command, or choose something from the list." : $"There is no action {_does.Text.Trim()}. A command starts with a slash, such as /away Lunch.", _does);
        }
        else if (_keys.Text.Trim().Length == 0)
        {
            Refuse("Type a shortcut, or press it.", _keys);
        }
        else if ((_old is not null && _keys.Text.Trim() == KeyText.Shown(_old.Keys) ? _old.Keys : null) is { } same)
        {
            Its = (does, same);
            DialogResult = true;
        }
        else if (KeyText.WhyNot(_keys.Text) is { } wrong)
        {
            Refuse(wrong + ".", _keys);
        }
        else if (KeyText.Canon(_keys.Text)! is var keys && MayTake(this, _all, keys, _does.Text.Trim(), _old?.Keys))
        {
            Its = (does, keys);
            DialogResult = true;
        }
        else
        {
            _keys.Focus();
        }
    }

    /// <summary>Whether keys can be had. Asks when something else has them.</summary>
    /// <param name="own">The keys that it has now, which it can keep.</param>
    public static bool MayTake(Window owner, ShortcutEdits all, string keys, string what, string? own)
    {
        const string Title = "Keyboard shortcuts";
        if (KeyText.Blocker(keys, all.Map.All.Concat(all.OfCommands.Keys).Where(k => k != own)) is { } blocker)
        {
            MessageBox.Show(owner, $"{KeyText.Shown(blocker)} is a shortcut, so {KeyText.Shown(keys)} can't be one.", Title, MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        return keys == own || Question(all, keys, what) is not { } question
            || MessageBox.Show(owner, question, Title, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
    }

    /// <summary>What to ask before something loses its keys, or null when nothing has them. No password in a command is in it.</summary>
    internal static string? Question(ShortcutEdits all, string keys, string what)
    {
        var question = Replaces(all, keys, what);
        return KeyText.UsualUse(keys) is { } use ? $"{use}. {question ?? "Use it anyway?"}" : question;
    }

    private static string? Replaces(ShortcutEdits all, string keys, string what) =>
        all.WhatHas(keys) is { } had ? $"{KeyText.Shown(keys)} is the shortcut for {had}. Use it for {(Commands.HasSecret(what) ? "the command with a password in it" : what)} instead?" : null;
}

/// <summary>Everything that can have a shortcut, to find by its name or by where it is.</summary>
internal sealed class BindChoiceWindow : Dialog
{
    private readonly TextBox _text;
    private readonly ComboBox _place;
    private readonly RowList _list = new("Actions and commands") { Height = 260, MinWidth = 520 };
    private readonly Button _choose;
    private readonly IReadOnlyList<BindChoice> _all;

    public BindChoiceWindow(Window? owner, IReadOnlyList<BindChoice> all, Action<string>? say = null)
        : base(owner, "Choose what it does")
    {
        _all = all;
        var form = new Form();
        _text = form.AddText("_Find", "");
        _place = form.AddChoice("_Show", all.Select(c => c.Place).Distinct().Prepend("Everything"), 0);
        form.Add("_Actions and commands", _list);
        _choose = MakeButton("_Choose", () => DialogResult = true, isDefault: true);
        Fill(form, _choose, MakeButton("Cancel", () => { }, isCancel: true));

        _text.TextChanged += (_, _) => Refresh();
        _place.SelectionChanged += (_, _) => Refresh();
        WhenTypingPauses(_text, () => say?.Invoke(_list.Items.Count == 0 ? "Nothing found" : $"{_list.SelectedItem}{(_list.Items.Count > 1 ? $", and {_list.Items.Count - 1} more" : "")}"));
        _text.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Down && _list.Items.Count > 0)
            {
                e.Handled = true;
                _list.FocusRow();
            }
        };
        _list.Chosen += _ => DialogResult = true;
        Refresh();
        Loaded += (_, _) => _text.Focus();
    }

    private void Refresh()
    {
        var place = _place.SelectedIndex > 0 ? _place.SelectedItem as string : null;
        _list.ItemsSource = FindSettingWindow.Matching(_all.Where(c => place is null || c.Place == place), _text.Text, c => $"{c.Text} {c.Name}", c => c.Place).ToList();
        _list.SelectedIndex = _list.Items.Count > 0 ? 0 : -1;
        _choose.IsEnabled = _list.Items.Count > 0;
    }

    public static BindChoice? For(Window owner, IReadOnlyList<BindChoice> all, Action<string>? say)
    {
        var window = new BindChoiceWindow(owner, all, say);
        return window.ShowDialog() == true ? window._list.SelectedItem as BindChoice : null;
    }
}

/// <summary>Waits for a shortcut to be pressed.</summary>
internal sealed class KeysWindow : Dialog
{
    private string? _keys;

    private KeysWindow(Window? owner)
        : base(owner, "Press the shortcut")
    {
        var text = new Label { Content = "Press the shortcut, or Escape to cancel", Focusable = true, Padding = new Thickness(16) };
        AutomationProperties.SetName(text, "Press the shortcut, or Escape to cancel");
        Fill(text, MakeButton("Cancel", () => { }, isCancel: true));
        PreviewKeyDown += (_, e) =>
        {
            // Tab goes to the button, and there the keys are the button's.
            if (!text.IsKeyboardFocused || (e is { Key: Key.Tab } && e.KeyboardDevice.Modifiers is ModifierKeys.None or ModifierKeys.Shift))
            {
                return;
            }

            e.Handled = true;
            if (KeyChord.From(e) is not { } keys)
            {
                return;
            }

            if (keys is { Key: Key.Escape, Modifiers: ModifierKeys.None })
            {
                DialogResult = false;
            }
            else if (KeyText.WhyNot(keys.ToString()) is { } problem)
            {
                text.Content = problem;
                AutomationProperties.SetName(text, problem);
            }
            else
            {
                _keys = keys.ToString();
                DialogResult = true;
            }
        };
        Loaded += (_, _) => text.Focus();
    }

    /// <summary>The keys as they are saved, or null when it was canceled.</summary>
    public static string? For(Window owner)
    {
        var window = new KeysWindow(owner);
        return window.ShowDialog() == true ? window._keys : null;
    }
}
