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

using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace AppleCat.Tests;

/// <summary>File Explorer, and the windows of Windows that choose files.</summary>
public sealed partial class FolderTests
{
    [Fact]
    public void File_Explorer_is_the_one_of_Windows()
    {
        var start = Folders.Explorer("\"C:\\My files\"");
        Assert.NotNull(start);
        Assert.Equal(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), start.FileName, ignoreCase: true);
        Assert.False(start.UseShellExecute);
        Assert.Equal("\"C:\\My files\"", start.Arguments);
    }

    [Fact]
    public void The_folder_of_the_program_is_the_current_one_again()
    {
        var before = Environment.CurrentDirectory;
        try
        {
            Environment.CurrentDirectory = Path.GetTempPath();
            Folders.GoHome();
            Assert.Equal(Portable.ProgramFolder, Environment.CurrentDirectory);
        }
        finally
        {
            Environment.CurrentDirectory = before;
        }
    }

    /// <summary>Reads the source, since none of these can be shown in a test.</summary>
    [Fact]
    public void Nothing_is_started_by_its_name_alone_and_every_window_for_files_goes_back()
    {
        List<string> wrong = [];
        var pickers = 0;
        foreach (var file in Directory.EnumerateFiles(Path.Combine(Path.GetDirectoryName(Here())!, "..", "..", "src", "AppleCat"), "*.cs"))
        {
            var (name, text) = (Path.GetFileName(file), File.ReadAllText(file));

            // An address such as ms-settings: has a colon, and a whole path has one too.
            wrong.AddRange(Started().Matches(text).Where(m => !m.Groups[1].Value.Contains(':', StringComparison.Ordinal)).Select(m => $"{name} starts {m.Groups[1].Value}"));
            foreach (Match picker in Picker().Matches(text))
            {
                pickers++;
                if (!text.Contains(picker.Groups[1].Value + ".Ask(", StringComparison.Ordinal) || text.Contains(picker.Groups[1].Value + ".ShowDialog(", StringComparison.Ordinal))
                {
                    wrong.Add($"{name} shows {picker.Value} by itself");
                }
            }

            if (Dialog().Count(text) != Picker().Count(text))
            {
                wrong.Add($"{name} makes a window for files in another way than the rest");
            }
        }

        Assert.Empty(wrong);
        Assert.True(pickers > 15, $"Only {pickers} were found");
    }

    [GeneratedRegex(@"(?:ProcessStartInfo|Process\.Start)\(""([^""]*)""")]
    private static partial Regex Started();

    [GeneratedRegex(@"(\w+) = new (?:Microsoft\.Win32\.)?(?:Open|Save)(?:File|Folder)Dialog\b")]
    private static partial Regex Picker();

    [GeneratedRegex(@"new (?:Microsoft\.Win32\.)?(?:Open|Save)(?:File|Folder)Dialog\b")]
    private static partial Regex Dialog();

    private static string Here([CallerFilePath] string path = "") => path;

    [Fact]
    public void Libraries_come_from_the_folder_of_Windows_or_of_the_program()
    {
        var program = typeof(Folders).Assembly;
        Assert.Equal(DllImportSearchPath.System32, program.GetCustomAttribute<DefaultDllImportSearchPathsAttribute>()?.Paths);
        var imports = program.GetTypes().SelectMany(t => t.GetMethods(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly))
            .Select(m => (Method: m, Import: m.GetCustomAttribute<DllImportAttribute>())).Where(m => m.Import?.Value.Equals("Tolk.dll", StringComparison.OrdinalIgnoreCase) == true).ToList();
        Assert.Equal(6, imports.Count);
        Assert.All(imports, i => Assert.Equal(DllImportSearchPath.AssemblyDirectory, i.Method.GetCustomAttribute<DefaultDllImportSearchPathsAttribute>()?.Paths));

        // It is found there. This starts nothing in it.
        NativeLibrary.Free(NativeLibrary.Load("Tolk.dll", program, DllImportSearchPath.AssemblyDirectory));
    }
}
