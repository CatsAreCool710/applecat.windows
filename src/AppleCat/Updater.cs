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

using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using AppleCat.Core;

namespace AppleCat;

/// <summary>A version of AppleCat for Windows that is on GitHub.</summary>
internal sealed record Release(string Version, bool IsDev, string Notes, Uri Page, Uri Setup, long Size, string Sha256);

/// <summary>
/// Finds newer versions of AppleCat on GitHub, and updates this copy with their installer. The user
/// chooses between stable releases only and development builds too.
/// </summary>
/// <param name="app">What it is about, with the user's choice.</param>
/// <param name="version">The version of this copy.</param>
/// <param name="handler">What reaches GitHub, in place of the usual way.</param>
internal sealed class Updater(ChatApp app, string version, HttpMessageHandler? handler = null) : IDisposable
{
    private const string Repository = "CatsAreCool710/applecat.windows";
    private const string FolderName = "update";
    private const string SetupName = "AppleCat-setup.exe";

    /// <summary>Where all versions are.</summary>
    public static Uri Page { get; } = new($"https://github.com/{Repository}/releases");

    private static readonly Uri _list = new($"https://api.github.com/repos/{Repository}/releases?per_page=30");

    private readonly HttpClient _web = Download.Client(handler ?? app.Web);
    private string _told = "";
    private bool _isChecking;
    private DateTimeOffset _retryAt;
    private bool _isOver;

    /// <summary>A newer version was found without the user asking, who wants its window to open then.</summary>
    public event Action? Arrived;

    /// <summary>The version of this copy.</summary>
    public string Version => version;

    /// <summary>The newest one that the user wants, or null when this copy is as new, or nobody asked yet.</summary>
    public Release? Found { get; private set; }

    /// <summary>Whether this copy came from the installer or is a portable one. Others, such as those built from source, can't be replaced.</summary>
    public static bool CanInstall => Portable.IsPortable || File.Exists(Path.Combine(Portable.ProgramFolder, Portable.Uninstaller));

    /// <summary>Whether it looks by itself. Only for a copy that it can update.</summary>
    internal bool LooksByItself { get; init; } = CanInstall;

    /// <summary>Looks at an installer that has arrived. Tests have files that aren't one.</summary>
    internal Func<string, string, string?> WhyNotSetup { get; init; } = WhyNot;

    /// <summary>Where it keeps an installer until the next start: a folder of its own with the user's data, as other copies have theirs.</summary>
    private readonly string _place = Path.Combine(app.DataFolder, FolderName);

    /// <summary>What to say when nothing newer was found.</summary>
    public string NoneNewer => app.Preferences.TakesDevBuilds ? $"AppleCat {version} is the newest version" : $"There is no stable release newer than AppleCat {version}";

    /// <summary>Doesn't tell of a version again. Gives what to say about that.</summary>
    public string Skip(Release release)
    {
        app.Settings.SkippedVersion = release.Version;
        app.SaveSoon();
        return $"You won't be told of {release.Version} again. Check for updates still has it";
    }

    /// <summary>Asks GitHub. Returns what went wrong, or null.</summary>
    public async Task<string?> CheckAsync() => await AskAsync() is { } why ? "Updates can't be looked for: " + why : null;

    /// <summary>The same, with only the reason.</summary>
    private async Task<string?> AskAsync()
    {
        try
        {
            var all = await _web.GetFromJsonAsync<List<GitHubRelease>>(_list) ?? [];
            Found = Newest(all, version, app.Preferences.TakesDevBuilds);
            app.Settings.ProgramCheckedAt = app.Clock.GetUtcNow();
            app.Settings.ProgramTrouble.Worked();
            app.SaveSoon();
            return null;
        }
        catch (Exception e) when (Download.IsTrouble(e))
        {
            return Download.WordsOf(e);
        }
    }

