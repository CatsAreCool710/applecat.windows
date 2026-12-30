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
using Microsoft.Extensions.Time.Testing;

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
    public void New_versions_show_all_the_news_without_the_download_links()
    {
        const string Body = "## [0.4.0-dev.3] - 2026-12-30\n\n### Fixed\n\n- B\n\n## [0.4.0-dev.2] - 2026-12-29\n\n### Added\n\n- A";
        const string OfTheNewest = "## 0.4.0-dev.3, 2026-12-30\n\n### Fixed\n\n- B";
        var notes = JsonSerializer.Serialize("### Downloads\n\n- [App](https://example.org/file)\n\n---\n\n" + Body);
        var latest = Json("v0.4.0-dev.3", isPrerelease: true, notes: notes);
        Assert.Equal(OfTheNewest, Newest("0.4.0-dev.2", true, latest)?.Notes);
        Assert.Equal(OfTheNewest + "\n\n## 0.4.0-dev.2, 2026-12-29\n\n### Added\n\n- A\n\n## 0.3.0\n\nThree",
            Newest("0.2.0", true, latest, Json("v0.3.0", notes: "\"Three\""), Json("v0.2.0", notes: "\"Old\""))?.Notes);
    }

    [Fact]
    public void Everything_since_this_copy_is_new_to_its_user()
    {
        string[] all = [Json("v0.4.0-dev.1", isPrerelease: true, notes: "\"Dev\""), Json("v0.3.0", notes: "\"Three\""), Json("v0.10.0", isDraft: true, notes: "\"Draft\""), Json("v0.2.0", notes: "\"Two\""), Json("v0.1.0", notes: "\"One\"")];
        Assert.Equal("## 0.3.0\n\nThree", Newest("0.2.0", false, all)?.Notes);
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
        Assert.Null(Newest("0.1.0", true, Json("v0.2.0", address: "https://github.com.cats.test/x/setup.exe")));
        Assert.Null(Newest("0.1.0", true, Json("v0.2.0", address: "https://github.com@cats.test/x/setup.exe")));
        Assert.Null(Newest("0.1.0", true, Json("v0.2.0", address: "https://github.com:8443/x/setup.exe")));
        Assert.Null(Newest("0.1.0", true, Json("latest")));

        // A development build is one by its version, also when its page doesn't say so.
        Assert.Null(Newest("0.1.0", false, Json("v0.2.0-dev.3")));
        Assert.True(Newest("0.1.0", true, Json("v0.2.0-dev.3"))?.IsDev);
    }

    [Fact]
    public void An_installer_of_another_version_is_not_taken()
    {
        var program = typeof(Updater).Assembly.Location;
        var its = System.Diagnostics.FileVersionInfo.GetVersionInfo(program).ProductVersion!;
        Assert.Null(Updater.WhyNot(program, its));
        Assert.Equal($"the download is version {its} and not 9.0.0", Updater.WhyNot(program, "9.0.0"));
        var other = Path.GetTempFileName();
        try
        {
            Assert.Equal("the download doesn't say which version it is", Updater.WhyNot(other, "9.0.0"));
        }
        finally
        {
            File.Delete(other);
        }
    }

    [Fact]
    public void What_could_start_a_program_is_not_opened() => OneThread.Run(async () =>
    {
        await using var t = new TestApp();
        foreach (var target in new[] { "file:///C:/Windows/notepad.exe", "javascript:alert(1)", "ms-settings:privacy", @"\\cats.test\share\a.exe", "search-ms:query=a", "calc.exe", "" })
        {
            Outside.Browse(t.App, target, _ => true, _ => Assert.Fail(target), _ => Assert.Fail(target));
            Assert.Equal(["! That link can't be opened"], t.Listener.Take());
        }
    });

    [Fact]
    public void Links_open_where_they_belong_and_unusual_ones_after_a_question() => OneThread.Run(async () =>
    {
        await using var t = new TestApp();
        List<string> asked = [], did = [];
        var agrees = false;
        void Open(string link) => Outside.Browse(t.App, link, question =>
        {
            asked.Add(question);
            return agrees;
        }, here => did.Add("here " + here), did.Add);

        // Also when the user wants no questions about links that may be fake.
        t.App.Preferences.GuardsLinks = false;
        Open("ftp://cats.test/a.txt");
        Open("gemini://cats.test/");
        Assert.Empty(did);
        Assert.Equal(["This ftp link goes to cats.test and opens in another program. Open it?", "This gemini link goes to cats.test and opens in another program. Open it?"], asked);
        agrees = true;
        Open("ftp://cats.test/a.txt");
        Assert.Equal(["ftp://cats.test/a.txt"], did);
        asked.Clear();
        did.Clear();
        t.App.Preferences.TrustedSites = ["cats.test"];
        foreach (var link in new[] { "ftp://cats.test/a.txt", "https://dogs.test/", "ircs://irc.dogs.test/dogs", "mailto:ann@dogs.test?subject=a&attach=C:/a.txt" })
        {
            Open(link);
        }

        Assert.Empty(asked);
        Assert.Equal(["ftp://cats.test/a.txt", "https://dogs.test/", "here ircs://irc.dogs.test/dogs", "mailto:ann@dogs.test"], did);
        Assert.Empty(t.Listener.Take());
        Open("ircs:dogs");
        Assert.Equal(["! That link can't be opened, because it names no server"], t.Listener.Take());
        Outside.Browse(t.App, "ftp://cats.test/", _ => true, _ => { }, _ => throw new System.ComponentModel.Win32Exception("No program for it"));
        Assert.Equal(["! The link couldn't be opened: No program for it"], t.Listener.Take());
    });

    [Fact]
    public void Checks_that_never_work_are_told_once_after_two_weeks() => OneThread.Run(async () =>
    {
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 5, 1, 12, 0, 0, TimeSpan.Zero));
        using var server = new ScriptedServer();
        await using var t = new TestApp(server.Config(), clock: clock, checksForUpdates: true) { Server = server };
        var accepting = server.Accept();
        await t.Network.ConnectAsync();
        await accepting;
        await t.Until(() => t.Network.IsConnected, "it is connected");
        var answers = new Answers("<html>");
        using var updater = new Updater(t.App, "0.1.0", answers) { LooksByItself = true };
        string[] Told() => [.. t.Listener.Said.Where(s => s.StartsWith("Looking for updates of AppleCat", StringComparison.Ordinal))];
        async Task PassAsync(int days)
        {
            for (var day = 0; day < days; day++)
            {
                clock.Advance(TimeSpan.FromHours(25));
                var asked = answers.Asked.Count;
                updater.Tick();
                await t.Until(() => answers.Asked.Count == asked + 1, "the site is asked");
                await Task.Delay(20);
            }
        }

        var first = Wording.Day(clock.GetUtcNow().AddHours(25));
        await PassAsync(13);
        Assert.Empty(Told());
        await PassAsync(3);
        Assert.Equal([$"Looking for updates of AppleCat hasn't worked since {first}: the site's answer can't be read. /update tries it again"], Told());
        await PassAsync(3);
        Assert.Single(Told());

        // One that worked ends that.
        answers.Text = "[]";
        await PassAsync(1);
        Assert.Null(t.App.Settings.ProgramTrouble.Since);

        // Nor does it look when the user doesn't want that.
        t.App.Preferences.UpdateCheck = UpdateCheck.Never;
        var all = answers.Asked.Count;
        clock.Advance(TimeSpan.FromDays(20));
        updater.Tick();
        Assert.Equal(all, answers.Asked.Count);
    });

    [Theory]
    [InlineData(false, true, @"/UPDATE /D=C:\My Programs\AppleCat")]
    [InlineData(true, true, @"/UPDATE /PORTABLE /D=C:\My Programs\AppleCat")]
    [InlineData(false, false, @"/UPDATE /NOSTART /D=C:\My Programs\AppleCat")]
    public void The_installer_is_told_where_and_how(bool isPortable, bool startsAgain, string expected) =>
        Assert.Equal(expected, Updater.Arguments(@"C:\My Programs\AppleCat", isPortable, startsAgain));

    /// <summary>GitHub, without the web.</summary>
    private sealed class Answers(string text) : HttpMessageHandler
    {
        public string Text { get; set; } = text;

        public List<Uri?> Asked { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Asked.Add(request.RequestUri);
            return Task.FromResult(new HttpResponseMessage { Content = new StringContent(Text) });
        }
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
            await using var t = new TestApp(folder: place);
            var (folder, setup) = (Path.Combine(place, "update"), Path.Combine(place, "update", "AppleCat-setup.exe"));
            var content = new Answers("other");
            using var updater = new Updater(t.App, "0.1.0", content) { WhyNotSetup = (_, version) => version == "0.3.0" ? "the download is version 0.2.0 and not 0.3.0" : null };
            var release = new Release("0.2.0", false, "", new("https://github.com/x"), new("https://github.com/x/setup.exe"), 5, new string('0', 64));

            // What arrives isn't what GitHub said, so it goes at once.
            await Assert.ThrowsAsync<InvalidDataException>(() => updater.GetAsync(release, new Progress<int>(), TestContext.Current.CancellationToken));
            Assert.Equal(new Uri("https://github.com/x/setup.exe"), Assert.Single(content.Asked));
            Assert.False(Directory.Exists(folder));

            // The same, when it is what GitHub said.
            var good = release with { Sha256 = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData("other"u8)).ToLowerInvariant() };
            Assert.Equal(setup, await updater.GetAsync(good, new Progress<int>(), TestContext.Current.CancellationToken));
            Assert.Equal("other", await File.ReadAllTextAsync(setup, TestContext.Current.CancellationToken));

            // One of another version goes at once too.
            Assert.Equal("the download is version 0.2.0 and not 0.3.0", (await Assert.ThrowsAsync<InvalidDataException>(() => updater.GetAsync(good with { Version = "0.3.0" }, new Progress<int>(), TestContext.Current.CancellationToken))).Message);
            Assert.False(Directory.Exists(folder));
            await updater.GetAsync(good, new Progress<int>(), TestContext.Current.CancellationToken);

            // One that isn't used after all goes, but nothing else with it.
            var mine = Path.Combine(folder, "mine.txt");
            await File.WriteAllTextAsync(mine, "", TestContext.Current.CancellationToken);
            Assert.True(Updater.Discard(mine));
            Assert.True(File.Exists(mine));
            Assert.True(Updater.Discard(setup));
            Assert.Equal([mine], Directory.EnumerateFileSystemEntries(folder));
            File.Delete(mine);

            // The installer that started this copy goes as soon as it has ended. In the folder for
            // temporary files only our own old ones do.
            var temporary = Directory.CreateDirectory(Path.Combine(place, "temp")).FullName;
            string Temporary(string name, string file, int days)
            {
                var one = Directory.CreateDirectory(Path.Combine(temporary, name)).FullName;
                File.WriteAllText(Path.Combine(one, file), "");
                Directory.SetLastWriteTimeUtc(one, DateTime.UtcNow.AddDays(-days));
                return one;
            }

            var id = "applecat-update-" + Guid.NewGuid().ToString("N");
            var old = Temporary(id, "AppleCat-setup.exe", 2);
            string[] stay = [Temporary("applecat-update-mine", "AppleCat-setup.exe", 9), Temporary("applecat-update-" + Guid.NewGuid().ToString("N"), "AppleCat-setup.exe", 0), Temporary("applecat-update-" + Guid.NewGuid().ToString("N"), "mine.txt", 9)];
            var running = new FileStream(setup, FileMode.Create, FileAccess.Write, FileShare.None);
            var cleaning = Updater.CleanAsync(place, TimeSpan.FromMilliseconds(50), temporary);
            await Task.Delay(120, TestContext.Current.CancellationToken);
            Assert.True(File.Exists(setup));
            await running.DisposeAsync();
            await cleaning;
            Assert.False(Directory.Exists(folder));
            Assert.False(Directory.Exists(old));
            Assert.Equal(stay.Order(), Directory.GetDirectories(temporary).Order());
            Assert.All(stay, f => Assert.Single(Directory.GetFiles(f)));
        }
        finally
        {
            Directory.Delete(place, recursive: true);
        }
    });
}
