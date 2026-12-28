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
using AppleCat.Core;

namespace AppleCat;

/// <summary>How messages are put together: those that are spoken, for every network or for one, and what the lines of the message list look like and how they read.</summary>
internal sealed class FormatsWindow : Dialog
{
    private readonly FormatSet _set;
    private readonly SpeechFormats? _inherited;
    private readonly List<(SpeechFormat Format, TextBox Box)> _boxes = [];
    private readonly ComboBox _presets;
    private readonly TextBox _examples;
    private readonly List<SpeechFormats?> _sets;
    private SpeechFormats _own;
    private bool _isFilling;

    internal FormatsWindow(Window? owner, FormatSet set, SpeechFormats formats, SpeechFormats? inherited)
        : base(owner, set == SpeechFormats.List ? "Message formats" : set == SpeechFormats.Reading ? "Reading order" : "Speech formats")
    {
        (_set, _inherited, _own) = (set, inherited, formats.Copy());
        var f = new Form();
        var names = new List<string> { "Custom" };
        _sets = [null];
        if (inherited is not null)
        {
            names.Add("Same as in the settings");
            _sets.Add(inherited);
        }

        foreach (var (name, formatsOfPreset) in set.Presets)
        {
            names.Add(name);
            _sets.Add(formatsOfPreset);
        }

        _presets = f.AddChoice("_Preset", names, 0);
        foreach (var format in set.All)
        {
            var box = f.AddText((set == SpeechFormats.Speech ? Labels : ListLabels)[format.Name], SpeechFormats.InUse(format, formats, inherited));
            box.TextChanged += (_, _) => Changed();
            _boxes.Add((format, box));
        }

        f.AddNote("Use {nick}, {role}, {sign}, {channel}, {network}, {time}, {mention} and {message}. {mention} is the word mention, when a message is one. {sign} is the channel's sign for the role, such as @. "
                + "Text in [square brackets] is left out when its name has nothing to say. Type [[ and ]] for brackets that are always there.");
        _examples = f.AddText("E_xamples", "", hasLines: true);
        _examples.IsReadOnly = true;
        _examples.MaxLines = 8;
        _presets.SelectedIndex = Math.Max(0, _sets.FindIndex(s => s is not null && SpeechFormats.Is(set, formats, inherited, s)));
        _presets.SelectionChanged += (_, _) => FillIn();
        ShowExamples();
        Fill(f, MakeButton("OK", Accept, isDefault: true), MakeButton("Cancel", () => { }, isCancel: true));
        Loaded += (_, _) => _presets.Focus();
    }

    private static Dictionary<string, string> Labels { get; } = new()
    {
        ["message"] = "C_urrent conversation",
        ["channel"] = "Other _channels, and in the background",
        ["private"] = "P_rivate messages from elsewhere",
        ["action"] = "_Actions",
        ["notice"] = "_Notices",
        ["event"] = "_Joins, parts and other events",
    };

    private static Dictionary<string, string> ListLabels { get; } = new()
    {
        ["message"] = "_Messages",
        ["channel"] = "Messages from other _conversations",
        ["action"] = "_Actions",
        ["notice"] = "_Notices",
        ["event"] = "_Joins, parts and other events",
    };

