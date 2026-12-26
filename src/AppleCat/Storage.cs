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

    public WindowsSecretStore(string folder)
    {
        _path = Path.Combine(folder, "secrets.json");
        try
        {
            _secrets = File.Exists(_path) ? JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(_path)) ?? [] : [];
        }
        catch (JsonException e)
        {
            Log.Write(e);
            File.Copy(_path, _path + ".broken", overwrite: true);
            _secrets = [];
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
            return null;
        }
    }

    public void Keep(string name, string? value)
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

        try
        {
            var newer = _path + ".new";
            File.WriteAllText(newer, JsonSerializer.Serialize(_secrets));
            File.Move(newer, _path, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Write(e);
        }
    }
}
