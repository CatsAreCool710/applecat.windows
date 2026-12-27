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

using System.Text.Json;
using AppleCat.Core;
using AppleCat.Core.Tests;

namespace AppleCat.Tests;

public sealed class UpdaterTests
{
    private static string Json(string tag, bool isPrerelease = false, bool isDraft = false, string digest = "\"sha256:ABCD\"", string file = "AppleCat-1-setup.exe", string address = "https://github.com/x/setup.exe", string notes = "null") => $$"""
        { "tag_name": "{{tag}}", "prerelease": {{(isPrerelease ? "true" : "false")}}, "draft": {{(isDraft ? "true" : "false")}}, "html_url": "https://github.com/x", "body": {{notes}}, "other": 1,
          "assets": [ { "name": "AppleCat-1-portable.zip", "browser_download_url": "https://github.com/x/zip", "size": 9, "digest": null },
                      { "name": "{{file}}", "browser_download_url": "{{address}}", "size": 5, "digest": {{digest}} } ] }
        """;

    private static Release? Newest(string version, bool takesDev, params string[] all) =>
        Updater.Newest(JsonSerializer.Deserialize<List<Updater.GitHubRelease>>($"[{string.Join(',', all)}]")!, version, takesDev);

    [Fact]
    public void The_newest_of_the_chosen_kind_is_found()
    {
        string[] all = [Json("v0.3.0-dev.12", isPrerelease: true), Json("v0.3.0-dev.9", isPrerelease: true), Json("v0.2.0"), Json("v0.10.0", isDraft: true), Json("v0.1.0")];
        Assert.Equal("0.2.0", Newest("0.1.0", false, all)?.Version);
        Assert.Equal("0.3.0-dev.12", Newest("0.1.0", true, all)?.Version);
        Assert.Equal("0.3.0-dev.12", Newest("0.3.0-dev.9", true, all)?.Version);
        Assert.Null(Newest("0.2.0", false, all));

        // Someone who goes back to stable releases waits for the one that is newer than what they have.
        Assert.Null(Newest("0.3.0-dev.9", false, all));
        Assert.Equal("0.3.0", Newest("0.3.0-dev.9", false, [Json("v0.3.0"), .. all])?.Version);
        Assert.Equal(("ABCD", 5L, false), Newest("0.1.0", false, all) is { } r ? (r.Sha256, r.Size, r.IsDev) : default);
    }

    [Fact]
    public void Everything_since_this_copy_is_new_to_its_user()
    {
        string[] all = [Json("v0.4.0-dev.1", isPrerelease: true, notes: "\"Dev\""), Json("v0.3.0", notes: "\"Three\""), Json("v0.10.0", isDraft: true, notes: "\"Draft\""), Json("v0.2.0", notes: "\"Two\""), Json("v0.1.0", notes: "\"One\"")];
        Assert.Equal("Three", Newest("0.2.0", false, all)?.Notes);
        Assert.Equal("## 0.3.0\n\nThree\n\n## 0.2.0\n\nTwo", Newest("0.1.0", false, all)?.Notes);
        Assert.Equal("## 0.4.0-dev.1\n\nDev\n\n## 0.3.0\n\nThree", Newest("0.2.0", true, all)?.Notes);
    }

    [Fact]
    public void The_program_has_its_changelog()
    {
        Assert.NotEmpty(WhatIsNew.Sections);
        Assert.All(WhatIsNew.Sections, s => Assert.True(s.Date == "Unreleased" || DateOnly.TryParseExact(s.Date, "yyyy-MM-dd", out _), s.Date));
        Assert.All(WhatIsNew.All.Split('\n').Where(l => l.StartsWith("### ", StringComparison.Ordinal)), l => Assert.Contains(l[4..], Changelog.Kinds));
        Assert.Equal(ChatApp.Version.Split('-')[0], WhatIsNew.Sections[0].Version);
    }

