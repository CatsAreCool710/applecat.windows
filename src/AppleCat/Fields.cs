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
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;

namespace AppleCat;

/// <summary>
/// The controls that windows are made of, as WPF has them, but described better to screen readers.
/// WPF gives them only the letter of an access key, so that "Alt+N" is read as "N", and it gives
/// them the text of a button, box or label a second time, with the underscore in it.
/// </summary>
internal static class Fields
{
    /// <summary>
    /// Which way a text runs: right to left when its first letter is one of a script such as Arabic
    /// or Hebrew. Otherwise its punctuation and numbers would be in the wrong places.
    /// </summary>
    public static FlowDirection DirectionOf(string text)
    {
        foreach (var rune in text.EnumerateRunes())
        {
            if (rune.Value is (>= 0x590 and <= 0x8FF) or (>= 0xFB1D and <= 0xFDFF) or (>= 0xFE70 and <= 0xFEFE) or (>= 0x10800 and <= 0x10FFF) or (>= 0x1E800 and <= 0x1EFFF))
            {
                // Their own digits and marks don't say anything yet.
                if (System.Text.Rune.IsLetter(rune))
                {
                    return FlowDirection.RightToLeft;
                }
            }
            else if (System.Text.Rune.IsLetter(rune))
            {
                break;
            }
        }

        return FlowDirection.LeftToRight;
    }

    /// <summary>
    /// The keys for a letter, as people say them. OK and Cancel have none: WPF gives the characters
    /// of Enter and Escape for them, which can't be read.
    /// </summary>
    public static string Keys(string? letter) => letter is [var one] && !char.IsControl(one) ? "Alt+" + char.ToUpperInvariant(one) : "";

    private static readonly DependencyProperty TargetProperty = DependencyProperty.RegisterAttached(
        "Target", typeof(double), typeof(Fields), new PropertyMetadata(0d, (sender, e) =>
        {
            var control = (Control)sender;
            if ((double)e.NewValue > 0)
            {
                control.MinHeight = (double)e.NewValue;
                control.VerticalContentAlignment = VerticalAlignment.Center;
            }
            else
            {
                // The style can have a minimum height of its own.
                control.ClearValue(FrameworkElement.MinHeightProperty);
                control.ClearValue(Control.VerticalContentAlignmentProperty);
            }
        }));

    /// <summary>Makes it as high as the user wants what is clicked to be, even while the window is open.</summary>
    public static void Enlarge(Control control) => control.SetResourceReference(TargetProperty, Theme.Target);

    /// <summary>
    /// The same for a control that can't have a description of its own. WPF passes on what is set
    /// here only as a shortcut key. As an access key it gives nothing at all, not even the letter.
    /// </summary>
    public static void SetKeys(Control control, string label)
    {
        if (label.IndexOf('_', StringComparison.Ordinal) is >= 0 and var at && at + 1 < label.Length)
        {
            var keys = Keys(label[(at + 1)..(at + 2)]);
            AutomationProperties.SetAccessKey(control, keys);
            AutomationProperties.SetAcceleratorKey(control, keys);
        }
    }
}

internal sealed class FieldButton : Button
{
    public FieldButton()
    {
        SetResourceReference(StyleProperty, typeof(Button));
        Fields.Enlarge(this);
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    private sealed class Peer(Button owner) : ButtonAutomationPeer(owner)
    {
        protected override string GetAccessKeyCore() => Fields.Keys(base.GetAccessKeyCore());

        protected override List<AutomationPeer>? GetChildrenCore() => null;
    }
}

internal sealed class FieldCheckBox : CheckBox
{
    internal static readonly DataTemplate Label = MakeLabel();

    public FieldCheckBox()
    {
        SetResourceReference(StyleProperty, typeof(CheckBox));
        ContentTemplate = Label;
        Fields.Enlarge(this);
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    /// <summary>The usual text of a check box or label, but it goes on in the next line when the window is too narrow for it.</summary>
    private static DataTemplate MakeLabel()
    {
        var text = new FrameworkElementFactory(typeof(AccessText));
        text.SetBinding(AccessText.TextProperty, new System.Windows.Data.Binding());
        text.SetValue(AccessText.TextWrappingProperty, TextWrapping.Wrap);
        var label = new DataTemplate { VisualTree = text };

        // Otherwise it belongs to the thread that made the first check box.
        label.Seal();
        return label;
    }

    private sealed class Peer(CheckBox owner) : CheckBoxAutomationPeer(owner)
    {
        protected override string GetAccessKeyCore() => Fields.Keys(base.GetAccessKeyCore());

        protected override List<AutomationPeer>? GetChildrenCore() => null;
    }
}

internal class FieldText : TextBox
{
    public FieldText()
    {
        SetResourceReference(StyleProperty, typeof(TextBox));
        EmojiOver.Watch(this);
        ContextMenu = ChatWindow.MakeContextMenu(this, FillMenu);
    }

