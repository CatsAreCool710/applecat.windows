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
using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using AppleCat.Core;

namespace AppleCat;

/// <summary>
/// The one look of everything with headings: help, what's new and updates. Tab goes from the page to
/// the buttons of its window and back, and Escape closes the window.
/// </summary>
internal static partial class PageView
{
    /// <summary>Makes the page. It is read as soon as the window is there, and has focus then.</summary>
    /// <param name="buttons">The window's buttons, in the order on screen.</param>
    public static WebBrowser For(Window window, string title, string body, Action<string> openLink, params Button[] buttons)
    {
        var page = new WebBrowser();
        AutomationProperties.SetName(page, title);
        page.Navigating += (_, e) =>
        {
            // The page itself has no address. A link in it opens in the browser.
            if (e.Uri is { IsAbsoluteUri: true, Scheme: not "about" } link)
            {
                e.Cancel = true;
                if (link.Scheme is "http" or "https")
                {
                    openLink(link.AbsoluteUri);
                }
            }
        };

        void Read(object sender, RoutedEventArgs e)
        {
            page.Loaded -= Read;
            page.NavigateToString(HelpPage.Document(title, Known(body), Style()));
        }

        // Moving focus into a page whose window isn't active can end the program.
        void Start(object? sender, EventArgs e)
        {
            window.Activated -= Start;
            page.Focus();
        }

        void OnMessage(ref MSG message, ref bool isHandled)
        {
            const int KeyDown = 0x100;
            const int KeyDownWithAlt = 0x104;
            const int Tab = 0x09;
            const int Escape = 0x1B;
            if (isHandled || !window.IsActive || message.message is not (KeyDown or KeyDownWithAlt))
            {
                return;
            }

            if (message.message == KeyDownWithAlt)
            {
                // The page would keep the buttons' own keys, such as Alt+U, for itself.
                var letter = message.wParam is >= 'A' and <= 'Z' ? ((char)message.wParam).ToString() : null;
                var scope = PresentationSource.FromVisual(window);
                if (letter is not null && Keyboard.Modifiers == ModifierKeys.Alt && !buttons.Any(b => b.IsKeyboardFocused) && AccessKeyManager.IsKeyRegistered(scope, letter))
                {
                    isHandled = true;
                    AccessKeyManager.ProcessKey(scope, letter, isMultiple: false);
                }
            }
            else if (message.wParam == Escape)
            {
                isHandled = true;
                window.Close();
            }
            else if (message.wParam == Tab && Keyboard.Modifiers is ModifierKeys.None or ModifierKeys.Shift)
            {
                var isBack = Keyboard.Modifiers == ModifierKeys.Shift;
                var stops = buttons.Where(b => b.IsEnabled && b.IsVisible).ToList();
                var at = stops.FindIndex(b => b.IsKeyboardFocused);
                if (at >= 0 && at == (isBack ? 0 : stops.Count - 1))
                {
                    isHandled = true;
                    page.Focus();
                }
                else if (at < 0 && stops.Count > 0 && IsLastStop(page.Document, isBack))
                {
                    // By itself, the page would keep Tab going round its links and never give it back.
                    isHandled = true;
                    stops[isBack ? stops.Count - 1 : 0].Focus();
                }
            }
        }

        page.Loaded += Read;
        page.LoadCompleted += (_, _) =>
        {
            if (window.IsActive)
            {
                page.Focus();
            }
            else
            {
                window.Activated += Start;
            }
        };

        // The page takes the keys before the window can see them.
        ComponentDispatcher.ThreadPreprocessMessage += OnMessage;
        window.Closed += (_, _) =>
        {
            ComponentDispatcher.ThreadPreprocessMessage -= OnMessage;
            page.Dispose();
        };
        return page;
    }

    /// <summary>
    /// A page that has only what AppleCat's own pages are made of: headings, paragraphs, lists, code and links to websites
    /// or within the page. Of anything else only the words are shown, since the page would get things from elsewhere by itself.
    /// </summary>
    internal static string Known(string body) =>
        !KnownTag().Replace(body, "").Contains('<', StringComparison.Ordinal) ? body
            : string.Concat(WebUtility.HtmlDecode(AnyTag().Replace(body, "")).Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Select(l => $"<p>{WebUtility.HtmlEncode(l)}</p>\n"));

    [GeneratedRegex("""</?(?:a|h[1-6]|p|ul|ol|li|b|strong|em|code|pre|blockquote|br|hr|span)(?:\s+(?:id|class|title|start|type)="[^"<>]*"|\s+href="(?:https?://|\#)[^"<>]*")*\s*/?>""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex KnownTag();

    [GeneratedRegex("<[^>]*>?")]
    private static partial Regex AnyTag();

    /// <summary>There is no link after the one that has focus in the page, or going back, none before it.</summary>
    internal static bool IsLastStop(object? document, bool isBack)
    {
        var links = Ask(document, "getElementsByTagName", "a");
        if (Ask(links, "length") is not int count || count == 0)
        {
            return true;
        }

        // Without a link in focus it is the page itself, which comes before all of them.
        var there = Ask(document, "activeElement");
        return Ask(there, "tagName") is not "A" ? isBack : ReferenceEquals(there, Ask(links, "item", isBack ? 0 : count - 1));
    }

    /// <summary>Puts the reading, and so the screen reader, at a heading by its id. False when there is none.</summary>
    internal static bool GoTo(object? document, string place)
    {
        if (Ask(document, "getElementById", place) is not { } heading || heading is DBNull)
        {
            return false;
        }

        heading.GetType().InvokeMember("tabIndex", BindingFlags.SetProperty, null, heading, [(short)-1], CultureInfo.InvariantCulture);
        Ask(heading, "scrollIntoView", true);
        heading.GetType().InvokeMember("focus", BindingFlags.InvokeMethod, null, heading, [], CultureInfo.InvariantCulture);
        return true;
    }

    /// <summary>Asks the page for something. Not with dynamic, which takes what it learned about the names in one page for true in all.</summary>
    internal static object? Ask(object? of, string name, params object[] with) =>
        of?.GetType().InvokeMember(name, with.Length > 0 ? BindingFlags.InvokeMethod : BindingFlags.GetProperty, null, of, with, CultureInfo.InvariantCulture);

    /// <summary>The colors and text size that the rest of AppleCat has.</summary>
    private static string Style()
    {
        static string Of(string name)
        {
            var color = ((SolidColorBrush)Application.Current.Resources[name]).Color;
            return $"#{color.R:X2}{color.G:X2}{color.B:X2}";
        }

        var size = (16 * Theme.Scale).ToString("0", CultureInfo.InvariantCulture);
        return $"body{{background:{Of(Theme.Back)};color:{Of(Theme.Text)};font:{size}px/1.5 {WindowFont.ForPages}'Segoe UI Variable Text','Segoe UI',sans-serif;margin:.5em 1em 1em;max-width:50em}}"
            + $"a{{color:{Of(Theme.Text)}}}h1{{font-size:1.7em;font-weight:600;margin:.3em 0}}h2{{font-size:1.4em;font-weight:600;margin-top:1.6em;border-bottom:1px solid {Of(Theme.Line)}}}"
            + "h3{font-size:1.1em;font-weight:600;margin-bottom:.2em}p{margin:.3em 0}li{margin:.3em 0}";
    }
}