    internal static Release? Newest(IReadOnlyList<GitHubRelease> all, string version, bool takesDev)
    {
        Release? newest = null;
        foreach (var release in all.Where(r => !r.IsDraft && (takesDev || !(r.IsPrerelease || IsDev(r.Tag)))))
        {
            // The digest is how GitHub says what the file should be. Without it, it isn't taken.
            var its = release.Tag.TrimStart('v');
            if (ProgramVersion.IsNewer(its, newest?.Version ?? version)
                && release.Assets.FirstOrDefault(a => a.Name.EndsWith("-setup.exe", StringComparison.Ordinal)) is { Digest: { } digest, Size: > 0 } setup
                && digest.StartsWith("sha256:", StringComparison.Ordinal)
                && IsOnGitHub(release.Page) && IsOnGitHub(setup.Address))
            {
                newest = new(its, release.IsPrerelease || IsDev(its), release.Notes ?? "", release.Page, setup.Address, setup.Size, digest["sha256:".Length..]);
            }
        }

        // Stable versions between this copy and the newest are new to the user too. A development build
        // tells of those before it by itself.
        return newest is null ? null : newest with
        {
            Notes = Changelog.Join(all.Select(r => (Release: r, Version: r.Tag.TrimStart('v')))
                .Where(r => r.Version == newest.Version || (r.Release is { IsDraft: false, IsPrerelease: false } && ProgramVersion.IsNewer(newest.Version, r.Version)))
                .SelectMany(r => Changelog.OfRelease(r.Version, r.Release.Notes ?? ""))
                .Where(s => ProgramVersion.IsNewer(s.Version, version)).DistinctBy(s => s.Version)
                .OrderByDescending(s => s, Comparer<ChangelogSection>.Create((a, b) => ProgramVersion.IsNewer(a.Version, b.Version) ? 1 : ProgramVersion.IsNewer(b.Version, a.Version) ? -1 : 0))),
        };
    }

    /// <summary>A version with something after its three numbers isn't a stable one, whatever its page says.</summary>
    private static bool IsDev(string version) => version.Contains('-', StringComparison.Ordinal);

    private static bool IsOnGitHub(Uri address) => address is { IsAbsoluteUri: true, IsDefaultPort: true, UserInfo: "" } && address.Scheme == Uri.UriSchemeHttps && address.Host == "github.com";

    /// <summary>Why a file isn't the installer of a version, or null when it says that it is. One of an older version, put there by mistake or on purpose, would take fixes away.</summary>
    internal static string? WhyNot(string setup, string version) =>
        FileVersionInfo.GetVersionInfo(setup).ProductVersion?.Trim() is not { Length: > 0 } its ? "the download doesn't say which version it is"
            : its != version ? $"the download is version {its} and not {version}" : null;

    /// <summary>Gets the installer of a version. Returns where it is.</summary>
    public async Task<string> GetAsync(Release release, IProgress<int> progress, CancellationToken stop)
    {
        var path = Path.Combine(Directory.CreateDirectory(_place).FullName, SetupName);
        try
        {
            await using (var file = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                await Download.ToAsync(_web, release.Setup, file, release.Size, release.Sha256, progress, stop);
            }

            return WhyNotSetup(path, release.Version) is { } problem ? throw new InvalidDataException(problem) : path;
        }
        catch
        {
            Discard(path);
            throw;
        }
    }

    /// <summary>
    /// Starts the installer, which waits for AppleCat to end, replaces it and starts it again. A copy
    /// that was told to keep its things elsewhere isn't started, since the installer can't tell it that.
    /// </summary>
    public static void Install(string setup, bool startsAgain)
    {
        using var _ = Process.Start(new ProcessStartInfo(setup, Arguments(Portable.ProgramFolder, Portable.IsPortable, startsAgain)) { UseShellExecute = false });
    }

    /// <summary>The folder comes last and without quotes, as NSIS wants it.</summary>
    internal static string Arguments(string folder, bool isPortable, bool startsAgain) =>
        $"/UPDATE{(isPortable ? " /PORTABLE" : "")}{(startsAgain ? "" : " /NOSTART")} /D={folder}";

