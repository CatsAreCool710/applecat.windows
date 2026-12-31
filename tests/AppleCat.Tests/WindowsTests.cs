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

using System.Windows.Input;
using System.Windows.Media;
using AppleCat.Core;
using AppleCat.Core.Tests;

namespace AppleCat.Tests;

/// <summary>What only Windows has, apart from the window itself.</summary>
[Collection(nameof(WindowThread))]
public sealed class WindowsTests(WindowThread windows) : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("applecat-test-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Windows_voices_are_found_and_can_be_chosen()
    {
        // Nothing is said. Some editions of Windows have no voices, and then there is nothing to try.
        using var voice = WindowsVoice.Make();
        var available = voice?.Names();
        Assert.SkipWhen(available is not { Count: > 0 }, "Windows has no voices");
        if (available is { Count: > 0 } names)
        {
            Assert.Equal(names.Count, names.Distinct(StringComparer.OrdinalIgnoreCase).Count());
            Assert.All(names, n => Assert.True(voice!.Use(n, 50, 100, 60), n));

            // None in particular is the one that Windows has, also after another.
            using var usual = WindowsVoice.Make();
            Assert.True(voice!.Use("", 50, 100, 60));
            Assert.Equal(usual!.Name, voice.Name);
        }
    }

    [Fact]
    public void An_alias_does_not_take_the_place_of_another()
    {
        string[] taken = ["hi", "Bye"];
        Assert.Null(SettingsWindow.WhyNotAlias("hello", taken, null));
        Assert.Contains("There is an alias Bye already", SettingsWindow.WhyNotAlias("bye", taken, null), StringComparison.Ordinal);
        Assert.NotNull(SettingsWindow.WhyNotAlias("hi", taken, "Bye"));
        Assert.Null(SettingsWindow.WhyNotAlias("HI", taken, "hi"));
        Assert.NotNull(SettingsWindow.WhyNotAlias("two words", taken, null));
        var name = TimersWindow.Fields("timer1", n => n == "tea")[^1];
        Assert.NotNull(name.WhyNot!("tea"));
        Assert.Null(name.WhyNot("timer1"));
    }

    [Fact]
    public void Pictures_of_links_are_read_small_or_not_at_all()
    {
        var pixels = System.Windows.Media.Imaging.BitmapSource.Create(1600, 800, 96, 96, System.Windows.Media.PixelFormats.Gray8, null, new byte[1600 * 800], 1600);
        using var file = new MemoryStream();
        new System.Windows.Media.Imaging.PngBitmapEncoder { Frames = { System.Windows.Media.Imaging.BitmapFrame.Create(pixels) } }.Save(file);
        var whole = file.ToArray();
        Assert.Equal((640, 320), Pictures.Decode(whole, 320) is System.Windows.Media.Imaging.BitmapSource picture ? (picture.PixelWidth, picture.PixelHeight) : default);
        Assert.Equal(".png", Pictures.EndingOf(whole));
        Assert.Null(Pictures.Decode("<svg/>"u8.ToArray(), 320));
        Assert.Null(Pictures.Decode(new byte[] { 0x89, 0x50, 0x4E, 0x47, 1, 2 }, 320));

        // A small file that says it is 60,000 wide and high.
        whole[16] = whole[17] = whole[20] = whole[21] = 0;
        whole[18] = whole[22] = 0xEA;
        Assert.Null(Pictures.Decode(whole, 320));
    }

    [Fact]
    public void Only_the_usual_kinds_of_pictures_are_read_from_others()
    {
        var pixels = System.Windows.Media.Imaging.BitmapSource.Create(64, 32, 96, 96, System.Windows.Media.PixelFormats.Bgr24, null, new byte[64 * 32 * 3], 64 * 3);
        byte[] As(System.Windows.Media.Imaging.BitmapEncoder kind)
        {
            using var file = new MemoryStream();
            kind.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(pixels));
            kind.Save(file);
            return file.ToArray();
        }

        byte[] png = As(new System.Windows.Media.Imaging.PngBitmapEncoder());

        // An icon with that picture in it.
        byte[] icon = [0, 0, 1, 0, 1, 0, 64, 32, 0, 0, 1, 0, 24, 0, .. BitConverter.GetBytes(png.Length), 22, 0, 0, 0, .. png];
        byte[][] others = [As(new System.Windows.Media.Imaging.TiffBitmapEncoder()), As(new System.Windows.Media.Imaging.BmpBitmapEncoder()), As(new System.Windows.Media.Imaging.WmpBitmapEncoder()), icon];
        foreach (var other in others)
        {
            Assert.Null(Pictures.Decode(other, 320));
            Assert.Null(Pictures.Read(new LinkPreview("https://cats.test/", "Cats") { Image = other }, 320));
            Assert.Equal(".png", Pictures.EndingOf(other));
        }

        // For the user's own background, Windows can read them as before.
        Assert.All(others[1..3], o => Assert.NotNull(Pictures.DecodeOwn(o, 320, 1_000_000)));

        foreach (var (usual, ending) in new[] { (png, ".png"), (As(new System.Windows.Media.Imaging.JpegBitmapEncoder()), ".jpeg"), (As(new System.Windows.Media.Imaging.GifBitmapEncoder()), ".gif") })
        {
            Assert.NotNull(Pictures.Decode(usual, 320));
            Assert.Equal(ending, Pictures.EndingOf(usual));
        }

        var path = Path.Combine(_folder, "own.bmp");
        File.WriteAllBytes(path, others[1]);
        Assert.NotNull(Backdrops.Reader(path));
    }

    [Fact]
    public void Every_license_comes_along() =>
        Assert.All(AboutWindow.Parts, p => Assert.NotNull(AboutWindow.TextOf(p)));

    [Fact]
    public async Task A_portable_copy_can_have_passwords_that_work_anywhere()
    {
        var stop = TestContext.Current.CancellationToken;
        var (program, data, to) = (Path.Combine(_folder, "program"), Path.Combine(_folder, "data"), Path.Combine(_folder, "copy"));
        Directory.CreateDirectory(program);
        Directory.CreateDirectory(data);
        await File.WriteAllTextAsync(Path.Combine(program, "AppleCat.exe"), "1", stop);
        await File.WriteAllTextAsync(Path.Combine(program, "files.lst"), "AppleCat.exe", stop);
        await new SettingsStore(data).SaveAsync(new Settings());
        var here = WindowsSecrets.Open(data, hasChoice: false);
        here.Keep("account:1", "correct horse ü");
        Assert.False(here.CanChange);
        Assert.Equal(PasswordStorage.Folder, here.UsualForCopy);
        Assert.Equal(PasswordStorage.Folder, WindowsSecrets.Open(Directory.CreateDirectory(Path.Combine(_folder, "zip")).FullName, hasChoice: true).Storage);
        await using var history = new HistoryStore(Path.Combine(data, "history.db"));
        await Portable.MakeAsync(program, to, data, data, history, copied: copy => Assert.Null(here.ChangeCopy(copy, PasswordStorage.Password, "cats")));

        // The key has nothing to do with Windows any more, and here everything is as it was.
        var there = new MovableSecrets(Portable.DataBeside(to)!, new("none", "", []));
        Assert.True(there.IsLocked);
        Assert.True(there.Unlock("cats"));
        Assert.Equal("correct horse ü", there.Find("account:1"));
        Assert.False(File.Exists(Path.Combine(data, "secrets.key")));

        // Back with Windows, only Windows opens it.
        Assert.Null(WindowsSecrets.Open(Portable.DataBeside(to)!, hasChoice: true) is var own && own.Unlock("cats") ? own.Change(PasswordStorage.System) : "locked");
        Assert.Equal("correct horse ü", WindowsSecrets.Open(Portable.DataBeside(to)!, hasChoice: true).Find("account:1"));
        Assert.Null(new MovableSecrets(Portable.DataBeside(to)!, new("none", "", [])).Find("account:1"));
    }

    [Fact]
    public void Passwords_come_back_and_cannot_be_read_in_the_file()
    {
        new WindowsSecretStore(_folder).Keep("account:1", "correct horse ü");
        var file = File.ReadAllText(Path.Combine(_folder, "secrets.json"));
        Assert.DoesNotContain("horse", file, StringComparison.Ordinal);
        var back = new WindowsSecretStore(_folder);
        Assert.Equal("correct horse ü", back.Find("account:1"));
        Assert.Null(back.Find("account:2"));
        back.Keep("account:1", "");
        Assert.Null(new WindowsSecretStore(_folder).Find("account:1"));
    }

    [Fact]
    public void A_password_moved_to_another_name_or_a_broken_file_gives_nothing()
    {
        new WindowsSecretStore(_folder).Keep("account:1", "one");
        var path = Path.Combine(_folder, "secrets.json");
        File.WriteAllText(path, File.ReadAllText(path).Replace("account:1", "server:1", StringComparison.Ordinal));
        Assert.Null(new WindowsSecretStore(_folder).Find("server:1"));
        File.WriteAllText(path, "{ broken");
        Assert.Null(new WindowsSecretStore(_folder).Find("server:1"));
        Assert.True(File.Exists(path + ".broken"));
    }

    [Fact]
    public void A_portable_copy_has_its_data_beside_it_and_keeps_it() => OneThread.Run(async () =>
    {
        var (program, data, to) = (Path.Combine(_folder, "program"), Path.Combine(_folder, "profile"), Path.Combine(_folder, "stick"));
        Directory.CreateDirectory(Path.Combine(program, "Sounds"));
        Directory.CreateDirectory(data);
        File.WriteAllText(Path.Combine(program, "AppleCat.exe"), "1");
        File.WriteAllText(Path.Combine(program, "Sounds", "a.wav"), "a");
        new SettingsStore(data).Save(new Settings { IsRunning = true, Preferences = new() { SoundVolume = 42 } });
        File.WriteAllText(Path.Combine(data, "errors.log"), "old");

        // A profile inside the program's folder is no part of the program.
        var inside = Path.Combine(program, "my profile");
        Directory.CreateDirectory(inside);
        File.WriteAllText(Path.Combine(inside, "secrets.json"), "secret");
        Assert.Equal(["AppleCat.exe", Path.Combine("Sounds", "a.wav")], Portable.ProgramFiles(program, inside).Order());
        Directory.Delete(inside, recursive: true);

        // Nor is one that is the program's folder itself, or that isn't used now. Then nothing says what is whose.
        Assert.NotNull(Portable.WhyNot(program, program, to));
        Assert.Throws<IOException>(() => Portable.ProgramFiles(program, program));
        File.WriteAllText(Path.Combine(program, "settings.json"), "{}");
        Assert.NotNull(Portable.WhyNot(program, data, to));
        Assert.Throws<IOException>(() => Portable.ProgramFiles(program, data));
        File.Delete(Path.Combine(program, "settings.json"));
        Assert.Null(Portable.DataBeside(program));
        Assert.Null(Portable.WhyNot(program, data, to));
        Assert.NotNull(Portable.WhyNot(program, data, Path.Combine(program, "copy")));
        Assert.NotNull(Portable.WhyNot(program, data, Path.Combine(data, "copy")));
        Assert.NotNull(Portable.WhyNot(program, data, _folder));
        Assert.NotNull(Portable.WhyNot(program, data, data));

        await using (var history = new HistoryStore(Path.Combine(data, "history.db")))
        {
            history.Add("n", "#a", new StoredLine(DateTimeOffset.UnixEpoch, LineKind.Message, "ann", "hello"));
            // Somebody's own folder that has the name of one of ours.
            var own = Path.Combine(to, "Data.new");
            await Portable.MakeAsync(program, to, data, data, history);
            Directory.CreateDirectory(own);
            File.WriteAllText(Path.Combine(own, "mine.txt"), "mine");
            var copy = Portable.DataBeside(to)!;
            Assert.Equal(["history.db", "settings.json"], Directory.GetFiles(copy).Select(f => Path.GetFileName(f)!).Where(f => !f.EndsWith(".old", StringComparison.Ordinal)).Order());
            var settings = new SettingsStore(copy).Load();
            Assert.Equal((false, 42), (settings.IsRunning, settings.Preferences.SoundVolume));
            Assert.True(File.Exists(Path.Combine(to, "Sounds", "a.wav")));
            await using (var there = new HistoryStore(Path.Combine(copy, "history.db")))
            {
                Assert.Equal("hello", Assert.Single(await there.SearchAsync("hello")).Line.Text);
            }

            // A newer program goes over it, and what it has of its own stays.
            File.WriteAllText(Path.Combine(copy, "settings.json"), "its own");
            File.WriteAllText(Path.Combine(program, "AppleCat.exe"), "2");
            Assert.Null(Portable.WhyNot(program, data, to));
            // By the installer's list, which a hand can't lead astray, and without what is new in it no more.
            File.WriteAllText(Path.Combine(_folder, "outside.txt"), "stays");
            File.WriteAllText(Path.Combine(to, "gone.dll"), "older");
            File.WriteAllLines(Path.Combine(to, "files.lst"), ["AppleCat.exe", "gone.dll", @"..\outside.txt", @"C:\nothing.txt", @"Data\settings.json", @".\Data\settings.json", @"Data.\settings.json", @"Sounds\..\Data\settings.json", "Data/settings.json", @"Sounds\"]);
            File.WriteAllLines(Path.Combine(program, "files.lst"), ["AppleCat.exe", @"Sounds\a.wav", @"Sounds\"]);
            File.WriteAllText(Path.Combine(program, "my notes.txt"), "not a part of it");
            await Portable.MakeAsync(program, to, null, data, history);
            Assert.False(File.Exists(Path.Combine(to, "my notes.txt")));
            Assert.False(File.Exists(Path.Combine(to, "gone.dll")));
            Assert.True(File.Exists(Path.Combine(_folder, "outside.txt")));
            Assert.Equal("mine", File.ReadAllText(Path.Combine(own, "mine.txt")));
            Assert.Equal("its own", File.ReadAllText(Path.Combine(copy, "settings.json")));
            Assert.Equal("2", File.ReadAllText(Path.Combine(to, "AppleCat.exe")));
            Assert.Equal(["AppleCat.exe", "Data", "Data.new", "Sounds", "files.lst"], NamesIn(to));

            // Someone else's list says nothing about what is AppleCat's.
            File.WriteAllText(Path.Combine(to, "mine.txt"), "mine");
            File.WriteAllLines(Path.Combine(to, "files.lst"), ["mine.txt"]);
            await Portable.MakeAsync(program, to, null, data, history);
            Assert.True(File.Exists(Path.Combine(to, "mine.txt")));
            File.Delete(Path.Combine(to, "mine.txt"));

            // One that breaks off leaves the program as it was, whole.
            File.WriteAllText(Path.Combine(program, "AppleCat.exe"), "3");
            File.WriteAllText(Path.Combine(program, "Sounds", "a.wav"), "b");
            foreach (var inUse in new[] { Path.Combine(to, "Sounds", "a.wav"), Path.Combine(program, "Sounds", "a.wav") })
            {
                await using (new FileStream(inUse, FileMode.Open, FileAccess.Read, FileShare.None))
                {
                    await Assert.ThrowsAnyAsync<IOException>(() => Portable.MakeAsync(program, to, null, data, history));
                }

                Assert.Equal("2", File.ReadAllText(Path.Combine(to, "AppleCat.exe")));
                Assert.Equal("a", File.ReadAllText(Path.Combine(to, "Sounds", "a.wav")));
                Assert.Equal(["AppleCat.exe", "Data", "Data.new", "Sounds", "files.lst"], NamesIn(to));
            }

            // A folder that has the name of one of the files only shows when the old ones are away already.
            Directory.CreateDirectory(Path.Combine(to, "new.dll"));
            File.WriteAllText(Path.Combine(program, "new.dll"), "new");
            File.AppendAllLines(Path.Combine(program, "files.lst"), ["new.dll"]);
            await Assert.ThrowsAnyAsync<IOException>(() => Portable.MakeAsync(program, to, null, data, history));
            Assert.Equal("2", File.ReadAllText(Path.Combine(to, "AppleCat.exe")));
            Assert.Equal("a", File.ReadAllText(Path.Combine(to, "Sounds", "a.wav")));
            Assert.Equal(["AppleCat.exe", "Data", "Data.new", "Sounds", "files.lst", "new.dll"], NamesIn(to));
            Directory.Delete(Path.Combine(to, "new.dll"));
            await Portable.MakeAsync(program, to, null, data, history);
            Assert.Equal("3", File.ReadAllText(Path.Combine(to, "AppleCat.exe")));
            Assert.Equal("its own", File.ReadAllText(Path.Combine(copy, "settings.json")));
            Assert.Equal(["AppleCat.exe", "Data", "Data.new", "Sounds", "files.lst", "new.dll"], NamesIn(to));
        }
    });

    [Theory]
    [InlineData("AppleCat.exe", true)]
    [InlineData(@"runtimes\win-x64\.a b.dll", true)]
    [InlineData("DataFiles.dll", true)]
    [InlineData("Data", false)]
    [InlineData(@"data\settings.json", false)]
    [InlineData(@"Data \settings.json", false)]
    [InlineData(@"Data.\settings.json", false)]
    [InlineData(@".\Data\settings.json", false)]
    [InlineData(@"\Data\settings.json", false)]
    [InlineData(@"Sounds\..\Data\settings.json", false)]
    [InlineData(@"Sounds\\a.wav", false)]
    [InlineData(@"Sounds\", false)]
    [InlineData("Sounds/a.wav", false)]
    [InlineData("C:a.dll", false)]
    [InlineData("a.dll:stream", false)]
    [InlineData("*.dll", false)]
    [InlineData("", false)]
    public void A_list_of_files_has_only_plain_names_of_the_program(string name, bool isOne) => Assert.Equal(isOne, Portable.IsProgramFile(name));

    [Fact]
    public void A_portable_copy_does_not_go_through_links() => OneThread.Run(async () =>
    {
        var (program, data, to) = (Path.Combine(_folder, "program"), Path.Combine(_folder, "profile"), Path.Combine(_folder, "stick"));
        foreach (var (folder, sound) in new[] { (program, "new"), (Path.Combine(to, "Data"), "mine") })
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "a.wav"), sound);
        }

        Directory.CreateDirectory(data);
        foreach (var folder in new[] { program, to })
        {
            File.WriteAllText(Path.Combine(folder, "AppleCat.exe"), "1");
            File.WriteAllLines(Path.Combine(folder, "files.lst"), ["AppleCat.exe", @"Sounds\a.wav"]);
        }

        await LinkAsync(Path.Combine(to, "Sounds"), Path.Combine(to, "Data"));
        await using var history = new HistoryStore(Path.Combine(data, "history.db"));

        // The program has a file for that place, so it can't be put there.
        Directory.CreateDirectory(Path.Combine(program, "Sounds"));
        File.Move(Path.Combine(program, "a.wav"), Path.Combine(program, "Sounds", "a.wav"));
        await Assert.ThrowsAsync<IOException>(() => Portable.MakeAsync(program, to, null, data, history));
        Assert.Equal("mine", File.ReadAllText(Path.Combine(to, "Data", "a.wav")));

        // It has none any more, and what the older list has there stays.
        File.WriteAllLines(Path.Combine(program, "files.lst"), ["AppleCat.exe"]);
        await Portable.MakeAsync(program, to, null, data, history);
        Assert.Equal("mine", File.ReadAllText(Path.Combine(to, "Data", "a.wav")));
        Assert.Equal(["AppleCat.exe", "Data", "Sounds", "files.lst"], NamesIn(to));
        Directory.Delete(Path.Combine(to, "Sounds"));
    });

    private static async Task LinkAsync(string link, string to)
    {
        using var made = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{to}\" >nul") { CreateNoWindow = true })!;
        await made.WaitForExitAsync(TestContext.Current.CancellationToken);
        Assert.Equal(0, made.ExitCode);
    }

    private static IEnumerable<string> NamesIn(string folder) =>
        Directory.EnumerateFileSystemEntries(folder).Select(f => Path.GetFileName(f)!).Order(StringComparer.Ordinal);

    [Fact]
    public void A_portable_copy_does_not_go_where_AppleCat_is_installed()
    {
        var (program, data, to) = (Path.Combine(_folder, "program"), Path.Combine(_folder, "profile"), Path.Combine(_folder, "installed"));
        Directory.CreateDirectory(to);
        Assert.Null(Portable.WhyNot(program, data, to));
        File.WriteAllText(Path.Combine(to, "AppleCat.exe"), "1");
        Assert.NotNull(Portable.WhyNot(program, data, to));
        Directory.CreateDirectory(Path.Combine(to, "Data"));
        Assert.Null(Portable.WhyNot(program, data, to));
        File.WriteAllText(Path.Combine(to, Portable.Uninstaller), "1");
        Assert.NotNull(Portable.WhyNot(program, data, to));
    }

    [Fact]
    public void A_copy_that_fails_leaves_nothing_and_deletes_nothing() => OneThread.Run(async () =>
    {
        var (program, data, to) = (Path.Combine(_folder, "program"), Path.Combine(_folder, "profile"), Path.Combine(_folder, "stick"));
        Directory.CreateDirectory(program);
        Directory.CreateDirectory(data);
        File.WriteAllText(Path.Combine(program, "AppleCat.exe"), "1");
        File.WriteAllText(Path.Combine(data, "words.lex"), "1");
        await using var history = new HistoryStore(Path.Combine(data, "history.db"));
        await using (new FileStream(Path.Combine(data, "words.lex"), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            await Assert.ThrowsAnyAsync<IOException>(() => Portable.MakeAsync(program, to, data, data, history));
        }

        Assert.Empty(Directory.EnumerateFileSystemEntries(to));
    });

    [Theory]
    [InlineData("Ctrl+Shift+A", Key.A, ModifierKeys.Control | ModifierKeys.Shift)]
    [InlineData("Ctrl+Plus", Key.OemPlus, ModifierKeys.Control)]
    [InlineData("Ctrl+Minus", Key.OemMinus, ModifierKeys.Control)]
    [InlineData("Ctrl+Comma", Key.OemComma, ModifierKeys.Control)]
    [InlineData("Alt+Page up", Key.PageUp, ModifierKeys.Alt)]
    [InlineData("Shift+F6", Key.F6, ModifierKeys.Shift)]
    [InlineData("Ctrl+Semicolon", Key.OemSemicolon, ModifierKeys.Control)]
    [InlineData("F1", Key.F1, ModifierKeys.None)]
    public void Keys_are_written_as_people_say_them(string text, Key key, ModifierKeys modifiers)
    {
        var keys = new KeyChord(key, modifiers);
        Assert.Equal(keys, KeyChord.Parse(text));
        Assert.Equal(text, keys.ToString());
        Assert.True(keys.IsUsable);
    }

    [Theory]
    [InlineData("A")]
    [InlineData("Shift+A")]
    [InlineData("Ctrl+Alt+A")]
    [InlineData("Ctrl+Insert")]
    [InlineData("Ctrl+CapsLock")]
    [InlineData("Ctrl+NumLock")]
    [InlineData("Ctrl+RightShift")]
    [InlineData("Ctrl+LeftAlt")]
    [InlineData("Ctrl+Escape")]
    [InlineData("Ctrl+Shift+Escape")]
    [InlineData("Ctrl+C")]
    [InlineData("Alt+F4")]
    [InlineData("Escape")]
    public void Keys_that_would_get_in_the_way_are_refused(string text) => Assert.False(KeyChord.Parse(text)!.Value.IsUsable);

    [Theory]
    [InlineData("")]
    [InlineData("Ctrl+")]
    [InlineData("Ctrl+Banana")]
    [InlineData("Ctrl+12")]
    public void Nonsense_is_no_key(string text) => Assert.Null(KeyChord.Parse(text));

    [Theory]
    [InlineData("Ctrl+Insert", "screen readers")]
    [InlineData("F8, Insert", "screen readers")]
    [InlineData("Ctrl+NumLock", "NumLock")]
    [InlineData("F8, CapsLock", "Caps")]
    [InlineData("Ctrl+LeftShift", "LeftShift")]
    [InlineData("F8, LeftCtrl", "LeftCtrl")]
    [InlineData("Ctrl+Escape", "Windows")]
    [InlineData("Ctrl+Shift+Escape", "Windows")]
    public void Keys_that_cannot_reach_a_shortcut_are_explained(string text, string reason) =>
        Assert.Contains(reason, KeyText.WhyNot(text), StringComparison.OrdinalIgnoreCase);

    [Theory]
    [InlineData("Ctrl+Left", "word")]
    [InlineData("Ctrl+Right", "word")]
    [InlineData("Ctrl+Backspace", "word")]
    [InlineData("Ctrl+Delete", "word")]
    [InlineData("Ctrl+Home", "start")]
    [InlineData("Ctrl+End", "end")]
    [InlineData("F10", "menu")]
    [InlineData("Shift+F10", "menu")]
    public void Keys_for_editing_and_menus_can_be_taken_after_a_question(string keys, string part)
    {
        Assert.Null(KeyText.WhyNot(keys));
        var edits = new ShortcutEdits([], new Preferences());
        var question = ShortcutWindow.Question(edits, keys, "/back");
        Assert.Contains(part, question, StringComparison.OrdinalIgnoreCase);
        Assert.EndsWith("?", question, StringComparison.Ordinal);
        var map = new KeyMap([new("status", "Status", "F6", () => { })], new() { ["status"] = keys });
        Assert.Equal("status", map.Find(keys)?.Id);
    }

    [Theory]
    [InlineData("Alt+1", 1, 0)]
    [InlineData("Alt+0", 10, 0)]
    [InlineData("Alt+Shift+1", 11, 0)]
    [InlineData("Alt+Shift+0", 20, 0)]
    [InlineData("Alt+Q", 0, 0)]
    [InlineData("Alt+P", 0, 0)]
    [InlineData("Alt+A", 0, 0)]
    [InlineData("Alt+;", 0, 0)]
    [InlineData("Alt+Z", 0, 0)]
    [InlineData("Ctrl+1", 0, 1)]
    [InlineData("Ctrl+0", 0, 10)]
    [InlineData("Ctrl+Shift+1", 0, 1)]
    [InlineData("Ctrl+Shift+0", 0, 10)]
    [InlineData("Ctrl+Q", 0, 0)]
    public void Windows_and_messages_have_keys(string text, int window, int message)
    {
        var keys = KeyChord.Parse(text)!.Value;
        Assert.Equal((window, message), (keys.WindowNumber, keys.MessageNumber));
        Assert.Equal(text.StartsWith("Ctrl+Shift", StringComparison.Ordinal), keys.IsOther);
    }

    /// <summary>The tone is 0.4 seconds long. Some kinds add a moment of silence around it.</summary>
    [Fact]
    public void Every_kind_of_sound_can_be_read()
    {
        Assert.All(OwnSounds.Kinds, kind =>
        {
            var samples = SoundPlayer.Read(Path.Combine(AppContext.BaseDirectory, "Sounds", "beep." + kind));
            Assert.InRange(samples.Length / 2 / 48000.0, 0.35, 0.55);
            Assert.InRange(samples.Max(), 0.4f, 0.65f);

            // 660 times a second, from below zero to above it, on both sides alike.
            var crossed = Enumerable.Range(1, (samples.Length / 2) - 1).Count(i => samples[(i - 1) * 2] < -0.01f != samples[i * 2] < -0.01f && samples[(i - 1) * 2] < samples[i * 2]);
            Assert.InRange(crossed, 250, 280);
            Assert.All(Enumerable.Range(0, samples.Length / 2), i => Assert.InRange(samples[i * 2] - samples[(i * 2) + 1], -0.02f, 0.02f));
        });
        var wrong = Path.Combine(Path.GetTempPath(), $"applecat-{Guid.NewGuid():N}.ogg");
        try
        {
            File.WriteAllBytes(wrong, [.. "OggS"u8, .. new byte[200]]);
            Assert.Throws<InvalidDataException>(() => SoundPlayer.Read(wrong));

            // What comes from others can be cut off or broken anywhere, and that is an error like others.
            foreach (var kind in new[] { "ogg", "opus" })
            {
                var whole = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Sounds", "beep." + kind));
                for (var at = 60; at < whole.Length; at += 97)
                {
                    File.WriteAllBytes(wrong, whole[..at]);
                    _ = Record.Exception(() => SoundPlayer.Read(wrong));
                    var broken = (byte[])whole.Clone();
                    broken[at] ^= 0xff;
                    File.WriteAllBytes(wrong, broken);
                    _ = Record.Exception(() => SoundPlayer.Read(wrong));
                }
            }
        }
        finally
        {
            File.Delete(wrong);
        }
    }

    [Fact]
    public void Every_sound_has_a_file_that_can_be_played()
    {
        foreach (var sound in Sounds.All)
        {
            var samples = SoundPlayer.Read(SoundPlayer.FileOf(sound.Event));
            Assert.True(samples.Length > 1000, $"{sound.Event} is empty");
            Assert.True(samples.Max(Math.Abs) is > 0.02f and <= 1.01f, $"{sound.Event} can't be heard, or is too loud");
        }
    }

    [Fact]
    public void Changed_keys_go_before_the_usual_ones()
    {
        AppAction[] actions = [new("a", "_One…", "Ctrl+J", () => { }), new("b", "Two", "Ctrl+K", () => { }), new("c", "Three", "Ctrl+L", () => { })];
        var map = new KeyMap(actions, new() { ["b"] = "Ctrl+J", ["c"] = "" });
        Assert.Equal("b", map.Find("Ctrl+J")?.Id);
        Assert.Null(map.Find("Ctrl+K"));
        Assert.Null(map.KeysOf(actions[0]));
        Assert.Null(map.KeysOf(actions[2]));
        Assert.Equal("One", actions[0].Name);

        // AppleCat needs Ctrl+C itself, so the usual keys come back.
        map = new KeyMap(actions, new() { ["b"] = "Ctrl+C" });
        Assert.Equal("b", map.Find("Ctrl+K")?.Id);
        Assert.Null(map.Find("Ctrl+C"));

        // A command of the user's goes before what is usual, also one that only starts with those keys.
        map = new KeyMap(actions, [], ["Ctrl+J", "Ctrl+K, A"]);
        Assert.Null(map.Find("Ctrl+J"));
        Assert.Null(map.Find("Ctrl+K"));
        Assert.Equal("c", map.Find("Ctrl+L")?.Id);

        // The keys of a window's number can have something else, and it says what they did.
        map = new KeyMap(actions, new() { ["b"] = "Alt+Q" });
        Assert.Equal("b", map.Find("Alt+Q")?.Id);
        Assert.Null(KeyText.ByNumber("Alt+Q"));
        Assert.Equal("going to buffer 11", KeyText.ByNumber("Alt+Shift+1"));
        Assert.Equal("message 1 from the end", KeyText.ByNumber("Ctrl+1"));
        Assert.Null(KeyText.ByNumber("Ctrl+J"));
    }

    [Fact]
    public void Shortcuts_can_have_a_key_after_others()
    {
        Assert.Equal("Ctrl+K, C", KeyText.Canon("ctrl+k,c"));
        Assert.Equal("Ctrl+K, Ctrl+Comma", KeyText.Canon("Ctrl+K, Ctrl+,"));
        Assert.Null(KeyText.Canon("Ctrl+K, nothing"));
        Assert.Null(KeyText.WhyNot("Ctrl+K, C"));
        Assert.NotNull(KeyText.WhyNot("K, C"));
        Assert.NotNull(KeyText.WhyNot("Ctrl+K, Escape"));
        Assert.NotNull(KeyText.WhyNot("Ctrl+C, C"));

        // Only one of the two could ever be pressed.
        Assert.Equal("Ctrl+K", KeyText.Blocker("Ctrl+K, C", ["Ctrl+J", "Ctrl+K"]));
        Assert.Equal("Ctrl+K, C", KeyText.Blocker("Ctrl+K", ["Ctrl+K, C"]));
        Assert.Null(KeyText.Blocker("Ctrl+K, C", ["Ctrl+K, D", "Ctrl+K, C"]));
        AppAction[] actions = [new("a", "_One…", "Ctrl+J", () => { })];
        Assert.Equal("a", new KeyMap(actions, new() { ["a"] = "ctrl+k, a" }).Find("Ctrl+K, A")?.Id);
    }

    public static TheoryData<bool> Themes => [false, true];

    [Fact]
    public Task A_window_comes_back_to_where_it_was_on_any_screen() => windows.Run(() =>
    {
        foreach (var screen in System.Windows.Forms.Screen.AllScreens)
        {
            // It has a handle, but is never shown.
            var place = new WindowPlace { Left = screen.WorkingArea.Left + 60, Top = screen.WorkingArea.Top + 50, Width = 640, Height = 480 };
            var window = new System.Windows.Window();
            new System.Windows.Interop.WindowInteropHelper(window).EnsureHandle();
            Placement.Put(window, place);
            var now = new WindowPlace();
            Placement.Keep(window, now);
            Assert.Equal((place.Left, place.Top, place.Width, place.Height), (now.Left, now.Top, now.Width, now.Height));

            // Without a place it stays where Windows put it.
            Placement.Put(window, new WindowPlace());
            var still = new WindowPlace();
            Placement.Keep(window, still);
            Assert.Equal((now.Left, now.Width), (still.Left, still.Width));
            Assert.False(window.IsVisible);
            window.Close();
        }
    });

    [Theory]
    [MemberData(nameof(Themes))]
    public void Everything_can_be_read_on_every_background(bool isDark)
    {
        var its = isDark ? WindowColors.Dark : WindowColors.Light;
        var p = (Back: Readable.From(its.Back), Text: Readable.From(its.Text), Dim: Readable.From(its.Dim), Selected: Readable.From(its.Selected), Accent: Readable.From(its.Accent),
            AccentText: Readable.From(its.AccentText), Mention: Readable.From(its.Mention), Shade: Readable.From(its.Shade));
        foreach (var background in new[] { p.Back, p.Selected, p.Mention, p.Shade })
        {
            foreach (var color in new[] { p.Text, p.Dim })
            {
                Assert.True(Readable.Contrast(color, background) >= Readable.Enough, $"{color} on {background}: {Readable.Contrast(color, background):F2}");
            }

            foreach (var part in ChatColors.All)
            {
                var color = Readable.From(ChatColors.Of(new(), part, its));
                Assert.True(Readable.Contrast(color, background) >= Readable.Enough, $"{part.Name} on {background}: {Readable.Contrast(color, background):F2}");
            }

            var hardest = Readable.From(its.Hardest);
            foreach (var nick in new[] { "ann", "bob", "carol", "dave", "eve", "frank", "grace", "heidi", "ivan", "judy", "mallory", "niaj" })
            {
                Assert.True(Readable.Contrast(Readable.ForNick(nick, hardest), background) >= Readable.Enough, $"{nick} on {background}");
            }

            for (var i = 0; i < 99; i++)
            {
                var color = Readable.On(hardest, Readable.From(Irc.Text.TextColor.Numbered(i)));
                Assert.True(Readable.Contrast(color, background) >= Readable.Enough, $"Colour {i} on {background}");
            }
        }

        Assert.True(Readable.Contrast(p.AccentText, p.Accent) >= Readable.Enough);
    }

    [Fact]
    public void A_nick_keeps_its_color() =>
        Assert.Equal(Readable.ForNick("Ann", Colors.White), Readable.ForNick("ann", Colors.White));

    [Fact]
    public void The_command_line_gives_a_folder_and_a_link()
    {
        var (folder, link) = Program.Read(["--data", _folder, "irc://irc.example.org/cats"]);
        Assert.Equal((_folder, "irc://irc.example.org/cats"), (folder, link));
        Assert.Null(Program.Read(["https://example.org", "--data"]).Link);

        // A link with quotation marks in it becomes several arguments, none of which are the user's.
        var other = Path.Combine(_folder, "other");
        foreach (var wrong in new[] { "irc:", "IRCS:", "irc://" })
        {
            Assert.NotEqual(other, Program.Read([wrong, "--data", other]).Folder);
        }

        var package = Path.Combine(_folder, "a cat.applecat");
        Assert.Null(Program.Read([package]).Link);
        File.WriteAllText(package, "");
        Assert.Equal(package, Program.Read([package]).Link);
    }

    [Fact]
    public void Options_say_what_to_do_at_the_start()
    {
        var (folder, link) = Program.Read(["--data", _folder, "--connect", "Stormux", "--join", "stormux", "--background"], out var options);
        Assert.Equal((_folder, null), (folder, link));
        Assert.True(options is { Connect: "Stormux", Channel: "stormux", IsQuiet: true, HasWishes: true });

        // A wrong one never opens the usual folder.
        Assert.Throws<FormatException>(() => Program.Read(["--dta", _folder]));
        Assert.Throws<FormatException>(() => Program.Read(["--data"]));
        Assert.Equal(IconMenu.Quiet, Program.Read(["--data", _folder, IconMenu.Quiet], out _).Link);

        var once = Program.Read(["--temp"]).Folder;
        Assert.True(TemporaryData.IsOne(once));
        Assert.Null(TemporaryData.Delete(once));
    }

    [Fact]
    public void Help_fits_a_console_and_a_message_box()
    {
        Assert.All(Program.Usage.ReplaceLineEndings("\n").Split('\n'), line => Assert.True(line.Length <= 80, line));
        var lines = Program.InBox(Program.Usage).Split('\n');
        Assert.Contains("--no-connect doesn't connect to any network by itself", lines);
        Assert.Contains("-c, --connect NETWORK connects to a network by its name, or to an address such as irc.example.org:6697", lines);
        Assert.DoesNotContain(lines, line => line.StartsWith(' ') || line.Contains("  ", StringComparison.Ordinal));
    }

    [Fact]
    public void A_second_background_start_leaves_the_first_alone()
    {
        Assert.Equal("", Program.RestartArguments("", false));
        Assert.Equal("--background", Program.RestartArguments("", true));
        var folder = Path.Combine(_folder, "with a space");
        Assert.Equal($"--background --data \"{folder}\"", Program.RestartArguments(folder, true));
        Assert.Equal($"--data \"{folder}\"", Program.RestartArguments(folder, false));
        var called = 0;
        bool Call(string text)
        {
            called++;
            return true;
        }

        Assert.True(SingleInstance.HandOver("", true, Call));
        Assert.Equal(0, called);
        Assert.True(SingleInstance.HandOver("", false, Call));
        Assert.True(SingleInstance.HandOver(IconMenu.Quiet, true, Call));
        Assert.Equal(2, called);
    }

    [Fact]
    public Task The_icon_is_tried_again_and_only_then_can_the_window_hide() => windows.Run(() =>
    {
        var app = WindowThread.Make().App;
        var window = ChatWindow.Unseen(app);
        var tries = 0;
        using var icon = new TrayIcon(() => ++tries >= 3);
        icon.IsVisible = true;
        var told = new List<string>();
        Assert.False(icon.IsVisible);
        Assert.False(window.MayHide(icon.IsVisible, told.Add));
        Assert.Equal(System.Windows.WindowState.Minimized, window.WindowState);
        Assert.False(icon.ShowText("test", "nothing"));
        icon.Retry();
        Assert.False(icon.IsVisible);
        icon.Retry();
        Assert.True(icon.IsVisible);
        Assert.True(window.MayHide(icon.IsVisible, told.Add));
        Assert.True(window.MayHide(icon.IsVisible, told.Add));
        Assert.Equal("AppleCat is still running, in the notification area", Assert.Single(told));
        icon.IsVisible = false;
        icon.Retry();
        Assert.False(icon.IsVisible);
        Assert.Equal(3, tries);
        return Task.CompletedTask;
    });

    [Fact]
    public Task The_first_time_a_window_is_hidden_it_also_says_where_it_went() => windows.Run(() =>
    {
        var window = ChatWindow.Unseen(WindowThread.Make().App);
        var told = new List<string>();
        Assert.True(window.MayHide(true, told.Add));
        Assert.True(window.MayHide(true, told.Add));
        Assert.Equal("AppleCat is still running, in the notification area", Assert.Single(told));
        return Task.CompletedTask;
    });

    [Fact]
    public Task Exit_asks_only_once_at_a_time() => windows.Run(async () =>
    {
        var window = ChatWindow.Unseen(WindowThread.Make().App);
        var asked = 0;
        var front = 0;
        bool Ask()
        {
            if (++asked == 1)
            {
                _ = window.AskToExitAsync(Ask, () => front++);
            }

            return false;
        }

        await window.AskToExitAsync(Ask);
        Assert.Equal(1, asked);
        Assert.Equal(1, front);
        await window.AskToExitAsync(Ask);
        Assert.Equal(2, asked);
    });

    [Fact]
    public Task Windows_can_be_quiet_for_sounds_or_speech_or_both() => windows.Run(async () =>
    {
        var app = WindowThread.Make(new NetworkConfig { Name = "Test", ConnectAtStart = false }).App;
        var server = app.Networks[0].Server;
        WindowsQuiet.Install(app);
        foreach (var (mode, state) in new[] { (1, 5), (2, 5), (0, 2), (0, 3), (0, 4) })
        {
            WindowsQuiet.Apply(app, mode, state);
            Assert.True(app.Quiet.SystemMutesSounds);
            Assert.False(app.Quiet.SystemMutesSpeech);
            Assert.False(app.Quiet.IsOn);
        }

        // AppleCat's own full screen is no reason, and a presentation always is.
        Assert.Equal([0, 0, 4, 5], new[] { 2, 3, 4, 5 }.Select(s => WindowsQuiet.StateFor(s, isOurs: true)));
        Assert.Equal([2, 3, 4, 5], new[] { 2, 3, 4, 5 }.Select(s => WindowsQuiet.StateFor(s, isOurs: false)));

        Assert.True(await Commands.TypedAsync(app, server, "/set dnd_system_speech on"));
        Assert.True(await Commands.TypedAsync(app, server, "/set dnd_system_sounds off"));
        WindowsQuiet.Apply(app, 1, 5);
        Assert.True(app.Quiet.SystemMutesSpeech);
        Assert.False(app.Quiet.SystemMutesSounds);
        foreach (var state in new[] { 0, 1, 5, 7 })
        {
            WindowsQuiet.Apply(app, 0, state);
            Assert.False(app.Quiet.SystemMutesSpeech);
            Assert.False(app.Quiet.SystemMutesSounds);
        }
    });

    [Fact]
    public Task The_icon_is_needed_while_AppleCat_can_stay_running() => windows.Run(async () =>
    {
        var app = WindowThread.Make(new NetworkConfig { Name = "Test", ConnectAtStart = false }).App;
        var server = app.Networks[0].Server;
        WindowsQuiet.Install(app);
        var p = app.Preferences;
        var tray = Assert.Single(app.SystemSettings, option => option.Name == "tray_icon");
        Assert.Equal("on", tray.Read(p));
        Assert.True(await Commands.TypedAsync(app, server, "/set tray_icon off"));
        Assert.Equal("off", tray.Read(p));
        Assert.True(p.ShowsNotifications);
        Assert.True(await Commands.TypedAsync(app, server, "/set keep_running on"));
        Assert.Equal("on", tray.Read(p));
        Assert.False(await Commands.TypedAsync(app, server, "/set tray_icon off"));
        Assert.Contains("keep", app.Announcer.Last, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("on", tray.Read(p));
        Assert.True(await Commands.TypedAsync(app, server, "/set keep_running off"));
        Assert.Equal("off", tray.Read(p));
    });

    [Fact]
    public Task The_icon_menu_follows_do_not_disturb() => windows.Run(() =>
    {
        var app = WindowThread.Make().App;
        var actions = new List<string>();
        var menu = Outside.TrayCommands(app, () => actions.Add("open"), () => actions.Add("settings"), () => actions.Add("exit"));
        Assert.Equal(["Open AppleCat", "Do not disturb", "Settings", "Exit"], menu.Select(item => item.Title));
        Assert.False(menu[1].IsChecked);
        menu[0].Run();
        menu[1].Run();
        Assert.True(app.Quiet.IsOn);
        Assert.True(menu[1].IsChecked);
        app.Quiet.Toggle();
        Assert.False(menu[1].IsChecked);
        menu[2].Run();
        menu[3].Run();
        Assert.Equal(["open", "settings", "exit"], actions);
    });

    [Fact]
    public void The_menu_of_the_icon_leads_back_to_its_buffers() => OneThread.Run(async () =>
    {
        await using var t = new TestApp();
        var app = t.App;
        string[] names = ["#cats", "#a\"b --data C:\\x", "#a/b c"];
        foreach (var name in names)
        {
            app.Networks[0].Open(name, ConversationKind.Channel);
        }

        app.Current = app.Networks[0].Server;
        app.Preferences.IconMenuBuffers = 20;
        var entries = IconMenu.Entries(app, _folder, isPortable: false);
        foreach (var name in names)
        {
            var entry = Assert.Single(entries, e => e.Title.StartsWith(name + ",", StringComparison.Ordinal));

            // Whatever is in a name, it is one word, and the folder stays the user's.
            var words = entry.Arguments[(entry.Arguments.IndexOf(IconMenu.GoTo, StringComparison.Ordinal))..].Split(' ');
            Assert.Equal(2, words.Length);
            Assert.DoesNotContain('"', words[1]);
            var (folder, call) = Program.Read(["--data", _folder, .. words]);
            Assert.Equal(_folder, folder);
            Assert.True(IconMenu.IsCall(call!));
            Assert.Equal(name, IconMenu.Find(app, call!)?.Name);
        }

        var cats = t.Network.Find("#cats")!;
        var old = entries.Single(e => e.Title.StartsWith("#cats,", StringComparison.Ordinal)).Arguments;
        var pets = app.AddWindow("pets", Levels.None)!;
        Assert.True(app.Hold(pets, cats));
        Assert.Same(pets, IconMenu.Find(app, old[old.IndexOf(IconMenu.GoTo, StringComparison.Ordinal)..]));
        Assert.DoesNotContain(IconMenu.Entries(app, "", isPortable: false), e => e.Title.StartsWith("#cats,", StringComparison.Ordinal));

        Assert.Equal(IconMenu.Quiet, Program.Read([IconMenu.Quiet]).Link);
        Assert.Null(IconMenu.Find(app, "--go nothing/here"));
        Assert.False(IconMenu.IsCall("irc://irc.example.org/cats"));

        // A portable copy may be on someone else's computer, where Windows keeps that menu.
        Assert.False(Assert.Single(IconMenu.Entries(app, _folder, isPortable: true)).IsBuffer);
        Assert.Null(IconMenu.InPortable.Write(app.Preferences, "on"));
        Assert.Equal(IconMenu.Entries(app, _folder, isPortable: false), IconMenu.Entries(app, _folder, isPortable: true));
        app.Preferences.IconMenuBuffers = 0;
        Assert.False(Assert.Single(IconMenu.Entries(app, "", isPortable: false)).IsBuffer);
    });

    [Theory]
    [InlineData("empty", true)]
    [InlineData("irc", false)]
    [InlineData("ircs", false)]
    [InlineData("chosen", false)]
    [InlineData("latest", false)]
    [InlineData("all users", false)]
    public void Setup_offers_links_only_when_no_other_program_has_them(string previous, bool expected)
    {
        var name = @"Software\AppleCat tests " + Guid.NewGuid().ToString("N");
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(name);
            using var classes = key.CreateSubKey("Classes for all users");
            const string Choices = @"Software\Microsoft\Windows\Shell\Associations\UrlAssociations\irc\";
            const string Command = @"\shell\open\command";
            if (previous == "all users")
            {
                using var other = classes.CreateSubKey("ircs" + Command);
                other.SetValue("", "other.exe %1");
            }
            else if (previous is "chosen" or "latest")
            {
                using var other = key.CreateSubKey(Choices + (previous == "chosen" ? "UserChoice" : @"UserChoiceLatest\ProgId"));
                other.SetValue("ProgId", "Other.irc");
            }
            else if (previous != "empty")
            {
                using var other = key.CreateSubKey(@"Software\Classes\" + previous + Command);
                other.SetValue("", "other.exe %1");
            }

            var ours = new Registration(key, @"C:\Our cat\AppleCat.exe", classes);
            ours.OpenLinksIfFree();
            using var irc = key.OpenSubKey(@"Software\Classes\irc" + Command);
            using var ircs = key.OpenSubKey(@"Software\Classes\ircs" + Command);
            if (expected)
            {
                Assert.True(ours.OpensLinks);
            }
            else
            {
                Assert.Equal(previous == "irc" ? "other.exe %1" : null, irc?.GetValue(""));
                Assert.Equal(previous == "ircs" ? "other.exe %1" : null, ircs?.GetValue(""));
            }
        }
        finally
        {
            Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(name, throwOnMissingSubKey: false);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Giving_the_links_back_restores_the_whole_registration(bool hasCommand)
    {
        var name = @"Software\AppleCat tests " + Guid.NewGuid().ToString("N");
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(name);
            const string Root = @"Software\Classes\irc";
            const string Icon = @"%SystemRoot%\old.exe,1";
            using (var original = key.CreateSubKey(Root))
            {
                original.SetValue("", "Original");
                original.SetValue("Flags", 42);
                original.SetValue("Names", new[] { "light", "dark" });
                using var icon = original.CreateSubKey("DefaultIcon");
                icon.SetValue("", Icon, Microsoft.Win32.RegistryValueKind.ExpandString);
                using var extra = original.CreateSubKey(@"shell\join\command");
                extra.SetValue("", "other.exe --join %1");
                if (hasCommand)
                {
                    using var command = original.CreateSubKey(@"shell\open\command");
                    command.SetValue("", "other.exe %1");
                }
            }

            var ours = new Registration(key, @"C:\Our cat\AppleCat.exe");
            var another = new Registration(key, @"D:\Copy\AppleCat.exe");
            ours.OpenLinks(true);
            another.OpenLinks(true);
            ours.OpenLinks(false);
            Assert.True(another.OpensLinks);
            another.OpenLinks(false);
            using var restored = key.OpenSubKey(Root);
            Assert.NotNull(restored);
            Assert.Equal("Original", restored.GetValue(""));
            Assert.Null(restored.GetValue("URL Protocol"));
            Assert.Equal(42, restored.GetValue("Flags"));
            Assert.Equal(["light", "dark"], Assert.IsType<string[]>(restored.GetValue("Names")));
            using var otherIcon = restored.OpenSubKey("DefaultIcon");
            Assert.NotNull(otherIcon);
            Assert.Equal(Microsoft.Win32.RegistryValueKind.ExpandString, otherIcon.GetValueKind(""));
            Assert.Equal(Icon, otherIcon.GetValue("", null, Microsoft.Win32.RegistryValueOptions.DoNotExpandEnvironmentNames));
            using var join = restored.OpenSubKey(@"shell\join\command");
            Assert.Equal("other.exe --join %1", join?.GetValue(""));
            using var first = restored.OpenSubKey(@"shell\open\command");
            Assert.Equal(hasCommand ? "other.exe %1" : null, first?.GetValue(""));
        }
        finally
        {
            Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(name, throwOnMissingSubKey: false);
        }
    }

    [Fact]
    public void Windows_can_open_links_with_AppleCat_and_start_it()
    {
        // A key of our own, so that nothing of the user's is touched.
        var name = @"Software\AppleCat tests " + Guid.NewGuid().ToString("N");
        using var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(name);
        try
        {
            string? Command(string scheme)
            {
                using var open = key.OpenSubKey($@"Software\Classes\{scheme}\shell\open\command");
                return open?.GetValue("") as string;
            }

            void Set(string path, string value, object data)
            {
                using var open = key.CreateSubKey(path);
                open.SetValue(value, data);
            }

            var ours = new Registration(key, @"C:\Our cat\AppleCat.exe");
            var other = new Registration(key, @"D:\Copy\AppleCat.exe");
            Assert.False(ours.OpensLinks || ours.StartsWithWindows);
            ours.OpenLinks(true);
            Assert.True(ours.OpensLinks);
            Assert.False(other.OpensLinks);
            Assert.Equal("\"C:\\Our cat\\AppleCat.exe\" \"%1\"", Command("ircs"));

            // Another program that the user chose in Windows comes first, and its links aren't ours to take away.
            Set(@"Software\Microsoft\Windows\Shell\Associations\UrlAssociations\irc\UserChoice", "ProgId", "Other.irc");
            Assert.True(ours.IsOtherChosen);
            Assert.False(ours.OpensLinks);
            Set(@"Software\Classes\irc\shell\open\command", "", "other.exe %1");
            other.OpenLinks(false);
            Assert.NotNull(Command("ircs"));
            ours.OpenLinks(false);
            Assert.Equal(("other.exe %1", null), (Command("irc"), Command("ircs")));

            // What opened links before gets them back.
            ours.OpenLinks(true);
            Assert.Equal(Command("ircs"), Command("irc"));
            other.OpenLinks(true);
            other.OpenLinks(false);
            Assert.Equal(("other.exe %1", null), (Command("irc"), Command("ircs")));

            // A copy made by an older AppleCat has just the command.
            ours.OpenLinks(true);
            Set(@"Software\AppleCat\Before", "ircs", "previous.exe %1");
            ours.OpenLinks(false);
            Assert.Equal("previous.exe %1", Command("ircs"));

            Assert.False(ours.OpensPackages);
            ours.OpenPackages(true);
            Assert.True(ours.OpensPackages);
            other.OpenPackages(false);
            Assert.True(ours.OpensPackages);
            ours.OpenPackages(false);
            Assert.False(ours.OpensPackages);
            using (var classes = key.OpenSubKey(@"Software\Classes"))
            {
                Assert.DoesNotContain(classes!.GetSubKeyNames(), n => n.Contains("applecat", StringComparison.OrdinalIgnoreCase));
            }

            ours.StartWithWindows(true);
            Assert.True(ours.StartsWithWindows);

            // Switched off in Task Manager.
            const string Switches = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
            Set(Switches, "AppleCat", new byte[] { 3, 0, 0, 0 });
            Assert.False(ours.StartsWithWindows);
            ours.StartWithWindows(true);
            Assert.True(ours.StartsWithWindows);
            other.StartWithWindows(false);
            Assert.True(ours.StartsWithWindows);
            ours.StartWithWindows(false);
            Assert.False(ours.StartsWithWindows);
        }
        finally
        {
            Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(name);
        }
    }

    [Fact]
    public void A_second_AppleCat_waits_for_one_that_is_ending() => OneThread.Run(async () =>
    {
        var first = SingleInstance.Start(_folder, "")!;
        _ = first.ListenAsync(_ => Assert.Fail("Nothing may be handed over any more"));
        first.StopListening();
        using var asked = new ManualResetEventSlim();
        var starting = Task.Run(() => SingleInstance.Start(_folder, "", asked.Set), TestContext.Current.CancellationToken);

        // It has asked once by then, and got no answer.
        await Task.Run(() => asked.Wait(TimeSpan.FromSeconds(20)), TestContext.Current.CancellationToken);
        Assert.True(asked.IsSet);
        Assert.False(starting.IsCompleted);
        first.Dispose();
        using var second = await starting;
        Assert.True(second?.IsFirst);
    });

    [Fact]
    public void The_same_folder_by_another_path_is_the_same_AppleCat() => OneThread.Run(async () =>
    {
        var (real, link) = (Path.Combine(_folder, "real"), Path.Combine(_folder, "link"));
        Directory.CreateDirectory(real);
        await LinkAsync(link, real);

        using (var first = new SingleInstance(real))
        {
            var called = new TaskCompletionSource<string>();
            _ = first.ListenAsync(text => called.TrySetResult(text));
            using var second = new SingleInstance(link);
            Assert.Equal((true, false), (first.IsFirst, second.IsFirst));
            Assert.True(await Task.Run(() => second.Call("irc://irc.example.org/cats"), TestContext.Current.CancellationToken));
            Assert.Equal("irc://irc.example.org/cats", await called.Task);
        }

        using var next = new SingleInstance(link);
        Assert.True(next.IsFirst);
        next.Dispose();
        Assert.Empty(Directory.GetFiles(real));
        Directory.Delete(link);
    });

    [Fact]
    public void Only_who_has_the_file_of_a_folder_is_the_first() => OneThread.Run(async () =>
    {
        // Another path to the folder has the file already, but its name isn't in it yet.
        var path = Path.Combine(_folder, SingleInstance.LockName);
        await using (var file = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read, 0, FileOptions.DeleteOnClose))
        {
            var starting = Task.Run(() => new SingleInstance(_folder), TestContext.Current.CancellationToken);
            await Task.Delay(200, TestContext.Current.CancellationToken);
            Assert.False(starting.IsCompleted);
            file.Write("AppleCat-0123"u8);
            using var second = await starting;
            Assert.False(second.IsFirst);
        }

        // Nobody can be told from this one, and two at once would spoil each other's files.
        File.WriteAllText(path, "");
        File.SetAttributes(path, FileAttributes.ReadOnly);
        var problem = await Assert.ThrowsAsync<IOException>(() => Task.Run(() => SingleInstance.Start(_folder, ""), TestContext.Current.CancellationToken));
        Assert.Contains(SingleInstance.LockName, problem.Message, StringComparison.Ordinal);
        File.SetAttributes(path, FileAttributes.Normal);

        // One that was left behind when the computer went off is in nobody's way.
        using var first = SingleInstance.Start(_folder, "");
        Assert.True(first?.IsFirst);
    });

    [Fact]
    public void A_second_AppleCat_hands_over_what_it_was_asked() => OneThread.Run(async () =>
    {
        using var first = new SingleInstance(_folder);
        using var second = new SingleInstance(_folder);
        using var elsewhere = new SingleInstance(Path.Combine(_folder, "other"));
        Assert.Equal((true, false, true), (first.IsFirst, second.IsFirst, elsewhere.IsFirst));
        var called = new System.Collections.Concurrent.ConcurrentQueue<string>();
        _ = first.ListenAsync(called.Enqueue);
        await Task.Run(() => second.Call("irc://irc.example.org/cats"), TestContext.Current.CancellationToken);
        await Task.Run(() => second.Call(""), TestContext.Current.CancellationToken);
        for (var i = 0; i < 100 && called.Count < 2; i++)
        {
            await Task.Delay(50, TestContext.Current.CancellationToken);
        }

        Assert.Equal(["irc://irc.example.org/cats", ""], called);
    });

    [Theory]
    [InlineData(UpdateCheck.Daily, UpdateCheck.Daily, "")]
    [InlineData(UpdateCheck.Never, UpdateCheck.Never, "")]
    [InlineData(UpdateCheck.Never, UpdateCheck.Daily, " (now AppleCat never, scripts and plugins every day)")]
    [InlineData(UpdateCheck.Weekly, UpdateCheck.Never, " (now AppleCat every week, scripts and plugins never)")]
    [InlineData(UpdateCheck.AtStart, UpdateCheck.AtStart, " (now AppleCat at each start, scripts and plugins at each start)")]
    public void Setup_tells_schedules_that_its_check_box_does_not_have(UpdateCheck program, UpdateCheck extensions, string told) =>
        Assert.Equal(told, SetupWindow.Schedules(new Preferences { UpdateCheck = program, ExtensionCheck = extensions }));

    [Fact]
    public void Resetting_shortcuts_leaves_the_terminal_side_alone()
    {
        var p = new Preferences();
        p.CommandKeys["terminal/F9"] = "/status";
        p.Keys["terminal/find"] = "F8";
        p.Keys["find"] = "F7";
        var keys = new ShortcutEdits([new("find", "Search", "Ctrl+F", () => { })], p);
        keys.ResetAll();
        Assert.Equal("F8", keys.OfActions["terminal/find"]);
        Assert.False(keys.OfActions.ContainsKey("find"));
        Assert.Empty(keys.OfCommands);
        Assert.Equal("Ctrl+F", Assert.Single(keys.All).Keys);
    }

    [Fact]
    public void Shortcuts_are_added_changed_and_reset()
    {
        AppAction Of(string id, string keys) => new(id, id.ToUpperInvariant(), keys, () => { });
        AppAction[] actions = [Of("networks", "Ctrl+N"), Of("search", "Ctrl+F"), Of("lag", "")];
        var preferences = new Preferences { CommandKeys = { ["F7"] = "/away Lunch" } };
        var keys = new ShortcutEdits(actions, preferences);
        string Now() => string.Join("; ", keys.All);
        Assert.Equal("NETWORKS: Ctrl+N; SEARCH: Ctrl+F; /away Lunch: F7", Now());
        Assert.Equal(["networks", "/back now", null, null], new[] { "Networks", " /back now ", "back", "" }.Select(keys.Read));

        // What had the keys loses them. More keys for an action are listed by its name too.
        keys.Bind("lag", "Ctrl+N");
        keys.Bind("search", "F3");
        Assert.Equal("SEARCH: Ctrl+F; LAG: Ctrl+N; SEARCH: F3; /away Lunch: F7", Now());
        Assert.Equal("/search", keys.OfCommands["F3"]);

        // Changing one gives its old keys back.
        keys.Bind("/back", "F7", keys.All[3]);
        keys.Bind("search", "F4", keys.All[0]);
        Assert.Equal("SEARCH: F4; LAG: Ctrl+N; SEARCH: F3; /back: F7", Now());
        Assert.True(ShortcutEdits.CanReset(keys.All[0]));
        keys.Bind("search", "Ctrl+F", keys.All[0]);
        Assert.False(keys.OfActions.ContainsKey("search"));
        keys.Remove(keys.All[0]);
        Assert.Equal("LAG: Ctrl+N; SEARCH: F3; /back: F7", Now());

        // Neither side of the question has a password in it.
        keys.Bind("/setkey #cats hunter2", "F8");
        Assert.Equal("F8 is the shortcut for A command with a password in it. Use it for /back instead?", ShortcutWindow.Question(keys, "F8", "/back"));
        Assert.Equal("F7 is the shortcut for /back. Use it for the command with a password in it instead?", ShortcutWindow.Question(keys, "F7", "/setkey #cats hunter2"));
        Assert.Null(ShortcutWindow.Question(keys, "F9", "/back"));
        keys.Remove(keys.All.Single(k => k.Keys == "F8"));

        // A command keeps keys that an action usually has.
        keys.Bind("/clear", "Ctrl+F");
        keys.ResetAll();
        Assert.Equal("NETWORKS: Ctrl+N; /clear: Ctrl+F; SEARCH: F3; /back: F7", Now());
        Assert.Equal("/away Lunch", preferences.CommandKeys["F7"]);
    }
}
