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

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AppleCat.Core;

namespace AppleCat;

/// <summary>Writes down what goes wrong in AppleCat itself. Never what people say.</summary>
internal static class Log
{
    private static readonly Lock Lock = new();

    public static string? Path { get; set; }

    public static void Write(Exception e) => Write(e.ToString());

    public static void Write(string text)
    {
        if (Path is null)
        {
            return;
        }

        lock (Lock)
        {
            try
            {
                if (File.Exists(Path) && new FileInfo(Path).Length > 1_000_000)
                {
                    File.Move(Path, Path + ".old", overwrite: true);
                }

                File.AppendAllText(Path, $"{DateTimeOffset.Now:O} {text}{Environment.NewLine}");
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // Nowhere left to say so.
            }
        }
    }
}

/// <summary>Keeps passwords in a file that only this Windows user, on this computer, can read.</summary>
internal sealed class WindowsSecretStore : ISecretStore
{
    private readonly string _path;
    private readonly Dictionary<string, string> _secrets;
    private readonly bool _canWrite = true;

    public WindowsSecretStore(string folder)
    {
        _path = Path.Combine(folder, "secrets.json");
        try
        {
            _secrets = File.Exists(_path) ? JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(_path)) ?? [] : [];
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            // Nothing is written over what may still be good. The next start can go better.
            Log.Write(e);
            Problem = "Your saved passwords couldn't be read: " + e.Message;
            _canWrite = e is JsonException && MoveAway();
            _secrets = [];
        }
    }

    public string? Problem { get; private set; }

    private bool MoveAway()
    {
        try
        {
            File.Copy(_path, _path + ".broken", overwrite: true);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Write(e);
            return false;
        }
    }

    public string? Find(string name)
    {
        if (!_secrets.TryGetValue(name, out var secret))
        {
            return null;
        }

        try
        {
            return Encoding.UTF8.GetString(ProtectedData.Unprotect(
                Convert.FromBase64String(secret), Encoding.UTF8.GetBytes(name), DataProtectionScope.CurrentUser));
        }
        catch (Exception e) when (e is CryptographicException or FormatException)
        {
            // From another computer or user. It has to be typed again.
            Log.Write($"A saved password couldn't be read: {e.Message}");
            Problem = "A saved password can't be read on this computer, so it has to be typed again";
            return null;
        }
    }

    public void Keep(string name, string? value)
    {
        try
        {
            if (string.IsNullOrEmpty(value))
            {
                if (!_secrets.Remove(name))
                {
                    return;
                }
            }
            else
            {
                _secrets[name] = Convert.ToBase64String(ProtectedData.Protect(
                    Encoding.UTF8.GetBytes(value), Encoding.UTF8.GetBytes(name), DataProtectionScope.CurrentUser));
            }

            if (!_canWrite)
            {
                Problem = "Passwords aren't saved, because the file with the old ones couldn't be read";
                return;
            }

            var newer = _path + ".new";
            using (var file = new FileStream(newer, FileMode.Create, FileAccess.Write))
            {
                JsonSerializer.Serialize(file, _secrets);
                file.Flush(flushToDisk: true);
            }

            File.Move(newer, _path, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or CryptographicException)
        {
            Log.Write(e);
            Problem = "A password couldn't be saved: " + e.Message;
        }
    }
}
