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

using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using AppleCat.Core;
using AppleCat.Core.Extensions;
using AppleCat.Core.Tests;

namespace AppleCat.Tests;

/// <summary>What the windows for scripts and plugins do. None of them is shown.</summary>
/// <remarks>Not at the same time as those that have an application, since WPF then gives what it made for one thread to the other.</remarks>
[Collection(nameof(DescribedTests))]
public sealed class ScriptsWindowTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("applecat-test-").FullName;
    private readonly Site _site = new();

    public void Dispose()
    {
        _site.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    /// <summary>AppleCat's site, without a web server.</summary>
    private sealed class Site : HttpMessageHandler
    {
        public Dictionary<string, byte[]> Files { get; } = [];

        /// <summary>What is held back until it is let go, or stopped.</summary>
        public (string Name, TaskCompletionSource Go, TaskCompletionSource Came)? Held { get; set; }

        public TaskCompletionSource HoldBack(string name)
        {
            Held = (name, new(), new());
            return Held.Value.Came;
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = Catalog.Site.MakeRelativeUri(request.RequestUri!).ToString();
            if (Held is { } held && path.Contains(held.Name, StringComparison.Ordinal))
            {
                held.Came.TrySetResult();
                await held.Go.Task.WaitAsync(cancellationToken);
            }

            return Files.TryGetValue(path, out var file) ? new HttpResponseMessage { Content = new ByteArrayContent(file) } : new HttpResponseMessage(HttpStatusCode.NotFound);
        }
    }

    /// <summary>Runs on a thread for windows, with a limit in time.</summary>
    private static void Run(Func<Task> test)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            var frame = new DispatcherFrame();
            var limit = new DispatcherTimer { Interval = TimeSpan.FromSeconds(60) };
            limit.Tick += (_, _) =>
            {
                failure = new TimeoutException("It took more than a minute.");
                frame.Continue = false;
            };
            limit.Start();
            async void Start()
            {
                try
                {
                    await test();
                }
#pragma warning disable CA1031 // It is thrown again below, on the thread of the test.
                catch (Exception e)
#pragma warning restore CA1031
                {
                    failure = e;
                }

                frame.Continue = false;
            }

            Dispatcher.CurrentDispatcher.BeginInvoke(Start);
            Dispatcher.PushFrame(frame);
            limit.Stop();
            Dispatcher.CurrentDispatcher.InvokeShutdown();
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure is not null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(failure);
        }
    }

    private static string Script(string version, string says, string more = "") =>
        $"// Says something.\n// @version {version}\n// @author Ann\n// @license MIT\n{more}applecat.command(\"purr\", (text, where) => where.print(\"{says}\"));";

    private static string Library(string version) => $"// Counts.\n// @kind library\n// @version {version}\n// @author Ann\n// @license MIT\napplecat.provide({{ one: () => 1 }});";

    private string Packed(string name, string source)
    {
        var folder = Directory.CreateDirectory(Path.Combine(_folder, "made", Guid.NewGuid().ToString("N"))).FullName;
        File.WriteAllText(Path.Combine(folder, name + ".js"), source);
        var path = Path.Combine(folder, name + ExtensionPackage.Ending);
        ExtensionPackage.OfScript(Path.Combine(folder, name + ".js")).Save(path);
        return path;
    }

    private void Offer(params string[] packages)
    {
        _site.Files.Clear();
        List<CatalogItem> items = [];
        foreach (var path in packages)
        {
            var (package, bytes) = (ExtensionPackage.Open(path), File.ReadAllBytes(path));
            _site.Files[$"{package.Info.Kind}s/packages/{package.Info.Name}.applecat"] = bytes;
            items.Add(new CatalogItem(package.Info, [.. package.Uses], bytes.Length, Convert.ToHexString(SHA256.HashData(bytes))));
        }

        _site.Files["scripts/index.json"] = Encoding.UTF8.GetBytes(new CatalogIndex([.. items]).Write());
        _site.Files["plugins/index.json"] = Encoding.UTF8.GetBytes(new CatalogIndex([]).Write());
    }

    private string Data => Path.Combine(_folder, "data");

    private TestApp App() => new(folder: Data, web: _site);

    private void Write(string name, string source) => File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(Data, "scripts")).FullName, name + ".js"), source);

    private static IEnumerable<T> Parts<T>(DependencyObject from) =>
        LogicalTreeHelper.GetChildren(from).OfType<DependencyObject>().SelectMany(Parts<T>).Concat(from is T it ? [it] : []);

    private static Button ButtonOf(DependencyObject from, string title) => Parts<Button>(from).First(b => ((string)b.Content).Replace("_", "", StringComparison.Ordinal) == title);

    private static void Press(DependencyObject from, string title)
    {
        var button = ButtonOf(from, title);
        Assert.True(button is { IsEnabled: true, Visibility: Visibility.Visible }, $"{title} can't be pressed");
        button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
    }

    private static List<string> RowsOf(RowList list) => [.. list.Rows<object>().Select(r => r.ToString()!)];

    private static RowList ScriptsIn(Window window) => Parts<RowList>(window).Single(l => System.Windows.Automation.AutomationProperties.GetName(l) == "Scripts");

    private static string DetailsOf(Window window) => Parts<TextBox>(window).Single(b => System.Windows.Automation.AutomationProperties.GetName(b) == "Details").Text;

    private static async Task<bool> Idle(ExtensionWork work)
    {
        while (work.IsBusy)
        {
            await Task.Delay(10);
        }

        return true;
    }

    /// <summary>Installs what is offered, and offers the next version of it.</summary>
    private async Task Installed(TestApp t, params string[] names)
    {
        Offer([.. names.Select(n => Packed(n, Script("1.0.0", "one")))]);
        Assert.Null(await t.App.Catalog.RefreshAsync());
        foreach (var item in t.App.Catalog.Items)
        {
            Assert.Null(await t.App.Catalog.InstallAsync(item, loads: false));
        }

        Offer([.. names.Select(n => Packed(n, Script("2.0.0", "two")))]);
        Assert.Null(await t.App.Catalog.RefreshAsync());
        t.Listener.Take();
    }

    [Fact]
    public void What_you_changed_is_only_replaced_when_you_say_so() => Run(async () =>
    {
        await using var t = App();
        await Installed(t, "greet", "purr");
        Write("purr", Script("1.0.0", "mine"));
        var mine = File.ReadAllText(t.App.Extensions.ScriptPath("purr"));
        var window = new ScriptsWindow(null!, t.App);
        List<string> asked = [];
        window.Work.Asks = (name, why) =>
        {
            asked.Add($"{name}: {why}");
            return false;
        };
        window.Work.Warns = p => Assert.Fail(p);
        var list = ScriptsIn(window);
        Assert.Equal(["greet 1.0.0, not loaded, update to 2.0.0 available", "purr 1.0.0, not loaded, update to 2.0.0 available, made or changed by you"], RowsOf(list));

        // Not without a yes.
        list.SelectedItem = list.Rows<object>().Last();
        Press(window, "Update");
        await Idle(window.Work);
        Assert.StartsWith("purr: You changed purr since you got it from AppleCat's site. Version 2.0.0", Assert.Single(asked), StringComparison.Ordinal);
        Assert.Equal(["! purr stays as it is"], t.Listener.Take());

        // Nor along with the others, and that is said.
        Press(window, "Update all");
        await Idle(window.Work);
        Assert.Single(asked);
        Assert.Equal(["! Updating", "! 1 update installed. purr stays as it is, because you made or changed it"], t.Listener.Take());
        Assert.Contains("two", File.ReadAllText(t.App.Extensions.ScriptPath("greet")), StringComparison.Ordinal);
        Assert.Equal(mine, File.ReadAllText(t.App.Extensions.ScriptPath("purr")));
        Assert.False(ButtonOf(window, "Update all").IsEnabled);

        // With one, what was there is kept.
        window.Work.Asks = (_, _) => true;
        Press(window, "Update");
        await Idle(window.Work);
        Assert.Equal("! purr updated to 2.0.0", t.Listener.Take()[^1]);
        Assert.Equal(mine, File.ReadAllText(Path.Combine(t.App.Extensions.KeptFolder(isPlugin: false), "purr", "purr.js")));
        window.Close();
    });

    [Fact]
    public void One_of_your_own_with_a_name_of_the_site_has_no_update() => Run(async () =>
    {
        await using var t = App();
        Write("purr", "// Mine.\n// @version 1.0.0");
        Offer(Packed("purr", Script("2.0.0", "theirs")));
        Assert.Null(await t.App.Catalog.RefreshAsync());
        var window = new ScriptsWindow(null!, t.App);
        Assert.Equal(["purr 1.0.0, not loaded"], RowsOf(ScriptsIn(window)));
        window.Close();

        // Get more has it, and asks.
        var more = new CatalogWindow(null, t.App, isAtScripts: true);
        var asked = 0;
        more.Work.Asks = (_, _) => ++asked < 0;
        Assert.StartsWith("Your purr is one that you made or changed", DetailsOf(more), StringComparison.Ordinal);
        Press(more, "Install again");
        Assert.Equal(1, asked);
        Assert.StartsWith("// Mine.", File.ReadAllText(t.App.Extensions.ScriptPath("purr")), StringComparison.Ordinal);
        more.Close();
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Cancel_means_that_nothing_is_installed(bool comesAfterwards) => Run(async () =>
    {
        await using var t = App();
        Offer(Packed("tally", Library("1.0.0")));
        var package = ExtensionPackage.Open(Packed("purr", Script("1.0.0", "one", "// @uses tally 1.0.0\n")));
        var window = new InstallWindow(null, t.App, package);
        window.Work.Warns = p => Assert.Fail(p);
        var came = _site.HoldBack("tally");
        var installing = window.InstallAsync();
        await came.Task;
        Assert.Equal(["! Getting tally"], t.Listener.Take());

        // A second press while it is on its way does nothing but say so.
        await window.InstallAsync();
        Assert.Equal(["! Still busy with the last one"], t.Listener.Take());
        window.Close();
        if (comesAfterwards)
        {
            _site.Held!.Value.Go.SetResult();
        }

        await installing;
        Assert.Equal(["! Canceled. Nothing was installed"], t.Listener.Take());
        Assert.Empty(t.App.Extensions.Available(isPlugin: false));
        Assert.Empty(t.App.Extensions.Loaded);
        Assert.False(window.Work.IsBusy);
    });

    [Fact]
    public void An_install_from_the_site_has_a_button_that_stops_it() => Run(async () =>
    {
        await using var t = App();
        Offer(Packed("greet", Script("1.0.0", "one")), Packed("purr", Script("1.0.0", "one")));
        Assert.Null(await t.App.Catalog.RefreshAsync());
        var window = new CatalogWindow(null, t.App, isAtScripts: true);
        window.Work.Warns = p => Assert.Fail(p);
        Assert.Equal(Visibility.Collapsed, ButtonOf(window, "Cancel").Visibility);
        var came = _site.HoldBack("packages/greet");
        Press(window, "Install");
        await came.Task;
        Press(window, "Cancel");
        await Idle(window.Work);
        Assert.Equal(["! Getting greet", "! Canceled. Nothing was installed"], t.Listener.Take());
        Assert.Equal(Visibility.Collapsed, ButtonOf(window, "Cancel").Visibility);
        Assert.Empty(t.App.Extensions.Available(isPlugin: false));

        // It can be done again at once.
        _site.Held = null;
        Press(window, "Install");
        await Idle(window.Work);
        Assert.Equal(["! Getting greet", "! greet installed and loaded"], t.Listener.Take());

        // Whatever goes wrong, the window isn't busy for ever.
        await Assert.ThrowsAsync<InvalidOperationException>(() => window.Work.RunAsync(_ => throw new InvalidOperationException()));
        Assert.False(window.Work.IsBusy);
        window.Close();
    });

    [Fact]
    public void Stopping_all_updates_says_how_many_were_done() => Run(async () =>
    {
        await using var t = App();
        await Installed(t, "greet", "purr");
        var window = new ScriptsWindow(null!, t.App);
        window.Work.Warns = p => Assert.Fail(p);
        var came = _site.HoldBack("packages/purr");
        Press(window, "Update all");
        await came.Task;
        Press(window, "Cancel");
        await Idle(window.Work);
        Assert.Equal("! Canceled. 1 update installed before that", t.Listener.Take()[^1]);
        Assert.Contains("one", File.ReadAllText(t.App.Extensions.ScriptPath("purr")), StringComparison.Ordinal);
        window.Close();
    });

    private const string Greet = "// Greets.\napplecat.setting(\"word\", { about: \"Word\", default: \"hello\" });";

    /// <summary>What an older one left, with a file, a setting and a password.</summary>
    private string Leave(TestApp t, string name)
    {
        var file = Path.Combine(Directory.CreateDirectory(Path.Combine(Data, "scripts", "data", name)).FullName, "store.json");
        File.WriteAllText(file, "{}");
        t.App.Settings.Extensions[name] = new() { Values = new() { ["word"] = "hi" } };
        t.App.Secrets.Keep($"script/{name}/key", "abc");
        return file;
    }

    [Fact]
    public void Removing_one_asks_about_its_data() => Run(async () =>
    {
        await using var t = App();
        Write("greet", Greet);
        Write("purr", Script("1.0.0", "one"));
        var file = Leave(t, "greet");
        var window = new ScriptsWindow(null!, t.App);
        ExtensionQuestion? asked = null;
        bool? answer = null;
        window.AsksRemoval = q =>
        {
            asked = q;
            return answer;
        };
        window.Work.Warns = p => Assert.Fail(p);
        Press(window, "Remove…");
        Assert.StartsWith("When you remove greet, 1 setting and 1 file (2 bytes) stay behind unless you delete that too", asked!.Text, StringComparison.Ordinal);
        Assert.True(File.Exists(t.App.Extensions.ScriptPath("greet")));
        Assert.Empty(t.Listener.Take());

        // Kept. What was said can be read until the user goes on.
        answer = false;
        Press(window, "Remove…");
        var said = Assert.Single(t.Listener.Take());
        Assert.StartsWith("! greet removed. Deleted with it: 1 password or key. Still there: 1 setting and 1 file", said, StringComparison.Ordinal);
        Assert.True(File.Exists(file));
        Assert.StartsWith(said[2..] + ".\n", DetailsOf(window), StringComparison.Ordinal);
        Assert.Equal(["purr 1.0.0, not loaded"], RowsOf(ScriptsIn(window)));
        ScriptsIn(window).SelectedIndex = -1;
        ScriptsIn(window).SelectedIndex = 0;
        Assert.DoesNotContain("greet removed", DetailsOf(window), StringComparison.Ordinal);

        // It is on the last tab then.
        window.ShowLeftovers();
        Assert.StartsWith("greet, script: 1 setting and 1 file (2 bytes), removed on ", Assert.Single(RowsOf(window.Leftovers.List)), StringComparison.Ordinal);

        // All of it at once.
        Write("greet", Greet);
        window.Close();
        window = new ScriptsWindow(null!, t.App) { AsksRemoval = _ => true };
        Press(window, "Remove…");
        Assert.StartsWith("! greet removed. Deleted with it: 1 setting and 1 file", Assert.Single(t.Listener.Take()), StringComparison.Ordinal);
        Assert.False(File.Exists(file));
        Assert.Empty(t.App.Extensions.LeftBehind().Left);
        window.Close();
    });

    [Fact]
    public void What_is_asked_before_removing_has_Cancel_for_Enter_and_Escape() => Run(async () =>
    {
        await using var t = App();
        Write("greet", Greet);
        Write("purr", Script("1.0.0", "one"));
        Leave(t, "greet");
        var window = new RemoveExtensionWindow(null, t.App.Extensions.AskRemoval("greet", isPlugin: false));
        Assert.Equal(["Remove, and _keep its data", "Remove, and _delete its data", "Cancel"], Parts<Button>(window).Select(b => (string)b.Content));
        Assert.True(ButtonOf(window, "Cancel") is { IsDefault: true, IsCancel: true });
        window.Close();
        window = new RemoveExtensionWindow(null, t.App.Extensions.AskRemoval("purr", isPlugin: false));
        Assert.Equal(["_Remove", "Cancel"], Parts<Button>(window).Select(b => (string)b.Content));
        window.Close();
    });

    [Fact]
    public void What_removed_ones_left_behind_is_listed_and_can_be_deleted() => Run(async () =>
    {
        await using var t = App();
        string[] files = [.. new[] { "a", "b", "c", "d" }.Select(n => Leave(t, n))];
        Write("here", Greet);
        Leave(t, "here");
        var window = new ScriptsWindow(null!, t.App);
        var page = window.Leftovers;
        List<string> asked = [];
        var says = false;
        page.Asks = q =>
        {
            asked.Add(q);
            return says;
        };
        page.Warns = p => Assert.Fail(p);
        window.ShowLeftovers();
        Assert.Equal(4, page.List.Items.Count);
        Assert.StartsWith("a, script: 1 setting, 1 file (2 bytes) and 1 password or key, last changed on ", RowsOf(page.List)[0], StringComparison.Ordinal);

        // One, after a question.
        page.List.SelectedIndex = 0;
        Press(page, "Delete…");
        Assert.Equal("Delete what a left behind: 1 setting, 1 file (2 bytes) and 1 password or key? This can't be undone.", Assert.Single(asked));
        Assert.True(File.Exists(files[0]));
        Assert.Empty(t.Listener.Take());
        says = true;
        Press(page, "Delete…");
        Assert.Equal(["! Deleted what a left behind"], t.Listener.Take());
        Assert.False(File.Exists(files[0]));
        Assert.Equal(3, page.List.Items.Count);

        // Several. One can't be deleted, and that is told.
        page.List.SelectAll();
        page.List.SelectedItems.Remove(page.List.Items[2]);
        List<string> warned = [];
        page.Warns = warned.Add;
        using (File.Open(files[2], FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Press(page, "Delete…");
        }

        Assert.StartsWith("Delete what these 2 left behind? This can't be undone.\n\nb: 1 setting", asked[^1], StringComparison.Ordinal);
        Assert.Contains(files[2], Assert.Single(warned), StringComparison.Ordinal);
        Assert.Empty(t.Listener.Take());
        Assert.False(File.Exists(files[1]));
        Assert.Equal(["c", "d"], RowsOf(page.List).Select(r => r.Split(',')[0]));

        // All, and then nothing is there to delete.
        Press(page, "Delete everything…");
        Assert.Equal(["! Deleted what 2 scripts and plugins left behind"], t.Listener.Take());
        Assert.Empty(page.List.Items);
        Assert.StartsWith("Nothing is left behind", page.State, StringComparison.Ordinal);
        Assert.Contains("Nothing is left behind", System.Windows.Automation.AutomationProperties.GetName(page.List), StringComparison.Ordinal);
        Assert.False(ButtonOf(page, "Delete…").IsEnabled);
        Assert.False(ButtonOf(page, "Delete everything…").IsEnabled);

        // Nothing of the one that is here was touched.
        Assert.Contains("here", t.App.Settings.Extensions.Keys);
        Assert.Contains("script/here/key", t.Secrets.Names);
        window.Close();
    });

    [Fact]
    public void What_is_left_says_when_passwords_are_not_counted() => Run(async () =>
    {
        await using var t = new TestApp(folder: Data, web: _site, secrets: new Locked());
        t.App.Settings.Extensions["greet"] = new() { Values = { ["loud"] = "on" } };
        var window = new ScriptsWindow(null!, t.App);
        window.ShowLeftovers();
        Assert.Single(window.Leftovers.List.Items);
        Assert.EndsWith(" Their passwords and keys aren't counted here, because saved passwords can't be read now: the store is locked.", window.Leftovers.State, StringComparison.Ordinal);
        window.Close();
    });

    private sealed class Locked : ISecretStore
    {
        public IReadOnlyCollection<string> Names => [];

        public string? Problem => "the store is locked";

        public string? Find(string name) => null;

        public void Keep(string name, string? value)
        {
        }
    }

    [Fact]
    public void A_package_that_is_nested_too_deeply_gets_a_sentence() => Run(async () =>
    {
        await using var t = App();
        var path = Path.Combine(_folder, "deep.applecat");
        using (var zip = System.IO.Compression.ZipFile.Open(path, System.IO.Compression.ZipArchiveMode.Create))
        {
            using (var about = new StreamWriter(zip.CreateEntry("package.json").Open()))
            {
                about.Write("""{ "kind": "script", "name": "deep" }""");
            }

            using var script = new StreamWriter(zip.CreateEntry("deep.js").Open());
            script.Write("const a = " + new string('(', 20_000) + "1" + new string(')', 20_000) + ";");
        }

        Assert.Equal("deep is nested too deeply to be read", InstallWindow.Read(null, t.App, path).Problem);
        Assert.NotNull(InstallWindow.Read(null, t.App, Path.Combine(_folder, "missing.applecat")).Problem);
        var (window, problem) = InstallWindow.Read(null, t.App, Packed("purr", Script("1.0.0", "one")));
        Assert.Null(problem);
        Assert.Contains("Uses: nothing that AppleCat can see", Parts<TextBox>(window!).First().Text, StringComparison.Ordinal);
        window!.Close();
    });
}
