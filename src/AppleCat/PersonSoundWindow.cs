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
using AppleCat.Core;

namespace AppleCat;

/// <summary>Whose messages have a sound of their own, which one, and where it is heard.</summary>
internal sealed class PersonSoundWindow : Dialog
{
    private const string AFile = "A file on this computer";

    private readonly string _folder;
    private readonly Action<string> _hear;
    private readonly Func<PersonSound, string?> _whyNot;
    private readonly PersonSound? _old;
    private readonly List<(string Text, string Sound)> _sounds = [];
    private readonly TextBox _who;
    private readonly ComboBox _sound;
    private readonly TextBox _file;
    private readonly ComboBox _place;
    private readonly TextBox _channels;
    private readonly ComboBox _network;
    private readonly string[] _networks;
    private readonly CheckBox _isOn;

    /// <param name="hear">Plays a sound, given as it is written in a <see cref="PersonSound"/>.</param>
    /// <param name="whyNot">Why it can't be added, such as that there is one for this already.</param>
    public PersonSoundWindow(Window? owner, PersonSound? old, string nick, string folder, IEnumerable<string> networks, Action<string> hear, Func<PersonSound, string?> whyNot)
        : base(owner, old is null ? "Add sound of a person" : "Change sound of a person")
    {
        (_old, _folder, _hear, _whyNot) = (old, folder, hear, whyNot);
        var form = new Form();
        _who = form.AddText("_Nick, or a mask such as *!*@example.org", old?.Who ?? nick);
        _sound = form.AddChoice("_Sound", [], -1);
        _file = form.AddText("_File", "");
        var buttons = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
        var play = MakeButton("_Hear", Hear);
        play.Margin = new Thickness(0);
        buttons.Children.Add(play);
        buttons.Children.Add(MakeButton("_Browse…", Browse));
        buttons.Children.Add(MakeButton("_Import…", Import));
        form.Children.Add(buttons);
        _place = form.AddChoice("_Where you hear it", ["Everywhere", "Only in private messages", "Only in channels", "Only in some channels"],
            old is null ? 0 : old.Channels.Length > 0 ? 3 : (int)old.Place);
        _channels = form.AddText("_Channels, such as #cats, #dogs", old is null ? "" : old.Channels.Replace(",", ", ", StringComparison.Ordinal));
        _networks = [.. networks.Append(old?.Network ?? "").Where(n => n.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase)];
        _network = form.AddChoice("N_etwork", _networks.Prepend("All networks"), 1 + Array.FindIndex(_networks, n => n.Equals(old?.Network, StringComparison.OrdinalIgnoreCase)));
        _isOn = form.AddCheck("_On", old is not { IsPaused: true });
        FillSounds(old?.Sound ?? "private");
        _sound.SelectionChanged += (_, _) => ShowFields();
        _place.SelectionChanged += (_, _) => ShowFields();
        ShowFields();
        Fill(form, MakeButton("OK", Accept, isDefault: true), MakeButton("Cancel", () => { }, isCancel: true));
        Loaded += (_, _) => (_who.Text.Length > 0 ? (Control)_sound : _who).Focus();
    }

    /// <summary>What was chosen, after OK.</summary>
    public PersonSound? Its { get; private set; }

    private string Chosen => _sound.SelectedIndex < 0 ? "" : _sounds[_sound.SelectedIndex].Sound is { Length: > 0 } sound ? sound : _file.Text.Trim().Trim('"');

    /// <summary>The user's own ones come first.</summary>
    private void FillSounds(string wanted)
    {
        _sounds.Clear();
        _sounds.AddRange(OwnSounds.List(_folder).Select(s => (s.Name, s.Name)));
        _sounds.AddRange(Sounds.All.Select(s => ("AppleCat: " + s.Name, s.File)));
        _sounds.Add((AFile, ""));
        _sound.ItemsSource = _sounds.Select(s => s.Text).ToList();
        var at = _sounds.FindIndex(s => s.Sound.Equals(wanted, StringComparison.OrdinalIgnoreCase));
        if (at < 0 && Sounds.All.FirstOrDefault(s => s.Name.Equals(wanted, StringComparison.OrdinalIgnoreCase)) is { } known)
        {
            at = _sounds.FindIndex(s => s.Sound == known.File);
        }

        if (at < 0 || wanted.Length == 0)
        {
            at = _sounds.Count - 1;
            _file.Text = wanted;
        }

        _sound.SelectedIndex = at;
    }

