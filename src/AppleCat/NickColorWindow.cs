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
using System.Windows.Interop;
using AppleCat.Core;

namespace AppleCat;

/// <summary>The color of someone's nick on a network: a name, a number, one from Windows' own dialog, or the automatic one.</summary>
internal sealed class NickColorWindow : Dialog
{
    private readonly ChatNetwork _network;
    private readonly TextBox? _who;
    private readonly TextBox _color;
    private readonly TextBlock _sample = new() { Text = "What it looks like", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 8) };

    /// <param name="nick">Whose color it is, or empty to ask for the nick too.</param>
    public NickColorWindow(Window? owner, ChatNetwork network, string nick)
        : base(owner, nick.Length == 0 ? "Add nick color" : $"Color of {nick}")
    {
        (_network, Nick) = (network, nick);
        var form = new Form();
        _who = nick.Length == 0 ? form.AddText("_Nick", "") : null;
        var blank = _who is null ? " (blank for automatic)" : "";
        _color = form.AddText("Color name or n_umber, such as purple or #8000FF" + blank, network.ColorNameOf(nick) ?? "");
        form.Children.Add(ColorFields.Buttons(this, _color, network.App.Announcer.Answer, "C_hoose…", _who is not null ? [] : [MakeButton("_Automatic", () =>
        {
            _color.Text = "";
            network.App.Announcer.Answer("Automatic color");
        })]));
        form.Children.Add(_sample);
        form.AddNote($"This is for {network.Title}. It is made lighter or darker when it couldn't be read.");
        _color.TextChanged += (_, _) => ShowSample();
        if (_who is not null)
        {
            _who.TextChanged += (_, _) => ShowSample();
        }

        ShowSample();
        Fill(form, MakeButton("OK", Accept, isDefault: true), MakeButton("Cancel", () => { }, isCancel: true));
        Loaded += (_, _) => (_who ?? _color).Focus();
    }

    public string Nick { get; private set; }

    /// <summary>What it came to, in words.</summary>
    public string Said => $"{Nick}: {_network.ColorNameOf(Nick) ?? "automatic color"}";

    private void ShowSample()
    {
        var preferences = _network.App.Preferences;
        var nick = _who?.Text.Trim() ?? Nick;
        var (back, contrast) = Theme.FitOf(preferences);
        var brush = Theme.IsContrast ? null
            : !NickColors.IsNone(_color.Text) && ChatColors.Parse(_color.Text) is { } own ? ConversationColors.Brush(ReadableColors.On(new(back.R, back.G, back.B), own, contrast))
            : ConversationColors.OfNick(null, nick, _network.Names.Equals(nick, _network.Nick), preferences);
        if (brush is null)
        {
            _sample.SetResourceReference(TextBlock.ForegroundProperty, Theme.Text);
        }
        else
        {
            _sample.Foreground = brush;
        }
    }

    private void Accept()
    {
        var nick = _who?.Text.Trim() ?? Nick;
        if (_who is not null && NickColors.WhyNotNick(nick) is { } bad)
        {
            Refuse(bad + ".", _who);
        }
        else if (_who is not null && NickColors.IsNone(_color.Text))
        {
            Refuse("Type a color, such as purple.", _color);
        }
        else if (_network.SetNickColor(nick, _color.Text) is { } wrong)
        {
            Refuse(wrong + ".", _color);
        }
        else
        {
            Nick = nick;
            DialogResult = true;
        }
    }
}

/// <summary>What goes with a text field for a color.</summary>
internal static class ColorFields
{
    /// <summary>A field that shows the color, a button that finds one in Windows' own dialog, and more buttons.</summary>
    /// <param name="say">Tells of the change, as focus isn't on the text.</param>
    public static WrapPanel Buttons(Window window, TextBox color, Action<string> say, string choose, params Button[] more)
    {
        var swatch = new Border { Width = 28, Height = 16, BorderThickness = new Thickness(1), Margin = new Thickness(0, 4, 0, 0) };
        swatch.SetResourceReference(Border.BorderBrushProperty, Theme.Line);
        Rgb? Now() => NickColors.IsNone(color.Text) ? null : ChatColors.Parse(color.Text);
        void ShowNow()
        {
            swatch.Background = Now() is { } now ? ConversationColors.Brush(now) : null;
            swatch.Visibility = swatch.Background is null ? Visibility.Hidden : Visibility.Visible;
        }

        color.TextChanged += (_, _) => ShowNow();
        ShowNow();
        var button = new FieldButton { Content = choose, MinWidth = 80, Margin = new Thickness(8, 4, 0, 0), Padding = new Thickness(8, 4, 8, 4) };
        button.Click += (_, _) =>
        {
            if (ColorPicker.Ask(new WindowInteropHelper(window).Handle, Now() ?? Rgb.From(0x800080)) is { } chosen)
            {
                color.Text = ChatColors.Write(chosen);
                say(color.Text);
            }
        };
        var all = new WrapPanel { Margin = new Thickness(0, 0, 0, 8), Children = { swatch, button } };
        foreach (var other in more)
        {
            all.Children.Add(other);
        }

        return all;
    }
}
