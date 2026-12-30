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
using System.Windows.Media;
using AppleCat.Core;

namespace AppleCat;

/// <summary>How the window itself looks: its font and title bar, and what only some people want.</summary>
internal sealed partial class SettingsWindow
{
    private static readonly int[] _strengths = [5, 10, 15, 20, 25, 30, 40, 50, 60, 80, 100];
    private static readonly int[] _opacities = [100, 95, 90, 85, 80, 70, 60, 50, WindowOpacity.Least];

    /// <summary>The fonts there are, after the usual one. One that is set stays, even when it isn't there.</summary>
    private static string[] FontsWith(string now) => [.. Fonts.SystemFontFamilies.Select(s => s.Source).Append(now).Concat(OwnFonts.All).Where(n => n.Length > 0)
        .Distinct(StringComparer.CurrentCultureIgnoreCase).Order(StringComparer.CurrentCultureIgnoreCase).Prepend("Default")];

    private void AddFrame(Form f)
    {
        var fonts = FontsWith(_p.WindowFont);
        Pick(f, "Window _font", fonts, Math.Max(0, Array.FindIndex(fonts, n => n.Equals(_p.WindowFont, StringComparison.OrdinalIgnoreCase))), (p, v) => p.WindowFont = v <= 0 ? "" : fonts[v]);
        f.AddNote("For lists, menus, dialogs and the status bar. Messages have a font of their own, on the page Message list.");
        Check(f, "Title bar in the colors of the th_eme", _p.ColorsTitleBar, v => _p.ColorsTitleBar = v);
        Check(f, "Draw wit_h the graphics card", _p.UsesGraphicsCard, v => _p.UsesGraphicsCard = v);
        f.AddNote("Turn it off when the window flickers, stays black or has the wrong colors after an update of the graphics driver. The processor draws then.");
        Check(f, "Buttons on the message un_der the mouse", _p.HasMessageButtons, v => _p.HasMessageButtons = v);
    }

    private void AddEffects(Form f)
    {
        Heading(f, "Effects");
        var picture = Text(f, "Back_ground picture behind the messages (a file, empty for none)", _p.BackgroundPicture, _ => { }, t => t.Length == 0 || t == _p.BackgroundPicture ? null : WhyNoPicture(t));
        Keep(() => picture.Text.Trim(), (p, v) => p.BackgroundPicture = Backdrop.PathOf(v));
        picture.LostKeyboardFocus += (_, _) => ShowPreview();
        AddPictureButton(this, f, picture, ShowPreview);
        Percent(f, "_Strength of the picture", _strengths, _p.BackgroundStrength, (p, v) => p.BackgroundStrength = v);
        f.AddNote("A picture makes messages harder to read. It is made as faint as text needs, so a strong one can look the same as a weaker one.");
        Percent(f, "Window opacit_y", _opacities, _p.WindowOpacity, (p, v) => p.WindowOpacity = v);
        f.AddNote("Less than 100% shows what is behind the window, and makes all text harder to read. Dialogs stay solid. Contrast themes have neither this nor a picture.");
        Pick(f, "Mo_ving pictures", ["Never", "While pointed at or selected", "Always, for a few seconds"], (int)_p.Animations, (p, v) => p.Animations = (Motion)v);
        f.AddNote("For GIF files in messages, pictures of people and the picture window. Movement can distract or make people dizzy. When Windows is set to show no animations, nothing moves.");
    }

    /// <summary>What is wrong with a file for the background, or null.</summary>
    internal static string? WhyNoPicture(string typed) =>
        Backdrop.WhyNot(typed) ?? (Backdrops.Read(Backdrop.PathOf(typed)) is null ? "Windows can't read that file as a picture" : null);

    /// <summary>A button that finds a file for the field above it.</summary>
    internal static void AddPictureButton(Window window, Form form, TextBox box, Action? then = null)
    {
        var browse = MakeButton("Browse…", () =>
        {
            var picker = new Microsoft.Win32.OpenFileDialog { Title = "Background picture", Filter = "Pictures|*.png;*.jpg;*.jpeg;*.webp;*.gif;*.bmp|All files|*.*" };
            if (picker.ShowDialog(window) == true)
            {
                box.Text = picker.FileName;
                then?.Invoke();
            }
        });
        browse.HorizontalAlignment = HorizontalAlignment.Left;
        browse.Margin = new Thickness(0, 0, 0, 8);
        AutomationProperties.SetName(browse, "Browse for a background picture");
        form.Children.Add(browse);
    }
}
