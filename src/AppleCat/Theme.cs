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
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using AppleCat.Core;
using Microsoft.Win32;

namespace AppleCat;

/// <summary>Colours and sizes: light, dark, or whatever a contrast theme says.</summary>
internal static class Theme
{
    // Names of what is put into the program's resources.
    public const string Back = "AppleCat.Back";
    public const string Text = "AppleCat.Text";
    public const string Dim = "AppleCat.Dim";
    public const string Selected = "AppleCat.Selected";
    public const string SelectedText = "AppleCat.SelectedText";
    public const string Line = "AppleCat.Line";
    public const string Accent = "AppleCat.Accent";
    public const string AccentText = "AppleCat.AccentText";
    public const string Mention = "AppleCat.Mention";
    public const string Shade = "AppleCat.Shade";
    private const string Focus = "AppleCat.Focus";

    /// <summary>The least height of what can be clicked in a list.</summary>
    public const string Target = "AppleCat.Target";
    public const string RowPadding = "AppleCat.RowPadding";

    private static Preferences _preferences = new();
    private static bool _isDark;

    /// <summary>The name of the color of a part of chat, one of <see cref="ChatColors"/>.</summary>
    public static string Chat(string name) => "AppleCat.Chat." + name;

    /// <summary>Colours or sizes changed.</summary>
    public static event Action? Changed;

    /// <summary>A contrast theme is on, so only its colours are used.</summary>
    public static bool IsContrast { get; private set; }

    /// <summary>
    /// The background that text is hardest to read on: that of a selected line. A colour that can
    /// be read there can be read on the others too.
    /// </summary>
    public static Color TextBackground { get; private set; } = Palette.Light.Selected;

    /// <summary>A font made for people with low vision, which comes with AppleCat.</summary>
    public const string OwnFont = "Atkinson Hyperlegible";

    /// <summary>The font for messages, or Windows' own when there is none of that name.</summary>
    public static FontFamily Family(string name) => name == OwnFont
        ? new FontFamily(new Uri("pack://application:,,,/AppleCat;component/"), "./Fonts/#" + OwnFont + ", Segoe UI") : new FontFamily(name + ", Segoe UI");

    /// <summary>The least height of what can be clicked, or 0 for what it has by itself.</summary>
    public static double TargetSize => _preferences.HasLargeTargets ? 44 : 0;

    /// <summary>What is above and below the rows of lists that aren't messages.</summary>
    public static double RowSpace => _preferences.IsCompact ? 0 : 2;

    /// <summary>The contrast that text has at least.</summary>
    public static double Contrast => _preferences.HasHighContrast ? ReadableColors.Strong : ReadableColors.Enough;

    /// <summary>How much larger than usual everything is.</summary>
    public static double Scale { get; private set; } = 1;

    public static void Start(Preferences preferences)
    {
        // An outline that can be seen, on whatever has the keyboard. The usual ones are faint.
        EventManager.RegisterClassHandler(
            typeof(FrameworkElement), Keyboard.PreviewGotKeyboardFocusEvent, new KeyboardFocusChangedEventHandler(ShowFocus), true);
        SystemEvents.UserPreferenceChanged += (_, _) => Application.Current?.Dispatcher.BeginInvoke(Apply);
        Use(preferences);
    }

    public static void Use(Preferences preferences)
    {
        _preferences = preferences;
        Apply();
    }

    /// <summary>Makes a window's content as large as the user wants it.</summary>
    public static void Size(FrameworkElement content, int percent = 100) => Resize(content, Scale * percent / 100);

    /// <summary>Makes a part of a window larger or smaller than the rest, which has its size already.</summary>
    public static void SizePart(FrameworkElement part, int percent) => Resize(part, percent / 100.0);

    private static void Resize(FrameworkElement element, double scale) => element.LayoutTransform = scale == 1 ? Transform.Identity : new ScaleTransform(scale, scale);

    private static void Apply()
    {
        var app = Application.Current;
        IsContrast = SystemParameters.HighContrast;
        var isDark = _isDark = !IsContrast && (_preferences.Theme == ThemeChoice.Dark || (_preferences.Theme == ThemeChoice.System && IsWindowsDark()));
        var mode = IsContrast ? ThemeMode.None : isDark ? ThemeMode.Dark : ThemeMode.Light;
        if (app.ThemeMode != mode)
        {
            app.ThemeMode = mode;
        }

        Scale = Math.Clamp(_preferences.TextScale * WindowsTextScale(), 0.5, 6);

        var resources = app.Resources;
        void Set(string name, Color color) => Put(resources, name, color);

        if (IsContrast)
        {
            TextBackground = SystemColors.WindowColor;
            Set(Back, SystemColors.WindowColor);
            Set(Text, SystemColors.WindowTextColor);
            Set(Dim, SystemColors.WindowTextColor);
            Set(Selected, SystemColors.HighlightColor);
            Set(SelectedText, SystemColors.HighlightTextColor);
            Set(Line, SystemColors.WindowTextColor);
            Set(Accent, SystemColors.HighlightColor);
            Set(AccentText, SystemColors.HighlightTextColor);
            Set(Mention, SystemColors.WindowColor);
            Set(Shade, SystemColors.WindowColor);
        }
        else
        {
            var c = (isDark, _preferences.HasHighContrast) switch { (true, true) => Palette.StrongDark, (true, _) => Palette.Dark, (_, true) => Palette.StrongLight, _ => Palette.Light };
            TextBackground = c.Selected;
            Set(Back, c.Back);
            Set(Text, c.Text);
            Set(Dim, _preferences.HasFullContrast ? c.Text : c.Dim);
            Set(Selected, c.Selected);
            Set(SelectedText, c.Text);
            Set(Line, c.Line);
            Set(Accent, c.Accent);
            Set(AccentText, c.AccentText);
            Set(Mention, c.Mention);
            Set(Shade, c.Shade);
        }

        PaintChat(resources, _preferences);
        resources[Focus] = FocusStyle();
        resources[Target] = TargetSize;
        resources[RowPadding] = new Thickness(6, RowSpace, 6, RowSpace);
        Changed?.Invoke();
    }

