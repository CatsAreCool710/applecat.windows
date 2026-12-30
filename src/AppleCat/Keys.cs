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

using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Input;
using AppleCat.Core;

namespace AppleCat;

/// <summary>A key with what is held down with it, such as Ctrl+Shift+A.</summary>
internal readonly partial record struct KeyChord(Key Key, ModifierKeys Modifiers)
{
    private static readonly (string Name, Key Key)[] Names =
    [
        // The first name of a key is the one that is shown. Screen readers may skip a sign by itself.
        ("Plus", Key.OemPlus), ("Minus", Key.OemMinus), ("Comma", Key.OemComma), ("Period", Key.OemPeriod), ("Semicolon", Key.OemSemicolon),
        ("Slash", Key.OemQuestion), ("Backslash", Key.OemPipe), ("Quote", Key.OemQuotes), ("Grave", Key.OemTilde),
        ("Left bracket", Key.OemOpenBrackets), ("Right bracket", Key.OemCloseBrackets),
        ("+", Key.OemPlus), ("=", Key.OemPlus), ("-", Key.OemMinus), (",", Key.OemComma), (".", Key.OemPeriod), (";", Key.OemSemicolon),
        ("/", Key.OemQuestion), ("\\", Key.OemPipe), ("'", Key.OemQuotes), ("`", Key.OemTilde), ("[", Key.OemOpenBrackets), ("]", Key.OemCloseBrackets),
        ("Page up", Key.PageUp), ("Page down", Key.PageDown), ("PageUp", Key.PageUp), ("PageDown", Key.PageDown), ("Escape", Key.Escape), ("Enter", Key.Enter),
        ("Backspace", Key.Back), ("NumPad0", Key.NumPad0), ("Numpad 0", Key.NumPad0), ("Numpad plus", Key.Add), ("Numpad minus", Key.Subtract), ("Numpad +", Key.Add), ("Numpad -", Key.Subtract),
    ];

    /// <summary>What was pressed, or null for a key that only goes with others.</summary>
    public static KeyChord? From(KeyEventArgs e)
    {
        var key = e.Key switch
        {
            Key.System => e.SystemKey,
            Key.ImeProcessed or Key.DeadCharProcessed => Key.None,
            _ => e.Key,
        };
        return IsAlone(key) ? new KeyChord(key, e.KeyboardDevice.Modifiers) : null;
    }

    private static bool IsAlone(Key key) => key is not (Key.None or Key.System or Key.ImeProcessed or Key.DeadCharProcessed or Key.LeftCtrl or Key.RightCtrl
        or Key.LeftShift or Key.RightShift or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin or Key.CapsLock or Key.NumLock or Key.Insert);

    /// <summary>What Windows or a screen reader takes, even in the middle of a shortcut.</summary>
    public string? WhyNot => Key switch
    {
        Key.Insert => "Insert is a key of screen readers",
        Key.CapsLock => "Caps Lock is a key of screen readers",
        _ when !IsAlone(Key) => $"{Key} can't be a shortcut",
        Key.Escape when Modifiers is ModifierKeys.Control or (ModifierKeys.Control | ModifierKeys.Shift) => $"Windows keeps {this}",
        _ => null,
    };

    /// <summary>
    /// True for one that can stand for something without getting in the way: not a letter by
    /// itself, not one for editing text or for windows and messages by number, and not with Ctrl
    /// and Alt together, which screen readers and many keyboards use.
    /// </summary>
    public bool IsUsable =>
        WhyNot is null && !Modifiers.HasFlag(ModifierKeys.Windows)
        && !Modifiers.HasFlag(ModifierKeys.Control | ModifierKeys.Alt)
        && (Modifiers.HasFlag(ModifierKeys.Control) || Modifiers.HasFlag(ModifierKeys.Alt) || Key is >= Key.F1 and <= Key.F24)
        && !IsReserved(this);

    /// <summary>True for keys that already do something that can't be moved: editing, and Windows' own.</summary>
    public static bool IsReserved(KeyChord keys) =>
        keys is { Modifiers: ModifierKeys.Control, Key: Key.A or Key.C or Key.V or Key.X or Key.Y or Key.Z }
            or { Modifiers: ModifierKeys.Alt, Key: Key.F4 or Key.Tab or Key.Space or Key.Escape };

    /// <summary>What the keys do by number, as long as the user has nothing else on them, or null.</summary>
    public string? ByNumber => WindowNumber > 0 ? $"going to buffer {WindowNumber}" : MessageNumber > 0 ? $"message {MessageNumber} from the end" : null;

    /// <summary>1 to 10 for the keys, usually Ctrl+1 to Ctrl+0, which read the newest messages, and 0 for other keys.</summary>
    public int MessageNumber => WindowNumber == 0 && (Modifiers == Of(ForMessages) || IsOther) ? Array.IndexOf(WindowKeys, Key) + 1 : 0;

    /// <summary>The number is with the other keys, usually Ctrl+Shift, which do more with those messages.</summary>
    public bool IsOther => Modifiers == Of(ForOther) && Modifiers != Of(ForMessages);

    /// <summary>Windows gives the top row the same codes even where Shift produces other characters.</summary>
    public int WindowNumber => Array.IndexOf(WindowKeys, Key) is >= 0 and var place
        ? Modifiers == Of(ForWindows) ? place + 1 : Modifiers == Of(ForMoreWindows) ? place + 11 : 0
        : 0;

    public static NumberKeys ForWindows { get; set; } = NumberKeys.Alt;

    public static NumberKeys ForMoreWindows { get; set; } = NumberKeys.AltShift;

    public static NumberKeys ForMessages { get; set; } = NumberKeys.Ctrl;

    public static NumberKeys ForOther { get; set; } = NumberKeys.CtrlShift;

    /// <summary>The first and last of ten, for people to read, or null when there are none.</summary>
    public static string? Range(NumberKeys held) => Of(held) is { } keys
        ? $"{new KeyChord(Key.D1, keys).Shown} to {new KeyChord(Key.D0, keys).Shown}" : null;

    private static ModifierKeys? Of(NumberKeys held) => held switch
    {
        NumberKeys.Alt => ModifierKeys.Alt,
        NumberKeys.Ctrl => ModifierKeys.Control,
        NumberKeys.AltShift => ModifierKeys.Alt | ModifierKeys.Shift,
        NumberKeys.CtrlShift => ModifierKeys.Control | ModifierKeys.Shift,
        _ => null,
    };

    private static readonly Key[] WindowKeys =
    [
        Key.D1, Key.D2, Key.D3, Key.D4, Key.D5, Key.D6, Key.D7, Key.D8, Key.D9, Key.D0,
    ];

    public static KeyChord? Parse(string text)
    {
        var modifiers = ModifierKeys.None;
        text = text.Trim();
        while (true)
        {
            var plus = text.IndexOf('+', StringComparison.Ordinal);
            var part = plus > 0 ? text[..plus].Trim().ToUpperInvariant() : "";
            var modifier = part switch
            {
                "CTRL" => ModifierKeys.Control,
                "SHIFT" => ModifierKeys.Shift,
                "ALT" => ModifierKeys.Alt,
                _ => ModifierKeys.None,
            };
            if (modifier == ModifierKeys.None)
            {
                break;
            }

            modifiers |= modifier;
            text = text[(plus + 1)..].Trim();
        }

        if (Array.Find(Names, n => n.Name.Equals(text, StringComparison.OrdinalIgnoreCase)) is { Name: not null } named)
        {
            return new KeyChord(named.Key, modifiers);
        }

        if (text.Length == 1 && char.IsAsciiDigit(text[0]))
        {
            return new KeyChord(Key.D0 + (text[0] - '0'), modifiers);
        }

        return text.Length > 0 && !char.IsAsciiDigit(text[0]) && Enum.TryParse<Key>(text, ignoreCase: true, out var key) && key != Key.None
            ? new KeyChord(key, modifiers) : null;
    }

    /// <summary>
    /// The keys with what is printed on this keyboard, for people to read. Slash and Semicolon are
    /// other keys on many keyboards than on one from the US, whose names the settings are saved with.
    /// </summary>
    public string Shown
    {
        get
        {
            var key = Key;
            if (key == Key.NumPad0)
            {
                return Held() + "Numpad 0";
            }

            var sign = key is < Key.Oem1 or > Key.OemBackslash ? '\0'
                : char.ToUpper((char)(MapVirtualKey((uint)KeyInterop.VirtualKeyFromKey(key), 2) & 0x7FFF), CultureInfo.CurrentCulture);
            if (sign <= ' ')
            {
                return ToString();
            }

            var named = Array.Find(Names, n => n.Name == sign.ToString());
            return Held() + (named.Name is null ? sign.ToString() : Array.Find(Names, n => n.Key == named.Key).Name);
        }
    }

    [LibraryImport("user32.dll", EntryPoint = "MapVirtualKeyW")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial uint MapVirtualKey(uint code, uint kind);

    private string Held()
    {
        var text = "";
        if (Modifiers.HasFlag(ModifierKeys.Control))
        {
            text += "Ctrl+";
        }

        if (Modifiers.HasFlag(ModifierKeys.Alt))
        {
            text += "Alt+";
        }

        if (Modifiers.HasFlag(ModifierKeys.Shift))
        {
            text += "Shift+";
        }

        return text;
    }

    public override string ToString()
    {
        var text = Held();
        var key = Key;
        if (Array.Find(Names, n => n.Key == key) is { Name: not null } named)
        {
            return text + named.Name;
        }

        return text + (Key is >= Key.D0 and <= Key.D9 ? (Key - Key.D0).ToString(CultureInfo.InvariantCulture) : Key.ToString());
    }
}

/// <summary>A shortcut as it is saved: keys that are held together, or those and what is pressed after them, such as "F8, C".</summary>
internal static class KeyText
{
    private const int MostKeys = 4;

    public static List<KeyChord>? Parse(string text)
    {
        List<KeyChord> all = [];
        foreach (var part in Shortcuts.Split(text))
        {
            if (KeyChord.Parse(part) is not { } keys)
            {
                return null;
            }

            all.Add(keys);
        }

        return all.Count > 0 ? all : null;
    }

    /// <summary>The one way to write a shortcut, or null for what isn't one.</summary>
    public static string? Canon(string text) => Parse(text) is { } all ? string.Join(", ", all) : null;

    /// <summary>With what is printed on this keyboard.</summary>
    public static string Shown(string text) => Parse(text) is { } all ? string.Join(", ", all.Select(k => k.Shown)) : text;

    /// <summary>Why it can't be a shortcut, or null.</summary>
    public static string? WhyNot(string text)
    {
        if (Parse(text) is not { } all)
        {
            return $"{text} isn't a shortcut. Type it as in Ctrl+Shift+A, F9 or F8, C";
        }

        foreach (var key in all)
        {
            if (key.WhyNot is { } problem)
            {
                return problem;
            }
        }

        if (KeyChord.IsReserved(all[0]))
        {
            return $"{all[0]} is reserved";
        }

        if (!all[0].IsUsable)
        {
            return $"{all[0]} can't be used. Use Ctrl, Alt or an F key, but not Ctrl and Alt together";
        }

        return all.Count > MostKeys ? $"A shortcut can have {MostKeys} keys after each other"
            : all.Skip(1).FirstOrDefault(k => k.Key == Key.Escape || k.Modifiers.HasFlag(ModifierKeys.Windows) || k.Modifiers.HasFlag(ModifierKeys.Control | ModifierKeys.Alt)
                || k is { Modifiers: ModifierKeys.Alt, Key: Key.F4 or Key.Tab or Key.Space }) is { Key: not Key.None } bad ? $"{bad} can't come after other keys" : null;
    }

    /// <summary>Keys for Windows menus and for editing that people may still want as shortcuts.</summary>
    public static string? UsualUse(string text)
    {
        if (Parse(text) is not [var first, ..])
        {
            return null;
        }

        var use = first switch
        {
            { Key: Key.F10, Modifiers: ModifierKeys.None } => "opens the menu bar",
            { Key: Key.F10, Modifiers: ModifierKeys.Shift } => "opens the menu for the item in focus",
            { Key: Key.Left or Key.Right, Modifiers: ModifierKeys.Control } => "moves by a word in text",
            { Key: Key.Back or Key.Delete, Modifiers: ModifierKeys.Control } => "deletes a word in text",
            { Key: Key.Home, Modifiers: ModifierKeys.Control } => "goes to the start of the text",
            { Key: Key.End, Modifiers: ModifierKeys.Control } => "goes to the end of the text",
            _ => null,
        };
        return use is null ? null : $"{first.Shown} usually {use}";
    }

    /// <summary>What the first of these keys does by number, or null.</summary>
    public static string? ByNumber(string text) => Parse(text) is [var first, ..] ? first.ByNumber : null;

    /// <summary>
    /// The one of <paramref name="others"/> that starts with these keys, or that these start with.
    /// Only one of them could ever be pressed.
    /// </summary>
    public static string? Blocker(string keys, IEnumerable<string> others) =>
        others.FirstOrDefault(o => Shortcuts.IsStart(keys, o) || Shortcuts.IsStart(o, keys));
}

/// <summary>
/// Something the user can do from a menu or by a key. The title has its access key, and the id
/// is what a changed key is saved under.
/// </summary>
internal sealed record AppAction(string Id, string Title, string UsualKeys, Action Run)
{
    public Func<bool> CanRun { get; init; } = () => true;

    /// <summary>Keys that Windows itself has for this, which can't be changed. Menus only show them.</summary>
    public string Gesture { get; init; } = "";

    /// <summary>It comes from a script or plugin.</summary>
    public bool IsAdded { get; init; }

    /// <summary>The menu that it is in then.</summary>
    public ActionPlace Place { get; init; }

    /// <summary>The menu within that menu, or empty.</summary>
    public string Group { get; init; } = "";

    /// <summary>For something that is on or off.</summary>
    public Func<bool>? IsOn { get; init; }

    public string Name => Title.Replace("_", "", StringComparison.Ordinal).TrimEnd('…');
}

/// <summary>Which keys do what: the usual ones, and those the user changed.</summary>
/// <param name="commands">The keys of commands, which the user chose too.</param>
internal sealed class KeyMap(IReadOnlyList<AppAction> actions, Dictionary<string, string> changed, IEnumerable<string>? commands = null)
{
    private readonly Dictionary<string, AppAction> _byKeys = Build(actions, changed, [.. commands ?? []]);
    private readonly Dictionary<string, AppAction> _pad = OnPad(actions, changed, [.. commands ?? []]);

    /// <summary>Extra zoom keys, after the user's own choices, without displacing those in the menu.</summary>
    public AppAction? PadZoom(string keys) =>
        _pad.TryGetValue(keys, out var action) && !_byKeys.ContainsKey(keys) && !_byKeys.Keys.Any(k => Shortcuts.IsStart(keys, k)) ? action : null;

    private static Dictionary<string, AppAction> OnPad(IReadOnlyList<AppAction> actions, Dictionary<string, string> changed, List<string> commands)
    {
        var map = new Dictionary<string, AppAction>();
        foreach (var action in actions)
        {
            var key = action.Id switch
            {
                "zoom_in" => "Ctrl+Numpad plus",
                "zoom_out" => "Ctrl+Numpad minus",
                _ => null,
            };
            if (key is not null && !changed.ContainsKey(action.Id) && !commands.Exists(k => k == key || Shortcuts.IsStart(key, k)))
            {
                map[key] = action;
            }
        }

        return map;
    }

    /// <summary>All shortcuts that do something.</summary>
    public IEnumerable<string> All => _byKeys.Keys;

    public AppAction? Find(string keys) => _byKeys.GetValueOrDefault(keys);

    /// <summary>The keys for something, or null for none.</summary>
    public string? KeysOf(AppAction action) => _byKeys.FirstOrDefault(k => k.Value == action) is { Value: not null } found ? found.Key : null;

    private static Dictionary<string, AppAction> Build(IReadOnlyList<AppAction> actions, Dictionary<string, string> changed, List<string> commands)
    {
        // Keys that were chosen before AppleCat took them for something else go back to the usual ones.
        bool IsChanged(AppAction action) => changed.TryGetValue(action.Id, out var text) && (KeyText.Canon(text) is null || KeyText.WhyNot(text) is null);

        // What the user chose goes before what is usual.
        var map = new Dictionary<string, AppAction>();
        foreach (var action in actions.Where(IsChanged))
        {
            if (KeyText.Canon(changed[action.Id]) is { } keys)
            {
                map.TryAdd(keys, action);
            }
        }

        // So do keys of a command, and those that something longer of the user's starts with.
        List<string> chosen = [.. map.Keys, .. commands];
        foreach (var action in actions.Where(a => !IsChanged(a)))
        {
            if (KeyText.Canon(action.UsualKeys) is { } keys && !chosen.Exists(c => c.Equals(keys, StringComparison.OrdinalIgnoreCase) || Shortcuts.IsStart(keys, c)))
            {
                map.TryAdd(keys, action);
            }
        }

        return map;
    }
}