    /// <summary>
    /// The presets on a page of their own, where they are found at once, with the button to write one's
    /// own under them. Custom is there while a format is the user's own.
    /// </summary>
    public static void AddTo(Form f, Window owner, FormatSet set, string label, Func<SpeechFormats> read, Action<SpeechFormats> keep, SpeechFormats? inherited = null)
    {
        SpeechFormats? own = null;
        var isShowing = false;
        var presets = set.Presets.ToList();
        var first = inherited is null ? 1 : 2;
        List<string> names = ["Custom, from the button below"];
        if (inherited is not null)
        {
            names.Add("Same as in the settings");
        }

        var box = f.AddChoice(label, [.. names, .. presets.Select(p => p.Name)], 0);
        void Show()
        {
            var now = read();
            var at = inherited is not null && set.All.All(x => SpeechFormats.InUse(x, now, inherited) == SpeechFormats.InUse(x, new(), inherited)) ? 1
                : presets.FindIndex(p => SpeechFormats.Is(set, now, inherited, p.Formats)) is >= 0 and var preset ? preset + first : 0;
            own = at == 0 ? now : own;
            isShowing = true;
            box.SelectedIndex = at;
            isShowing = false;
        }

        // What is the same anyway goes on following the settings.
        SpeechFormats Chosen(SpeechFormats preset)
        {
            var chosen = new SpeechFormats();
            foreach (var format in set.All)
            {
                var text = Shown(format, preset);
                format.Write(chosen, text == SpeechFormats.InUse(format, new(), inherited) ? "" : text);
            }

            return chosen;
        }

        Show();
        box.SelectionChanged += (_, _) =>
        {
            if (!isShowing && box.SelectedIndex >= 0)
            {
                // Custom brings back what the user wrote. Without that, the last preset stays, to be changed with the button.
                keep(box.SelectedIndex >= first ? Chosen(presets[box.SelectedIndex - first].Formats) : box.SelectedIndex > 0 ? new() : own ?? read());
            }
        };
        f.Children.Add(Button(owner, set, read, v =>
        {
            keep(v);
            Show();
        }, inherited));
    }

    /// <summary>A button that opens this, and hands on what was chosen.</summary>
    public static Button Button(Window owner, FormatSet set, Func<SpeechFormats> read, Action<SpeechFormats> keep, SpeechFormats? inherited)
    {
        var button = MakeButton(set == SpeechFormats.List ? "Messa_ge formats…" : set == SpeechFormats.Reading ? "Message list reading _order…" : "Speech fo_rmats…", () =>
        {
            var window = new FormatsWindow(owner, set, read(), inherited);
            if (window.ShowDialog() == true)
            {
                keep(window._own);
            }
        });
        button.HorizontalAlignment = HorizontalAlignment.Left;
        button.Margin = new Thickness(0, 0, 0, 8);
        return button;
    }

    /// <summary>What a set has for one of them. The presets are the same whatever the settings have.</summary>
    private static string Shown(SpeechFormat format, SpeechFormats set) => SpeechFormats.InUse(format, set, null);

    private SpeechFormats Typed()
    {
        var typed = new SpeechFormats();
        foreach (var (format, box) in _boxes)
        {
            // What is the same anyway goes on following the settings.
            var text = box.Text.Trim();
            format.Write(typed, text == SpeechFormats.InUse(format, new(), _inherited) ? "" : text);
        }

        return typed;
    }

    private void Changed()
    {
        if (!_isFilling)
        {
            _own = Typed();
            _isFilling = true;
            _presets.SelectedIndex = 0;
            _isFilling = false;
            ShowExamples();
        }
    }

    private void FillIn()
    {
        if (_isFilling || _presets.SelectedIndex < 0)
        {
            return;
        }

        // Custom brings back what was typed.
        var set = _sets[_presets.SelectedIndex];
        _isFilling = true;
        foreach (var (format, box) in _boxes)
        {
            box.Text = set is null ? SpeechFormats.InUse(format, _own, _inherited) : Shown(format, set);
        }

        _isFilling = false;
        ShowExamples();
    }

    private void ShowExamples() => _examples.Text = SpeechFormats.Examples(_set, Typed(), _inherited);

    private void Accept()
    {
        foreach (var (_, box) in _boxes)
        {
            if (SpeechFormats.WhyNot(box.Text.Trim()) is { } problem)
            {
                MessageBox.Show(this, problem + ".", Title, MessageBoxButton.OK, MessageBoxImage.Warning);
                box.Focus();
                box.SelectAll();
                return;
            }
        }

        _own = Typed();
        DialogResult = true;
    }
}
