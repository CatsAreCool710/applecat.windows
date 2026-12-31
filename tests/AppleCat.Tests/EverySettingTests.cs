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

using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using AppleCat.Core;

namespace AppleCat.Tests;

/// <summary>What a command can set can be set in a window too.</summary>
public sealed partial class EverySettingTests
{
    /// <summary>Those that are somewhere else than the windows for settings, and where.</summary>
    private static readonly Dictionary<string, string> Elsewhere = new()
    {
        ["Typing"] = "the settings of a buffer, as TypingSound and TypingSpeech",
        ["Bridges"] = "the menu of a nick",
        ["TrustedSenders"] = "Ignored, friends, relay bots and nick colors, through SetTrustedSender",
        ["Number"] = "the settings of a buffer, through SetNumber",
        ["UpdateChannel"] = "Update AppleCat to, as TakesDevBuilds",
        ["UnwantedCapabilities"] = "Server features of a network, through ServerCapabilities",
        ["SpeaksOtherChannels"] = "Also read messages from, as SpokenPlaces",
        ["SpeaksServerWindows"] = "Also read messages from, as SpokenPlaces",
    };

    private static string Folder([CallerFilePath] string path = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!, "..", ".."));

    [GeneratedRegex("""\b(?:Switch|Number|Text|Choice|List|Of)(?:<(?<of>\w+)[^>(]*>)?\(\s*"(?<name>[a-z_]+)"[^\n]*?=> !?(?:(?:\w+\.)?\w+\((?:[a-z], )?)?[a-z]\.(?<property>\w+(?:\.\w+)?)""")]
    private static partial Regex Setting();

    [Fact]
    public void Every_setting_is_in_a_window()
    {
        var core = Path.Combine(Folder(), "applecat.core", "src", "AppleCat.Core", "Options.cs");
        var windows = string.Concat(Directory.EnumerateFiles(Path.Combine(Folder(), "src", "AppleCat"), "*.cs").Select(File.ReadAllText));
        var network = File.ReadAllText(Path.Combine(Folder(), "src", "AppleCat", "NetworkWindows.cs"));
        var all = Setting().Matches(File.ReadAllText(core)).Select(m => (Of: m.Groups["of"].Value, Name: m.Groups["name"].Value, Property: m.Groups["property"].Value)).ToList();
        Assert.Contains(all, s => s.Of == nameof(NetworkConfig) && s.Name == "speech_levels");
        Assert.True(all.Count > 200, $"Only {all.Count} settings were found");

        // Setting it, and not only going by it, is what a window for settings does.
        var missing = all.Where(s => !Elsewhere.ContainsKey(s.Property) && (s.Of == nameof(NetworkConfig) && s.Name == "speech_levels"
                ? !network.Contains(".AlsoSpoken =", StringComparison.Ordinal) || !network.Contains(".Unspoken =", StringComparison.Ordinal)
                : !Regex.IsMatch(windows, $@"\b{Regex.Escape(s.Property)} = (?!=)")))
            .Select(s => $"{s.Of} {s.Name} ({s.Property})").Concat(Options.Overridable.Where(o => !network.Contains($"\"{o.Name}\"", StringComparison.Ordinal)
                && (all.Find(s => s.Of == nameof(Preferences) && s.Name == o.Name).Property is not { } property
                    || !network.Contains($".{property}", StringComparison.Ordinal))).Select(o => $"network's own {o.Name}")).ToList();
        Assert.True(missing.Count == 0, $"{missing.Count} not in a window:\n{string.Join('\n', missing)}");
    }
}