    [Fact]
    public void What_cannot_be_checked_is_not_taken()
    {
        Assert.Null(Newest("0.1.0", true, Json("v0.2.0", digest: "null")));
        Assert.Null(Newest("0.1.0", true, Json("v0.2.0", digest: "\"md5:00\"")));
        Assert.Null(Newest("0.1.0", true, Json("v0.2.0", file: "other.exe")));
        Assert.Null(Newest("0.1.0", true, Json("v0.2.0", address: "http://github.com/x/setup.exe")));
        Assert.Null(Newest("0.1.0", true, Json("latest")));
    }

    [Theory]
    [InlineData(false, true, @"/UPDATE /D=C:\My Programs\AppleCat")]
    [InlineData(true, true, @"/UPDATE /PORTABLE /D=C:\My Programs\AppleCat")]
    [InlineData(false, false, @"/UPDATE /NOSTART /D=C:\My Programs\AppleCat")]
    public void The_installer_is_told_where_and_how(bool isPortable, bool startsAgain, string expected) =>
        Assert.Equal(expected, Updater.Arguments(@"C:\My Programs\AppleCat", isPortable, startsAgain));

    /// <summary>GitHub, without the web.</summary>
    private sealed class Answers(string text) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage { Content = new StringContent(text) });
    }

    [Fact]
    public void Github_is_asked_and_mistakes_are_words() => OneThread.Run(async () =>
    {
        await using var t = new TestApp();
        using var good = new Updater(t.App, "0.1.0", new Answers($"[{Json("v0.2.0")}]"));
        Assert.Null(await good.CheckAsync());
        Assert.Equal("0.2.0", good.Found?.Version);
        using var bad = new Updater(t.App, "0.1.0", new Answers("<html>"));
        Assert.Equal("Updates can't be looked for: the site's answer can't be read", await bad.CheckAsync());
        Assert.Null(bad.Found);
    });

    [Fact]
    public void Nothing_that_was_downloaded_stays() => OneThread.Run(async () =>
    {
        var place = Directory.CreateTempSubdirectory("applecat-tests-").FullName;
        try
        {
            // What arrives isn't what GitHub said, so it goes at once.
            await using var t = new TestApp();
            using var updater = new Updater(t.App, "0.1.0", new Answers("other")) { Place = place };
            var release = new Release("0.2.0", false, "", new("https://github.com/x"), new("https://github.com/x/setup.exe"), 5, new string('0', 64));
            await Assert.ThrowsAnyAsync<Exception>(() => updater.GetAsync(release, new Progress<int>(), TestContext.Current.CancellationToken));
            Assert.Empty(Directory.EnumerateFileSystemEntries(place));

            // Neither does one that isn't used after all, but nothing else goes with it.
            var unused = Path.Combine(Directory.CreateDirectory(Path.Combine(place, "applecat-update-2")).FullName, "setup.exe");
            await File.WriteAllTextAsync(unused, "", TestContext.Current.CancellationToken);
            Updater.Discard(Path.Combine(place, "setup.exe"));
            Assert.True(File.Exists(unused));
            Updater.Discard(unused);
            Assert.Empty(Directory.EnumerateFileSystemEntries(place));

            // The installer that started this copy goes as soon as it has ended. Other folders stay.
            var other = Directory.CreateDirectory(Path.Combine(place, "other")).FullName;
            var old = Directory.CreateDirectory(Path.Combine(place, "applecat-update-1")).FullName;
            var running = new FileStream(Path.Combine(old, "AppleCat-setup.exe"), FileMode.Create, FileAccess.Write, FileShare.None);
            var cleaning = Updater.CleanAsync(place, TimeSpan.FromMilliseconds(50));
            await Task.Delay(120, TestContext.Current.CancellationToken);
            Assert.True(Directory.Exists(old));
            await running.DisposeAsync();
            await cleaning;
            Assert.Equal([other], Directory.EnumerateFileSystemEntries(place));
        }
        finally
        {
            Directory.Delete(place, recursive: true);
        }
    });
}
