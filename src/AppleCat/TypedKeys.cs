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

using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace AppleCat;

/// <summary>
/// Lets screen readers read words as they are typed. They collect the letters from the characters
/// that Windows sends, and a space, Enter or Backspace tells where a word ends or changes. WPF's
/// text boxes take those keys for commands, and then Windows sends no character. Without it, words
/// are never read, or many at once much later. So here it is sent, for screen readers alone: it is
/// taken out again before it would become text.
/// </summary>
internal static partial class TypedKeys
{
    private const int Character = 0x0102;

    /// <summary>Tells ours from what was really typed.</summary>
    private const nint Mark = 0x41504331;

    [ThreadStatic]
    private static bool _isListening;

    /// <summary>The character that a key stands for, when a text box takes it for a command.</summary>
    public static char? Of(Key key, bool acceptsReturn) => key switch
    {
        Key.Space => ' ',
        Key.Back => '\b',
        Key.Enter when acceptsReturn => '\r',
        _ => null,
    };

    public static void Tell(Visual where, char key)
    {
        if (PresentationSource.FromVisual(where) is not HwndSource { IsDisposed: false } window)
        {
            return;
        }

        if (!_isListening)
        {
            ComponentDispatcher.ThreadFilterMessage += TakeOut;
            _isListening = true;
        }

        _ = PostMessage(window.Handle, Character, key, Mark);
    }

    private static void TakeOut(ref MSG message, ref bool isHandled) => isHandled |= message is { message: Character, lParam: Mark };

    [LibraryImport("user32.dll", EntryPoint = "PostMessageW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PostMessage(nint window, uint message, nint first, nint second);
}