    /// <summary>Puts the colors of chat, as some preferences have them, among the resources of the program or of one control.</summary>
    public static void PaintChat(ResourceDictionary resources, Preferences preferences)
    {
        foreach (var color in ChatColors.All)
        {
            var isDetail = color.Name is "time" or "event" or "bot";
            var its = isDetail && preferences.HasFullContrast && !preferences.Colors.ContainsKey(color.Name) ? ChatColors.All.First(c => c.Name == "text") : color;
            Put(resources, Chat(color.Name), !IsContrast ? Readable.From(ChatColors.Of(preferences, its, _isDark, new Rgb(TextBackground.R, TextBackground.G, TextBackground.B)))
                : color.Name == "link" ? SystemColors.HotTrackColor : SystemColors.WindowTextColor);
        }
    }

    /// <summary>What a color is until the user chooses one.</summary>
    public static Rgb DefaultOf(ChatColor color) => _isDark ? color.Dark : color.Light;

    private static void Put(ResourceDictionary resources, string name, Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        resources[name] = brush;
    }

    private static bool IsWindowsDark() =>
        Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) is 0;

    /// <summary>Text size in Windows' accessibility settings, which WPF doesn't follow by itself.</summary>
    private static double WindowsTextScale() =>
        Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Accessibility", "TextScaleFactor", 100) is int percent
            ? Math.Clamp(percent, 100, 225) / 100.0 : 1;

    private static Style FocusStyle()
    {
        var outline = new FrameworkElementFactory(typeof(Rectangle));
        outline.SetValue(Shape.StrokeThicknessProperty, _preferences.HasThickFocus ? 4.0 : 2.0);
        outline.SetValue(FrameworkElement.MarginProperty, new Thickness(0));
        outline.SetValue(UIElement.SnapsToDevicePixelsProperty, true);
        outline.SetResourceReference(Shape.StrokeProperty, Text);
        var style = new Style();
        style.Setters.Add(new Setter(Control.TemplateProperty, new ControlTemplate { VisualTree = outline }));
        style.Seal();
        return style;
    }

    private static void ShowFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        // Tree items would get it around everything below them, and menus show their own.
        if (ReferenceEquals(sender, e.NewFocus) && sender is Control control and not (Window or TreeViewItem or MenuItem))
        {
            control.SetResourceReference(FrameworkElement.FocusVisualStyleProperty, Focus);
        }
    }
}

/// <summary>The colours of one theme.</summary>
internal sealed record Palette(
    Color Back, Color Text, Color Dim, Color Selected, Color Line, Color Accent, Color AccentText, Color Mention, Color Shade)
{
    public static Palette Light { get; } = Of(0xFFFFFF, 0x1A1A1A, 0x595959, 0xCCE4F7, 0x8A8A8A, 0x0B5CAD, 0xFFFFFF, 0xFFF3C4, 0xF2F2F2);

    public static Palette Dark { get; } = Of(0x1E1E1E, 0xF2F2F2, 0xCACACA, 0x264F78, 0x808080, 0x6CB8FF, 0x101010, 0x4A3F12, 0x2B2B2B);

    /// <summary>Everything at 7 to 1 or more, and lines and marks that stand out.</summary>
    public static Palette StrongLight { get; } = Of(0xFFFFFF, 0x000000, 0x000000, 0xFFE680, 0x000000, 0x003A75, 0xFFFFFF, 0xFFF3C4, 0xF2F2F2);

    public static Palette StrongDark { get; } = Of(0x000000, 0xFFFFFF, 0xFFFFFF, 0x003A75, 0xFFFFFF, 0xFFE14D, 0x000000, 0x332900, 0x141414);

    private static Palette Of(params int[] c) => new(
        Readable.Rgb(c[0]), Readable.Rgb(c[1]), Readable.Rgb(c[2]), Readable.Rgb(c[3]), Readable.Rgb(c[4]),
        Readable.Rgb(c[5]), Readable.Rgb(c[6]), Readable.Rgb(c[7]), Readable.Rgb(c[8]));
}
