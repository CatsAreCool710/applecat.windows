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
using System.Security;
using AppleCat.Core;
using Microsoft.Win32;

namespace AppleCat;

/// <summary>
/// What Windows knows about AppleCat: that it opens irc: links and packages, and that it starts with Windows.
/// All of it is the user's own part of the registry, which is also the only place it is remembered.
/// The installer and uninstaller have the program do this, so that it is written only here.
/// </summary>
/// <param name="user">The user's part of the registry.</param>
/// <param name="program">The path of the program.</param>
internal sealed partial class Registration(RegistryKey user, string program, RegistryKey? classes = null)
{
    /// <summary>Given to a start by Windows: AppleCat then stays out of the way.</summary>
    public const string Quietly = "--background";

    private const string Name = "AppleCat";
    private const string LinkClass = "AppleCat.irc";
    private const string PackageClass = "AppleCat.package";
    private const string PackageEnding = AppleCat.Core.Extensions.ExtensionPackage.Ending;
    private const string Classes = @"Software\Classes\";
    private const string OwnKey = @"Software\AppleCat";
    /// <summary>What opened links before, to give them back to.</summary>
    private const string Before = OwnKey + @"\Before";
    private const string Capabilities = OwnKey + @"\Capabilities";
    private const string Programs = @"Software\RegisteredApplications";
    private const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunSwitches = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    private static readonly string[] _schemes = ["irc", "ircs"];

    private readonly string _opens = $"\"{program}\" \"%1\"";
    private readonly string _starts = $"\"{program}\" {Quietly}";

    public static Registration Own { get; } = new(Registry.CurrentUser, Environment.ProcessPath ?? "", Registry.ClassesRoot);

    /// <summary>Whether links come to this copy: another program can be the user's choice in Windows' settings.</summary>
    public bool OpensLinks => IsRegistered && !IsOtherChosen;

    private bool IsRegistered => _schemes.All(s => CommandOf(s) == _opens) && CommandOf(LinkClass) == _opens;

    /// <summary>The user chose another program in Windows' settings. No program may change that.</summary>
    public bool IsOtherChosen => _schemes.Any(s => Chosen(s) is { } chosen && chosen != LinkClass);

    /// <summary>Whether Windows starts this copy. Task Manager can switch that off without taking it away.</summary>
    public bool StartsWithWindows =>
        Text(Run, Name) == _starts && !(Value(RunSwitches, Name) is byte[] { Length: > 0 } state && (state[0] & 1) == 1);

    /// <summary>In silent Setup there is nobody to ask. Check the current choice again.</summary>
    public void OpenLinksIfFree()
    {
        if (!IsOtherChosen && !_schemes.Any(HasHandler))
        {
            OpenLinks(true);
        }
    }

    private bool HasHandler(string scheme)
    {
        using var system = classes?.OpenSubKey(scheme + @"\shell\open\command");
        return CommandOf(scheme) is { Length: > 0 } || system?.GetValue("") is string { Length: > 0 };
    }

