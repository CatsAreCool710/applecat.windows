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
    public const string Found = "AppleCat.Found";
    public const string FoundText = "AppleCat.FoundText";
    private const string Focus = "AppleCat.Focus";

    /// <summary>The least height of what can be clicked in a list.</summary>
    public const string Target = "AppleCat.Target";
    public const string RowPadding = "AppleCat.RowPadding";

    private static Preferences _preferences = new();

    /// <summary>Those in use.</summary>
    public static Preferences Preferences => _preferences;

    /// <summary>The colors in use, apart from contrast themes.</summary>
    public static WindowColors Colors { get; private set; } = WindowColors.Light;

    /// <summary>The colors that windows have with some preferences.</summary>
    public static WindowColors ColorsOf(Preferences preferences) => ReferenceEquals(preferences, _preferences) ? Colors : WindowColors.Of(preferences, IsWindowsDark());

    /// <summary>The name of the color of a part of chat, one of <see cref="ChatColors"/>.</summary>
    public static string Chat(string name) => "AppleCat.Chat." + name;

    /// <summary>The name of the color of a conversation in which something is new.</summary>
    public static string Activity(ActivityKind kind) => "AppleCat.Activity." + kind;

    /// <summary>Colours or sizes changed.</summary>
    public static event Action? Changed;

    /// <summary>A contrast theme is on, so only its colours are used.</summary>
    public static bool IsContrast { get; private set; }

    /// <summary>The background of windows.</summary>
    public static Color Background { get; private set; } = Readable.From(WindowColors.Light.Back);

    /// <summary>
    /// The background that text is hardest to read on, such as that of a mention or a selected row.
    /// </summary>
    public static Color TextBackground { get; private set; } = Readable.From(WindowColors.Light.Hardest);

    /// <summary>
    /// What text is fitted to with some preferences: the background it is hardest to read on, and the
    /// contrast it has there at least. The preview in the settings has others than those in use.
    /// </summary>
    public static (Color Background, double Contrast) FitOf(Preferences preferences) =>
        (IsContrast || ReferenceEquals(preferences, _preferences) ? TextBackground : Readable.From(WindowColors.Of(preferences, IsWindowsDark()).Hardest), ContrastOf(preferences));

    /// <summary>Both white and black can fit a gray selection. Keep the one that fits the other rows too.</summary>
    public static Rgb ForText(Preferences preferences, Rgb wanted)
    {
        var colors = ColorsOf(preferences);
        var contrast = ContrastOf(preferences);
        var made = ReadableColors.On(colors.Hardest, wanted, contrast);
        return ReadableColors.Contrast(made, colors.Back) >= contrast && ReadableColors.Contrast(made, colors.Selected) >= contrast
            && ReadableColors.Contrast(made, colors.Mention) >= contrast && ReadableColors.Contrast(made, colors.Shade) >= contrast
            ? made : colors.Text;
    }

    /// <summary>The font for messages, or Windows' own when there is none of that name.</summary>
    public static FontFamily Family(string name) => OwnFonts.FilesOf(name) is { } files
        ? new FontFamily(new Uri(System.IO.Path.Combine(AppContext.BaseDirectory, "Fonts", files.Folder) + "\\"), "./#" + OwnFonts.Find(name) + ", Segoe UI") : new FontFamily(name + ", Segoe UI");

    /// <summary>The least height of what can be clicked, or 0 for what it has by itself.</summary>
    public static double TargetSize => _preferences.HasLargeTargets ? 44 : 0;

    /// <summary>What is above and below the rows of lists that aren't messages.</summary>
    public static double RowSpace => _preferences.IsCompact ? 0 : 2;

    /// <summary>The contrast that text has at least.</summary>
    public static double Contrast => ContrastOf(_preferences);

    private static double ContrastOf(Preferences preferences) => preferences.HasHighContrast ? ReadableColors.Strong : ReadableColors.Enough;

    /// <summary>How much larger than usual everything is.</summary>
    public static double Scale { get; private set; } = 1;

    public static void Start(Preferences preferences)
    {
        // An outline that can be seen, on whatever has the keyboard. The usual ones are faint.
        EventManager.RegisterClassHandler(
            typeof(FrameworkElement), Keyboard.PreviewGotKeyboardFocusEvent, new KeyboardFocusChangedEventHandler(ShowFocus), true);
        FieldText.NeverOverwrite();
        SystemEvents.UserPreferenceChanged += (_, _) => WindowsChanged();
        Use(preferences);
    }

    private static int _waiting;
    private static WindowsLook? _last;

    private sealed record WindowsLook(
        bool IsContrast, bool IsDark, Rgb Accent, double Scale,
        Color Back, Color Text, Color Selected, Color SelectedText, Color Link,
        string MessageFont, string MenuFont, string StatusFont, double MessageSize, double MenuSize, double StatusSize);

    private static WindowsLook LookOfWindows(Rgb? accent = null) => new(
        SystemParameters.HighContrast, IsWindowsDark(), accent ?? new Rgb(SystemColors.AccentColor.R, SystemColors.AccentColor.G, SystemColors.AccentColor.B), WindowsTextScale(),
        SystemColors.WindowColor, SystemColors.WindowTextColor, SystemColors.HighlightColor, SystemColors.HighlightTextColor, SystemColors.HotTrackColor,
        SystemFonts.MessageFontFamily.Source, SystemFonts.MenuFontFamily.Source, SystemFonts.StatusFontFamily.Source,
        SystemFonts.MessageFontSize, SystemFonts.MenuFontSize, SystemFonts.StatusFontSize);

    internal static void WindowsChanged(Rgb? accent = null)
    {
        if (Application.Current?.Dispatcher is not { } dispatcher || Interlocked.Exchange(ref _waiting, 1) != 0)
        {
            return;
        }

        dispatcher.BeginInvoke(() =>
        {
            Volatile.Write(ref _waiting, 0);
            var look = LookOfWindows(accent);
            if (_last != look)
            {
                Apply(look);
            }
        });
    }

    public static void Use(Preferences preferences)
    {
        _preferences = preferences;
        Apply(LookOfWindows());
    }

    /// <summary>Makes a window's content as large as the user wants it.</summary>
    public static void Size(FrameworkElement content, int percent = 100)
    {
        Resize(content, Scale * percent / 100);
        WindowFont.Dress(content);
    }

    /// <summary>Makes a part of a window larger or smaller than the rest, which has its size already.</summary>
    public static void SizePart(FrameworkElement part, int percent) => Resize(part, percent / 100.0);

    private static void Resize(FrameworkElement element, double scale) => element.LayoutTransform = scale == 1 ? Transform.Identity : new ScaleTransform(scale, scale);

    private static void Apply(WindowsLook look)
    {
        _last = look;
        System.Windows.Media.RenderOptions.ProcessRenderMode = Preferences.UsesGraphicsCard ? System.Windows.Interop.RenderMode.Default : System.Windows.Interop.RenderMode.SoftwareOnly;
        var app = Application.Current;
        IsContrast = look.IsContrast;
        Accents.System = look.Accent;
        var colors = Colors = WindowColors.Of(_preferences, look.IsDark);
        var isDark = !IsContrast && colors.IsDark;
        var mode = IsContrast ? ThemeMode.None : isDark ? ThemeMode.Dark : ThemeMode.Light;
        if (app.ThemeMode != mode)
        {
            app.ThemeMode = mode;
        }

        Scale = Math.Clamp(_preferences.TextScale * look.Scale, 0.5, 6);

        Background = IsContrast ? SystemColors.WindowColor : Readable.From(colors.Back);
        var resources = app.Resources;
        WindowFont.Use(resources, _preferences);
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
            Set(Found, SystemColors.HighlightColor);
            Set(FoundText, SystemColors.HighlightTextColor);
        }
        else
        {
            TextBackground = Readable.From(colors.Hardest);
            PaintWindow(resources, colors);
        }

        // Buttons and check boxes have the accent color of Windows, until the user has one here.
        var hasAccent = !IsContrast && ChatColors.OwnOf(_preferences, "accent") is not null;
        foreach (var (name, color, part) in _accents)
        {
            if (hasAccent)
            {
                var brush = new SolidColorBrush(Readable.From(color ? colors.Accent : colors.AccentText)) { Opacity = part };
                brush.Freeze();
                resources[name] = brush;
            }
            else
            {
                resources.Remove(name);
            }
        }

        PaintChat(resources, _preferences, colors);
        resources[Focus] = FocusStyle();

        // They are windows of their own, which the size of the one below doesn't reach.
        var tip = new Style(typeof(ToolTip));
        tip.Setters.Add(new Setter(FrameworkElement.LayoutTransformProperty, Scale == 1 ? Transform.Identity : new ScaleTransform(Scale, Scale)));
        resources.Remove(typeof(ToolTip));
        tip.BasedOn = app.TryFindResource(typeof(ToolTip)) as Style;
        resources[typeof(ToolTip)] = tip;
        resources[Target] = TargetSize;
        resources[RowPadding] = new Thickness(6, RowSpace, 6, RowSpace);
        Changed?.Invoke();
    }

    private static void PaintWindow(ResourceDictionary resources, WindowColors c)
    {
        foreach (var (name, color) in new[]
        {
            (Back, c.Back), (Text, c.Text), (Dim, c.Dim), (Selected, c.Selected), (SelectedText, c.Text), (Line, c.Line),
            (Accent, c.Accent), (AccentText, c.AccentText), (Mention, c.Mention), (Shade, c.Shade), (Found, c.Found), (FoundText, c.FoundText),
        })
        {
            Put(resources, name, Readable.From(color));
        }
    }

    /// <summary>Puts all colors that some preferences have among the resources of one control, to show what they look like.</summary>
    public static void PaintPreview(ResourceDictionary resources, Preferences preferences)
    {
        if (!IsContrast)
        {
            var colors = WindowColors.Of(preferences, IsWindowsDark());
            PaintWindow(resources, colors);
            PaintChat(resources, preferences, colors);
        }
    }

    /// <summary>Puts the colors of chat, as some preferences have them, among the resources of the program or of one control.</summary>
    private static void PaintChat(ResourceDictionary resources, Preferences preferences, WindowColors colors)
    {
        foreach (var color in ChatColors.All)
        {
            var isDetail = color.Name is "time" or "event" or "bot";
            var its = isDetail && preferences.HasFullContrast && ChatColors.OwnOf(preferences, color.Name) is null ? ChatColors.All.First(c => c.Name == "text") : color;
            Put(resources, Chat(color.Name), !IsContrast ? Readable.From(ChatColors.Of(preferences, its, colors))
                : color.Name == "link" ? SystemColors.HotTrackColor : SystemColors.WindowTextColor);
        }

        foreach (var kind in Enum.GetValues<ActivityKind>())
        {
            if (!IsContrast && ChatColors.OfActivity(preferences, kind, colors) is { } its)
            {
                Put(resources, Activity(kind), Readable.From(its));
            }
        }
    }

    /// <summary>What a color is with some preferences: the user's own, that of their theme, or the usual one.</summary>
    public static Rgb NowOf(ChatColor color, Preferences preferences) => ChatColors.OwnOf(preferences, color.Name)
        ?? (WindowColors.Of(preferences, IsWindowsDark()).IsDark ? color.Dark : color.Light);

    /// <summary>The names that WPF's own styles have for the accent color and what is on it: the color itself or the text, and how much of it.</summary>
    private static readonly (string Name, bool IsAccent, double Part)[] _accents =
    [
        ("AccentFillColorDefaultBrush", true, 1), ("AccentFillColorSecondaryBrush", true, 0.9), ("AccentFillColorTertiaryBrush", true, 0.8),
        ("AccentFillColorSelectedTextBackgroundBrush", true, 1), ("AccentTextFillColorPrimaryBrush", true, 1), ("AccentTextFillColorSecondaryBrush", true, 1),
        ("AccentTextFillColorTertiaryBrush", true, 1), ("TextOnAccentFillColorPrimaryBrush", false, 1), ("TextOnAccentFillColorSecondaryBrush", false, 0.8),
        ("TextOnAccentFillColorSelectedTextBrush", false, 1),
    ];

    private static void Put(ResourceDictionary resources, string name, Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        resources[name] = brush;
    }

    /// <summary>Windows is set to dark for programs.</summary>
    internal static bool IsWindowsDark() =>
        Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) is 0;

    /// <summary>Text size in Windows' accessibility settings, which WPF doesn't follow by itself.</summary>
    private static double WindowsTextScale() =>
        Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Accessibility", "TextScaleFactor", 100) is int percent
            ? Math.Clamp(percent, 100, 225) / 100.0 : 1;

    /// <summary>
    /// Two lines, one in the color of text and one in that of the background. Whatever is under them,
    /// such as a button in the accent color, at least one of them stands out.
    /// </summary>
    private static Style FocusStyle()
    {
        var width = _preferences.HasThickFocus ? 4.0 : 2.0;
        static FrameworkElementFactory Line(double width, double inside, string color)
        {
            var line = new FrameworkElementFactory(typeof(Rectangle));
            line.SetValue(Shape.StrokeThicknessProperty, width);
            line.SetValue(FrameworkElement.MarginProperty, new Thickness(inside));
            line.SetValue(UIElement.SnapsToDevicePixelsProperty, true);
            line.SetResourceReference(Shape.StrokeProperty, color);
            return line;
        }

        var outline = new FrameworkElementFactory(typeof(Grid));
        outline.AppendChild(Line(width, 0, Text));
        outline.AppendChild(Line(1, width, Back));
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