    /// <summary>Asks as often as the user wants, and tells once of each version.</summary>
    public async void Tick()
    {
        if (_isChecking || !LooksByItself || !app.IsTimeToCheck(app.Settings.ProgramCheckedAt, app.Preferences.UpdateCheck) || app.Clock.GetUtcNow() < _retryAt)
        {
            return;
        }

        _isChecking = true;
        try
        {
            if (await AskAsync() is { } why)
            {
                // Nobody asked, so once isn't worth a word. An hour from now is soon enough.
                _retryAt = app.Clock.GetUtcNow() + TimeSpan.FromHours(1);
                if (!_isOver)
                {
                    app.UpdateCheckFailed(app.Settings.ProgramTrouble, "AppleCat", why, "/update");
                }
            }
            else if (Found is { } found && found.Version != _told && found.Version != app.Settings.SkippedVersion)
            {
                _told = found.Version;
                app.Inform($"AppleCat {found.Version} is available. To update, choose Check for updates in the Help menu, or type /update");
                if (app.Preferences.OpensUpdates)
                {
                    Arrived?.Invoke();
                }
            }
        }
        catch (Exception e)
        {
            ErrorLog.Write(e);
        }
        finally
        {
            _isChecking = false;
        }
    }

    /// <summary>
    /// Deletes the installer of the last update. It may still be ending, when it started this copy, so
    /// this tries for a while. Nothing else in the folder is touched.
    /// </summary>
    public static async Task CleanAsync(string dataFolder, TimeSpan? pause = null, string? temporary = null)
    {
        var setup = Path.Combine(dataFolder, FolderName, SetupName);
        for (var tries = 0; tries < 12 && Directory.Exists(Path.GetDirectoryName(setup)) && !Discard(setup); tries++)
        {
            await Task.Delay(pause ?? TimeSpan.FromSeconds(5));
        }

        // Until 0.1.0-dev.72 they were in the folder for temporary files. One that is a day old isn't in
        // use, by this copy or another.
        try
        {
            foreach (var old in Directory.GetDirectories(temporary ?? Path.GetTempPath(), "applecat-update-*")
                .Where(f => Guid.TryParseExact(Path.GetFileName(f)["applecat-update-".Length..], "N", out _) && Directory.GetLastWriteTimeUtc(f) < DateTime.UtcNow.AddDays(-1)))
            {
                Discard(Path.Combine(old, SetupName));
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The next time will do.
        }
    }

    /// <summary>Deletes an installer, and its folder when nothing else is in it. False when it is in use.</summary>
    public static bool Discard(string? setup)
    {
        if (setup is null || Path.GetFileName(setup) != SetupName || Path.GetDirectoryName(setup) is not { } folder)
        {
            return true;
        }

        try
        {
            File.Delete(setup);
            if (!Directory.EnumerateFileSystemEntries(folder).Any())
            {
                Directory.Delete(folder);
            }

            return true;
        }
        catch (DirectoryNotFoundException)
        {
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    public void Dispose()
    {
        _isOver = true;
        _web.Dispose();
    }

    /// <summary>What GitHub says about a release, as far as it matters here.</summary>
    internal sealed record GitHubRelease(
        [property: JsonPropertyName("tag_name")] string Tag,
        [property: JsonPropertyName("prerelease")] bool IsPrerelease,
        [property: JsonPropertyName("draft")] bool IsDraft,
        [property: JsonPropertyName("html_url")] Uri Page,
        [property: JsonPropertyName("body")] string? Notes,
        [property: JsonPropertyName("assets")] IReadOnlyList<GitHubFile> Assets);

    internal sealed record GitHubFile(
        [property: JsonPropertyName("name")] string Name,
        [property: JsonPropertyName("browser_download_url")] Uri Address,
        [property: JsonPropertyName("size")] long Size,
        [property: JsonPropertyName("digest")] string? Digest);
}
