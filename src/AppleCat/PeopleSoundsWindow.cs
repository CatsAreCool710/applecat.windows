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

using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using AppleCat.Core;

namespace AppleCat;

/// <summary>The sounds that the user imported, for people to have. Everything is done at once.</summary>
internal sealed class PeopleSoundsWindow : Dialog
{
    private const string Named = "Manage people sounds";

    private readonly RowList _list = new("Sounds for people") { Height = 260, MinWidth = 360 };
    private readonly string _folder;
    private readonly Action<string> _say;
    private readonly Func<OwnSound, IEnumerable<string>> _whoHas;
    private readonly Action<OwnSound, string> _rename;

    /// <param name="hear">Plays a sound by its name.</param>
    /// <param name="whoHas">The people that have a sound now.</param>
    /// <param name="rename">Gives a sound another name, everywhere.</param>
    public PeopleSoundsWindow(Window? owner, string folder, Action<string> hear, Action<string> say, Func<OwnSound, IEnumerable<string>> whoHas, Action<OwnSound, string> rename)
        : base(owner, Named)
    {
        (_folder, _say, _whoHas, _rename) = (folder, say, whoHas, rename);
        var form = new Form();
        form.Add("_Sounds for people", _list);
        Refill();
        _list.Chosen += _ => With(s => hear(s.Name));
        _list.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Delete)
            {
                e.Handled = true;
                Remove();
            }
        };
        var buttons = new WrapPanel { Margin = new Thickness(0, 0, 0, 12) };
        var import = MakeButton("_Import…", Import);
        import.Margin = new Thickness(0);
        buttons.Children.Add(import);
        buttons.Children.Add(MakeButton("_Hear", () => With(s => hear(s.Name))));
        buttons.Children.Add(MakeButton("Re_name…", Rename));
        buttons.Children.Add(MakeButton("_Remove", Remove));
        form.Children.Add(buttons);
        form.AddNote("AppleCat keeps a copy of each, so they still play when the files are gone. A zip file can bring many at once.");
        Fill(form, MakeButton("Close", () => { }, isCancel: true));
        Loaded += (_, _) => _list.FocusRow();
    }

    private void Refill(string? at = null)
    {
        _list.Refill([.. OwnSounds.List(_folder).Select(s => new Row(s, Phrases.Join(_whoHas(s).Distinct(StringComparer.OrdinalIgnoreCase))))], r => r.Sound.Name);
        if (at is not null && _list.Rows<Row>().FirstOrDefault(r => r.Sound.Name.Equals(at, StringComparison.OrdinalIgnoreCase)) is { } row)
        {
            _list.FocusRow(row);
        }
    }

    private void With(Action<OwnSound> act)
    {
        if (_list.SelectedItem is not Row row)
        {
            _say("No sound is selected");
            return;
        }

        try
        {
            act(row.Sound);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, e.Message, Named, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void Import()
    {
        if (SoundPicker.Import(this, _folder) is { Count: > 0 } added)
        {
            Refill(added[0].Name);
            _say($"{Wording.Count(added.Count, "sound", "sounds")} imported");
        }
    }

    private void Rename() => With(sound =>
    {
        if (AskWindow.For(this, "Rename sound", "_Name", sound.Name, t => OwnSounds.WhyNot(_folder, t.Trim(), sound.Name)) is { } typed && typed.Trim() is var name && name != sound.Name)
        {
            _rename(sound, name);
            Refill(name);
        }
    });

    private void Remove() => With(sound =>
    {
        var people = _whoHas(sound).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (people.Count > 0)
        {
            MessageBox.Show(this, $"{Phrases.Join(people)} {(people.Count == 1 ? "has" : "have")} this sound. Give them another one first, and choose OK in Settings.", Named, MessageBoxButton.OK, MessageBoxImage.Information);
        }
        else if (MessageBox.Show(this, $"Delete AppleCat's copy of {sound.Name}?", Named, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes)
        {
            var at = _list.SelectedIndex;
            OwnSounds.Remove(sound);
            Refill(OwnSounds.List(_folder) is { Length: > 0 } left ? left[Math.Min(at, left.Length - 1)].Name : null);
        }
    });

    private sealed record Row(OwnSound Sound, string People)
    {
        public override string ToString() => Sound.Name + (People.Length == 0 ? "" : ", for " + People);
    }
}
