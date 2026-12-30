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
using AppleCat.Core;

namespace AppleCat;

/// <summary>What matters most at the first start, on one page. All of it is in the settings too.</summary>
internal sealed class SetupWindow : Dialog
{
    private static readonly double[] Sizes = [1, 1.25, 1.5, 2, 2.5, 3];

    private readonly ChatApp _app;
    private readonly TextBox _nick;
    private readonly string _previous;
    private readonly List<Action> _apply = [];

    public SetupWindow(Window owner, ChatApp app)
        : base(owner, "Set up AppleCat")
    {
        _app = app;
        var p = app.Preferences;
        var f = new Form();
        _previous = app.UsualNick;
        _nick = f.AddText("_Nick", _previous, purpose: InputScopeNameValue.LogOnName);
        Choice(f, "_Theme", ["Same as Windows", "Light", "Dark"], (int)p.Theme, v => p.Theme = (ThemeChoice)v);
        var size = Array.FindIndex(Sizes, s => s >= p.TextScale);
        Choice(f, "Text si_ze", Sizes.Select(s => s.ToString("P0", System.Globalization.CultureInfo.CurrentCulture)), size < 0 ? Sizes.Length - 1 : size, v =>
        {
            // Left alone, one that isn't in the list stays.
            if (v != size)
            {
                p.TextScale = Sizes[v];
            }
        });
        Choice(f, "_Message layout", ["Nick and message in one line", "Nicks in a column", "Nick above the messages", "Custom"], (int)p.Layout, v => p.Layout = (MessageLayout)v);
        Check(f, "_Speech (with a screen reader)", p.Speaks, v => p.Speaks = v);
        Check(f, "Speak incoming messages when AppleCat is in the _background", p.SpeaksInBackground, v => p.SpeaksInBackground = v);
        var profiles = SoundProfiles.List(p);
        var now = p.PlaysSounds ? 1 + profiles.IndexOf(SoundProfiles.Current(p)) : 0;
        Choice(f, "S_ounds", profiles.Select(o => o.ToString()).Prepend("Off"), now, v =>
        {
            if (v != now)
            {
                p.PlaysSounds = v > 0;
                _ = v > 0 ? SoundProfiles.Use(p, profiles[v - 1].Name) : null;
            }
        });
        Check(f, "Save message _history on this computer", p.KeepsHistory, v => p.KeepsHistory = v);
        Check(f, "_Keep running in the notification area when closed", p.KeepsRunning, v => p.KeepsRunning = v);
        // Settings has a schedule for each. Others than these two are told, and stay until this is changed.
        var schedules = Schedules(p);
        var updates = f.AddCheck("Check for _updates of AppleCat, scripts and plugins once a day" + schedules, p.UpdateCheck != UpdateCheck.Never);
        if (schedules.Length > 0)
        {
            (updates.IsThreeState, updates.IsChecked) = (true, null);
        }

        var checks = updates.IsChecked;
        _apply.Add(() =>
        {
            if (updates.IsChecked is { } isOn && isOn != checks)
            {
                p.UpdateCheck = p.ExtensionCheck = isOn ? UpdateCheck.Daily : UpdateCheck.Never;
            }
        });
        InWindows(f, "Start with _Windows", Registration.Own.StartsWithWindows, Registration.Own.StartWithWindows);
        InWindows(f, "Open irc: _links with AppleCat", Registration.Own.OpensLinks, v =>
        {
            Registration.Own.OpenLinks(v);
            WantsLinks = v;
        });
        Fill(f, MakeButton("OK", Accept, isDefault: true), MakeButton("Cancel", () => { }, isCancel: true));
        Loaded += (_, _) => _nick.Focus();
    }

    /// <summary>The user turned links on here, and Windows may have to be asked for them.</summary>
    public bool WantsLinks { get; private set; }

    /// <summary>What is checked when, if that is neither both once a day nor both never.</summary>
    internal static string Schedules(Preferences p)
    {
        static string Often(UpdateCheck check) => check switch
        {
            UpdateCheck.Never => "never",
            UpdateCheck.Daily => "every day",
            UpdateCheck.Weekly => "every week",
            _ => "at each start",
        };
        return p.UpdateCheck == p.ExtensionCheck && p.UpdateCheck is UpdateCheck.Never or UpdateCheck.Daily ? ""
            : $" (now AppleCat {Often(p.UpdateCheck)}, scripts and plugins {Often(p.ExtensionCheck)})";
    }

    private void Choice(Form form, string label, IEnumerable<string> choices, int value, Action<int> keep)
    {
        var box = form.AddChoice(label, choices, value);
        _apply.Add(() => keep(Math.Max(0, box.SelectedIndex)));
    }

    private void Check(Form form, string label, bool value, Action<bool> keep)
    {
        var box = form.AddCheck(label, value);
        _apply.Add(() => keep(box.IsChecked == true));
    }

    private void InWindows(Form form, string label, bool value, Action<bool> keep)
    {
        var box = form.AddCheck(label, value);
        _apply.Add(() =>
        {
            if ((box.IsChecked == true) != value && Registration.Try(() => keep(!value)) is { } problem)
            {
                _app.Announcer.Answer(problem);
            }
        });
    }

    private void Accept()
    {
        if (ApplyNick(question => MessageBox.Show(this, question, Title, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes,
            text => Refuse(text, _nick)))
        {
            _apply.ForEach(a => a());
            DialogResult = true;
        }
    }

    internal bool ApplyNick(Func<string, bool> agrees, Action<string> refuse)
    {
        var nick = _nick.Text.Trim();
        if (nick.Length == 0)
        {
            return true;
        }

        if (nick != _previous)
        {
            var (problem, question) = Nicks.WhyDoubtful(nick);
            if (problem is not null)
            {
                refuse(problem + ".");
                return false;
            }

            if (question is not null && !agrees(question))
            {
                _nick.Focus();
                return false;
            }

            _app.ChangeUsualNick(_previous, nick);
        }

        _app.UseNick(nick);

        return true;
    }
}
