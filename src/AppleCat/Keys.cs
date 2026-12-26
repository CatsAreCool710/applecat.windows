using System.Globalization;
using System.Windows.Input;

namespace AppleCat;

/// <summary>A key with what is held down with it, such as Ctrl+Shift+A.</summary>
internal readonly record struct KeyChord(Key Key, ModifierKeys Modifiers)
{
    private static readonly (string Name, Key Key)[] Names =
    [
        ("+", Key.OemPlus), ("-", Key.OemMinus), (",", Key.OemComma), (".", Key.OemPeriod),
        ("Page up", Key.PageUp), ("Page down", Key.PageDown), ("Escape", Key.Escape), ("Enter", Key.Enter),
        ("Backspace", Key.Back), ("Numpad +", Key.Add), ("Numpad -", Key.Subtract),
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
        return key is Key.None or Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift
            or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin or Key.CapsLock or Key.NumLock or Key.Insert
            ? null : new KeyChord(key, Keyboard.Modifiers);
    }

    /// <summary>
    /// True for one that can stand for something without getting in the way: not a letter by
    /// itself, not one for editing text or
    /// for the conversations and messages by number, and not with Ctrl and Alt together, which
    /// screen readers and many keyboards use.
    /// </summary>
    public bool IsUsable =>
        !Modifiers.HasFlag(ModifierKeys.Windows)
        && !Modifiers.HasFlag(ModifierKeys.Control | ModifierKeys.Alt)
        && (Modifiers.HasFlag(ModifierKeys.Control) || Modifiers.HasFlag(ModifierKeys.Alt) || Key is >= Key.F1 and <= Key.F24)
        && !(Modifiers == ModifierKeys.Control && Key is Key.A or Key.C or Key.V or Key.X or Key.Y or Key.Z)
        && !(Modifiers.HasFlag(ModifierKeys.Control) && Key is >= Key.D0 and <= Key.D9)
        && this is not ({ Key: Key.F4, Modifiers: ModifierKeys.Alt } or { Key: Key.Tab or Key.Space or Key.Escape, Modifiers: ModifierKeys.Alt });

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

    public override string ToString()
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

        var key = Key;
        if (Array.Find(Names, n => n.Key == key) is { Name: not null } named)
        {
            return text + named.Name;
        }

        return text + (Key is >= Key.D0 and <= Key.D9 ? (Key - Key.D0).ToString(CultureInfo.InvariantCulture) : Key.ToString());
    }
}

/// <summary>
/// Something the user can do from a menu or by a key. The title has its access key, and the id
/// is what a changed key is saved under.
/// </summary>
internal sealed record AppAction(string Id, string Title, string UsualKeys, Action Run)
{
    public Func<bool> CanRun { get; init; } = () => true;

    /// <summary>For something that is on or off.</summary>
    public Func<bool>? IsOn { get; init; }

    public string Name => Title.Replace("_", "", StringComparison.Ordinal).TrimEnd('…');
}

/// <summary>Which keys do what: the usual ones, and those the user changed.</summary>
internal sealed class KeyMap(IReadOnlyList<AppAction> actions, Dictionary<string, string> changed)
{
    private readonly Dictionary<KeyChord, AppAction> _byKeys = Build(actions, changed);

    public AppAction? Find(KeyChord keys) => _byKeys.GetValueOrDefault(keys);

    /// <summary>The keys for something, or null for none.</summary>
    public KeyChord? KeysOf(AppAction action) => _byKeys.FirstOrDefault(k => k.Value == action) is { Value: not null } found ? found.Key : null;

    private static Dictionary<KeyChord, AppAction> Build(IReadOnlyList<AppAction> actions, Dictionary<string, string> changed)
    {
        // What the user chose goes before what is usual.
        var map = new Dictionary<KeyChord, AppAction>();
        foreach (var action in actions.Where(a => changed.ContainsKey(a.Id)))
        {
            if (KeyChord.Parse(changed[action.Id]) is { } keys)
            {
                map.TryAdd(keys, action);
            }
        }

        foreach (var action in actions.Where(a => !changed.ContainsKey(a.Id)))
        {
            if (KeyChord.Parse(action.UsualKeys) is { } keys)
            {
                map.TryAdd(keys, action);
            }
        }

        return map;
    }
}