    /// <summary>
    /// The Insert key has each letter typed replace the next one, in all fields of Windows. Screen readers use that key, and can
    /// pass it on when it is pressed twice. Nothing tells of it then, so no field here does that.
    /// </summary>
    public static void NeverOverwrite()
    {
        foreach (var kind in new[] { typeof(TextBoxBase), typeof(PasswordBox) })
        {
            EventManager.RegisterClassHandler(kind, CommandManager.PreviewExecutedEvent, new ExecutedRoutedEventHandler(static (_, e) => e.Handled |= e.Command == EditingCommands.ToggleInsert));
        }
    }

    /// <summary>The same menu without showing it, for tests.</summary>
    internal ContextMenu EditMenu()
    {
        var menu = new ContextMenu();
        FillMenu(menu);
        return menu;
    }

    protected virtual void FillMenu(ContextMenu menu)
    {
        var items = menu.Items;
        void Edit(string title, RoutedUICommand command) =>
            items.Add(new MenuItem { Header = title, Command = command, CommandTarget = this });

        if (!IsReadOnly)
        {
            Corrections(items);
            Edit("_Undo", ApplicationCommands.Undo);
            items.Add(new Separator());
            Edit("Cu_t", ApplicationCommands.Cut);
        }

        Edit("_Copy", ApplicationCommands.Copy);
        if (!IsReadOnly)
        {
            Edit("_Paste", ApplicationCommands.Paste);
            Edit("_Delete", ApplicationCommands.Delete);
        }

        items.Add(new Separator());
        Edit("Select _all", ApplicationCommands.SelectAll);
    }

    private void Corrections(ItemCollection items)
    {
        // The right mouse button leaves the caret where it is.
        var at = InputManager.Current.MostRecentInputDevice is MouseDevice && IsMouseOver ? GetCharacterIndexFromPoint(Mouse.GetPosition(this), snapToText: true) : CaretIndex;
        if (!SpellCheck.IsEnabled || at < 0 || GetSpellingError(at) is not { } mistake)
        {
            return;
        }

        var start = GetSpellingErrorStart(at);
        var word = Text.Substring(start, GetSpellingErrorLength(at));
        foreach (var suggestion in mistake.Suggestions)
        {
            items.Add(ChatWindow.Item(ChatWindow.Plain(suggestion), () => mistake.Correct(suggestion)));
        }

        items.Add(ChatWindow.Item("_Ignore all", mistake.IgnoreAll));
        if (this is WriteBox box)
        {
            items.Add(ChatWindow.Item("Add to dictionar_y", () => box.AddWord(word)));
        }

        items.Add(new Separator());
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    /// <summary>Without a caret the arrows only scroll, and a screen reader stays on the first line.</summary>
    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.Property == IsReadOnlyProperty)
        {
            IsReadOnlyCaretVisible = IsReadOnly;
        }
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (!IsReadOnly && e.KeyboardDevice.Modifiers is ModifierKeys.None or ModifierKeys.Shift && TypedKeys.Of(e.Key, AcceptsReturn) is { } key)
        {
            TypedKeys.Tell(this, key);
        }
    }

    private sealed class Peer(TextBox owner) : TextBoxAutomationPeer(owner)
    {
        protected override string GetAccessKeyCore() => Fields.Keys(base.GetAccessKeyCore());

        public override object? GetPattern(PatternInterface patternInterface) => base.GetPattern(patternInterface) switch
        {
            ITextProvider text when patternInterface == PatternInterface.Text => new ReadText(text),
            var other => other,
        };

        /// <summary>All that is in it is the theme's button to clear it, which has no name and is for the mouse.</summary>
        protected override List<AutomationPeer>? GetChildrenCore() => null;
    }
}

internal sealed class FieldChoice : ComboBox
{
    public FieldChoice()
    {
        SetResourceReference(StyleProperty, typeof(ComboBox));
        Fields.Enlarge(this);
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    /// <summary>Tab in the open list keeps what the arrows went to, as in the rest of Windows. WPF would drop it.</summary>
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Tab && IsDropDownOpen && Keyboard.FocusedElement is ComboBoxItem item && ItemContainerGenerator.IndexFromContainer(item) is >= 0 and var index)
        {
            SelectedIndex = index;
        }

        base.OnPreviewKeyDown(e);
    }

    private sealed class Peer(ComboBox owner) : ComboBoxAutomationPeer(owner)
    {
        protected override string GetAccessKeyCore() => Fields.Keys(base.GetAccessKeyCore());
    }
}

internal sealed class GroupTitle : TextBlock
{
    protected override AutomationPeer? OnCreateAutomationPeer() => null;
}

/// <summary>A label whose text is read once, as the name of its field.</summary>
internal sealed class FieldLabel : Label
{
    public FieldLabel()
    {
        SetResourceReference(StyleProperty, typeof(Label));
        ContentTemplate = FieldCheckBox.Label;
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    private sealed class Peer(Label owner) : LabelAutomationPeer(owner)
    {
        protected override List<AutomationPeer>? GetChildrenCore() => null;
    }
}