    private void ShowFields()
    {
        Form.Show(_file, _sound.SelectedIndex == _sounds.Count - 1);
        Form.Show(_channels, _place.SelectedIndex == 3);
    }

    private void Hear()
    {
        if (PersonSounds.WhyNot(_folder, Chosen) is { } wrong)
        {
            Refuse(wrong + ".", _sound);
            return;
        }

        _hear(Chosen);
    }

    private void Browse()
    {
        if (SoundPicker.Pick(this, "Sound") is { } file)
        {
            FillSounds(file);
            _sound.Focus();
        }
    }

    private void Import()
    {
        if (SoundPicker.Import(this, _folder) is { Count: > 0 } added)
        {
            FillSounds(added[0].Name);
            _sound.Focus();
        }
    }

    private void Accept()
    {
        var its = new PersonSound
        {
            Who = _who.Text.Trim(),
            Sound = Chosen,
            Place = _place.SelectedIndex switch { 1 => PersonPlace.Private, 2 or 3 => PersonPlace.Channels, _ => PersonPlace.Anywhere },
            Channels = _place.SelectedIndex == 3 ? string.Join(',', _channels.Text.Split([',', ' '], StringSplitOptions.RemoveEmptyEntries)) : "",
            Network = _network.SelectedIndex > 0 ? _networks[_network.SelectedIndex - 1] : "",
            IsPaused = _isOn.IsChecked != true,
        };
        if (Field.Word(its.Who) is { } word)
        {
            Refuse(word + ".", _who);
        }
        else if (its.Who.AsSpan().ContainsAny('=', ';'))
        {
            Refuse("A nick can't have = or ; in it.", _who);
        }
        else if (PersonSounds.WhyNot(_folder, its.Sound) is { } wrong && !its.Sound.Equals(_old?.Sound, StringComparison.Ordinal))
        {
            Refuse(its.Sound.Length == 0 ? "Choose a file, or another sound." : wrong + ".", _sound.SelectedIndex == _sounds.Count - 1 ? _file : _sound);
        }
        else if (_place.SelectedIndex == 3 && its.Channels.Length == 0)
        {
            Refuse("Type at least one channel.", _channels);
        }
        else if (_whyNot(its) is { } other)
        {
            Refuse(other + ".", _who);
        }
        else
        {
            Its = its;
            DialogResult = true;
        }
    }
}

/// <summary>Finds sound files, and makes sure that they can be played.</summary>
internal static class SoundPicker
{
    private static readonly string Sound = string.Join(';', OwnSounds.Kinds.Select(k => "*." + k));

    public static string? Pick(Window owner, string title)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog { Title = title, Filter = $"Sounds|{Sound}|All files|*.*" };
        return dialog.ShowDialog(owner) == true && Plays(owner, dialog.FileName) ? dialog.FileName : null;
    }

    internal static string Reason(string message) => message.TrimEnd('.') + ".";

    /// <summary>Copies what the user chooses to AppleCat's folder, several at once if they like.</summary>
    public static IReadOnlyList<OwnSound> Import(Window owner, string folder)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog { Title = "Import sounds", Filter = $"Sounds and zip files|{Sound};*.zip", Multiselect = true };
        if (dialog.ShowDialog(owner) != true)
        {
            return [];
        }

        List<OwnSound> added = [];
        foreach (var file in dialog.FileNames)
        {
            try
            {
                if (file.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) || Plays(owner, file))
                {
                    added.AddRange(OwnSounds.Add(folder, file));
                }
            }
            catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException)
            {
                MessageBox.Show(owner, $"{Path.GetFileName(file)} wasn't imported: {Reason(e.Message)}", "Import sounds", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        return added;
    }

    public static bool Plays(Window owner, string file)
    {
        try
        {
            SoundPlayer.Read(file);
            return true;
        }
#pragma warning disable CA1031 // The file can be anything, and each kind fails in its own way.
        catch (Exception e)
#pragma warning restore CA1031
        {
            MessageBox.Show(owner, $"{Path.GetFileName(file)} can't be played: {e.Message}", "Sound", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
    }
}