    public void OpenLinks(bool opens)
    {
        if (!opens)
        {
            // What belongs to another copy or program by now is left alone.
            foreach (var name in _schemes.Append(LinkClass).Where(n => CommandOf(n) == _opens))
            {
                user.DeleteSubKeyTree(Classes + name, throwOnMissingSubKey: false);
                using var was = user.OpenSubKey(Before + @"\" + name);
                if (was is not null)
                {
                    using var back = user.CreateSubKey(Classes + name);
                    Copy(was, back);
                }
                else if (Text(Before, name) is { } command)
                {
                    // Older versions remembered the command alone.
                    Set(Classes + name, "", "URL:IRC link");
                    Set(Classes + name, "URL Protocol", "");
                    Set(Classes + name + @"\shell\open\command", "", command);
                }
            }

            if (CommandOf(LinkClass) is null)
            {
                user.DeleteSubKeyTree(OwnKey, throwOnMissingSubKey: false);
                using var programs = user.OpenSubKey(Programs, writable: true);
                programs?.DeleteValue(Name, throwOnMissingValue: false);
            }
        }
        else
        {
            foreach (var scheme in _schemes)
            {
                // Another copy of AppleCat shares the first copy's record of what was there.
                if (CommandOf(scheme) is { } command && command.Contains(@"\AppleCat.exe", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var place = Before + @"\" + scheme;
                user.DeleteSubKeyTree(place, throwOnMissingSubKey: false);
                using var before = user.OpenSubKey(Before, writable: true);
                before?.DeleteValue(scheme, throwOnMissingValue: false);
                using var previous = user.OpenSubKey(Classes + scheme);
                if (previous is not null)
                {
                    using var remember = user.CreateSubKey(place);
                    Copy(previous, remember);
                }
            }

            foreach (var name in _schemes.Append(LinkClass))
            {
                Set(Classes + name, "", "URL:IRC link");
                Set(Classes + name, "URL Protocol", "");
                Set(Classes + name + @"\DefaultIcon", "", $"\"{program}\",0");
                Set(Classes + name + @"\shell\open\command", "", _opens);
            }

            Set(Capabilities, "ApplicationName", Name);
            Set(Capabilities, "ApplicationDescription", "IRC client");
            foreach (var scheme in _schemes)
            {
                Set(Capabilities + @"\UrlAssociations", scheme, LinkClass);
            }

            Set(Programs, Name, Capabilities);
        }

        if (ReferenceEquals(this, Own))
        {
            SHChangeNotify(AssociationsChanged, 0, 0, 0);
        }
    }

    private static void Copy(RegistryKey source, RegistryKey target)
    {
        foreach (var name in source.GetValueNames())
        {
            var value = source.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames)
                ?? throw new IOException("The settings for links changed while they were being copied");
            target.SetValue(name, value, source.GetValueKind(name));
        }

        foreach (var name in source.GetSubKeyNames())
        {
            using var child = source.OpenSubKey(name) ?? throw new IOException("The settings for links changed while they were being copied");
            using var copy = target.CreateSubKey(name);
            Copy(child, copy);
        }
    }

    /// <summary>Whether Enter on a package in File Explorer opens it in this copy.</summary>
    public bool OpensPackages => CommandOf(PackageClass) == _opens && Text(Classes + PackageEnding, "") == PackageClass;

    public void OpenPackages(bool opens)
    {
        if (opens)
        {
            Set(Classes + PackageClass, "", "AppleCat script or plugin");
            Set(Classes + PackageClass + @"\DefaultIcon", "", $"\"{program}\",0");
            Set(Classes + PackageClass + @"\shell\open\command", "", _opens);
            Set(Classes + PackageEnding, "", PackageClass);
        }
        else if (CommandOf(PackageClass) == _opens)
        {
            user.DeleteSubKeyTree(Classes + PackageClass, throwOnMissingSubKey: false);
            if (Text(Classes + PackageEnding, "") == PackageClass)
            {
                user.DeleteSubKeyTree(Classes + PackageEnding, throwOnMissingSubKey: false);
            }
        }

        if (ReferenceEquals(this, Own))
        {
            SHChangeNotify(AssociationsChanged, 0, 0, 0);
        }
    }

    public void StartWithWindows(bool starts)
    {
        if (starts)
        {
            Set(Run, Name, _starts);
        }
        else if (Text(Run, Name) != _starts)
        {
            return;
        }
        else
        {
            using var run = user.OpenSubKey(Run, writable: true);
            run?.DeleteValue(Name, throwOnMissingValue: false);
        }

        // Without this it is on, whatever it was before.
        using var switches = user.OpenSubKey(RunSwitches, writable: true);
        switches?.DeleteValue(Name, throwOnMissingValue: false);
    }

    /// <summary>Changes one of them, and returns what went wrong or null.</summary>
    public static string? Try(Action change)
    {
        try
        {
            change();
            return null;
        }
        catch (Exception e) when (e is UnauthorizedAccessException or SecurityException or IOException)
        {
            ErrorLog.Write(e);
            return "Windows didn't allow it: " + e.Message;
        }
    }

    private string? CommandOf(string name) => Text(Classes + name + @"\shell\open\command", "");

    private string? Chosen(string scheme)
    {
        // The second is where newer versions of Windows keep it.
        var place = $@"Software\Microsoft\Windows\Shell\Associations\UrlAssociations\{scheme}\";
        return Text(place + @"UserChoiceLatest\ProgId", "ProgId") ?? Text(place + "UserChoice", "ProgId");
    }

    private string? Text(string key, string name) => Value(key, name) as string;

    private object? Value(string key, string name)
    {
        using var open = user.OpenSubKey(key);
        return open?.GetValue(name);
    }

    private void Set(string key, string name, string value)
    {
        using var open = user.CreateSubKey(key);
        open.SetValue(name, value);
    }

    private const int AssociationsChanged = 0x08000000;

    [LibraryImport("shell32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial void SHChangeNotify(int what, uint flags, nint first, nint second);
}
