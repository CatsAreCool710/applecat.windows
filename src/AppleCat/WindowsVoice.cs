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
using AppleCat.Core;
using Microsoft.CSharp.RuntimeBinder;

namespace AppleCat;

/// <summary>Windows' own voice, with the voice, speed and volume that the user chose.</summary>
internal sealed class WindowsVoice : IDisposable
{
    // Speaking goes on while the program does. The text is only text, whatever is in it.
    private const int Usual = 1 | 16;
    private const int InPlaceOfTheRest = 2;

    private const int IsMarkup = 1 | 8;

    private dynamic _voice;
    private string _chosen = "";
    private int _pitch;

    private WindowsVoice(object voice) => _voice = voice;

    /// <summary>Null when Windows has no voices, as some editions don't.</summary>
    public static WindowsVoice? Make()
    {
        try
        {
            return Fresh() is { } voice ? new WindowsVoice(voice) : null;
        }
        catch (Exception e) when (IsKnown(e))
        {
            ErrorLog.Write(e);
            return null;
        }
    }

    /// <summary>One that speaks as Windows is set to.</summary>
    private static object? Fresh() => Type.GetTypeFromProgID("SAPI.SpVoice") is { } type ? Activator.CreateInstance(type) : null;

    /// <summary>The voice that speaks now.</summary>
    internal string Name => (string)_voice.Voice.GetDescription();

    /// <summary>The voices there are, by name, without those that are there twice.</summary>
    public IReadOnlyList<string> Names() => [.. All().Select(v => v.Name).Distinct(StringComparer.OrdinalIgnoreCase)];

    /// <summary>Returns false when Windows doesn't take that.</summary>
    public bool Use(string name, int speed, int volume, int pitch)
    {
        try
        {
            if (!name.Equals(_chosen, StringComparison.OrdinalIgnoreCase) && Fresh() is { } fresh)
            {
                // Without a name it is Windows' own choice again, which only a new one has.
                Silence();
                Marshal.FinalReleaseComObject((object)_voice);
                (_voice, _chosen) = (fresh, name);
            }

            if (All().FirstOrDefault(v => v.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).Token is { } token)
            {
                _voice.Voice = (dynamic)token;
            }

            _voice.Rate = Math.Clamp((speed / 5) - 10, -10, 10);
            _voice.Volume = Math.Clamp(volume, 0, 100);
            _pitch = Math.Clamp((pitch / 5) - 10, -10, 10);
            return true;
        }
        catch (Exception e) when (IsKnown(e))
        {
            ErrorLog.Write(e);
            return false;
        }
    }

    public bool Say(string text, bool interrupts)
    {
        try
        {
            // Only markup can change how high it is.
            var (said, how) = _pitch == 0 || text.Length == 0 ? (text, Usual)
                : ($"<pitch absmiddle=\"{_pitch.ToString(System.Globalization.CultureInfo.InvariantCulture)}\"/>{System.Security.SecurityElement.Escape(text)}", IsMarkup);
            _voice.Speak(said, interrupts ? how | InPlaceOfTheRest : how);
            return true;
        }
        catch (Exception e) when (IsKnown(e))
        {
            ErrorLog.Write(e);
            return false;
        }
    }

    public void Silence() => Say("", interrupts: true);

    public void Dispose() => Marshal.FinalReleaseComObject((object)_voice);

    private List<(string Name, object Token)> All()
    {
        List<(string, object)> all = [];
        try
        {
            foreach (var token in _voice.GetVoices())
            {
                all.Add(((string)token.GetDescription(), (object)token));
            }

            // The newer voices of Windows, which programs like this one only find when they ask.
            if (Type.GetTypeFromProgID("SAPI.SpObjectTokenCategory") is { } type && Activator.CreateInstance(type) is { } made)
            {
                dynamic newer = made;
                newer.SetId(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Speech_OneCore\Voices", false);
                foreach (var token in newer.EnumerateTokens())
                {
                    all.Add(((string)token.GetDescription(), (object)token));
                }
            }
        }
        catch (Exception e) when (IsKnown(e))
        {
            // Those found until then are all there are.
        }

        return all;
    }

    private static bool IsKnown(Exception e) => e is COMException or RuntimeBinderException or InvalidCastException or UnauthorizedAccessException or System.IO.FileNotFoundException;
}
