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

using System.Windows;
using AppleCat.Core;
using AppleCat.Core.Extensions;

namespace AppleCat;

/// <summary>
/// Gets and updates scripts and plugins for the windows that have them: one thing at a time, with a question before
/// something of the user's is replaced, and so that it can be stopped until everything is here.
/// </summary>
internal sealed class ExtensionWork
{
    private readonly ChatApp _app;
    private Action? _stop;

    public ExtensionWork(Dialog window, ChatApp app)
    {
        _app = app;
        Asks = (name, why) => MessageBox.Show(window, $"{why}. Replace it?", name, MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes;
        Warns = problem => MessageBox.Show(window, problem, window.Title, MessageBoxButton.OK, MessageBoxImage.Warning);
        var open = new CancellationTokenSource();
        WhileOpen = open.Token;
        window.Closed += (_, _) =>
        {
            open.Cancel();
            open.Dispose();
        };
    }

    /// <summary>Asks whether to replace what the user made or changed. Tests answer by themselves.</summary>
    internal Func<string, string, bool> Asks { get; set; }

    /// <summary>Shows what went wrong.</summary>
    internal Action<string> Warns { get; set; }

    /// <summary>Ends with the window.</summary>
    public CancellationToken WhileOpen { get; }

    public bool IsBusy => _stop is not null;

    /// <summary>It began or ended.</summary>
    public event Action? Changed;

    /// <summary>Stops what is going on. What was installed before that stays.</summary>
    public void Stop() => _stop?.Invoke();

    /// <summary>
    /// Does one thing at a time, which gives what went wrong. With the window closed, that is only spoken, and so is that
    /// it was stopped, since that was what the user wanted.
    /// </summary>
    public async Task RunAsync(Func<CancellationToken, Task<string?>> work)
    {
        if (_stop is not null)
        {
            _app.Announcer.Answer("Still busy with the last one");
            return;
        }

        using var stop = new CancellationTokenSource();
        _stop = stop.Cancel;
        Changed?.Invoke();
        string? problem;
        try
        {
            problem = await work(stop.Token);
        }
        finally
        {
            _stop = null;
            Changed?.Invoke();
        }

        if (problem is not null)
        {
            if (stop.IsCancellationRequested || WhileOpen.IsCancellationRequested)
            {
                _app.Announcer.Answer(problem);
            }
            else
            {
                Warns(problem);
            }
        }
    }

    /// <summary>Installs one, or updates it. One that wasn't here is loaded.</summary>
    public Task GetAsync(CatalogItem item)
    {
        var name = item.Info.Name;
        var (here, isUpdate, why) = (_app.Catalog.VersionHere(item), _app.Catalog.IsUpdate(item), _app.Catalog.WhyAsk(item));
        if (!IsBusy && why is not null && !Asks(name, why))
        {
            _app.Announcer.Answer($"{name} stays as it is");
            return Task.CompletedTask;
        }

        return RunAsync(async stop =>
        {
            _app.Announcer.Answer(isUpdate ? $"Updating {name}" : $"Getting {name}");
            if (await _app.Catalog.InstallAsync(item, loads: here is null, replaces: why is not null, stop) is { } problem)
            {
                return problem;
            }

            _app.Announcer.Answer(isUpdate ? $"{name} updated to {item.Info.Version}" : Installed(_app, name));
            return null;
        });
    }

    public static string Installed(ChatApp app, string name) => app.Extensions.Find(name) is null ? $"{name} installed" : $"{name} installed and loaded";

    /// <summary>Everything newer that takes the place of nothing of the user's. The rest is named at the end.</summary>
    public Task UpdateAllAsync() => RunAsync(async stop =>
    {
        var (updates, own) = (_app.Catalog.Updates, _app.Catalog.UpdatesToAsk);
        List<string> problems = [];
        var done = 0;
        _app.Announcer.Answer("Updating");
        foreach (var item in updates)
        {
            if (await _app.Catalog.InstallAsync(item, loads: false, stop: stop) is not { } problem)
            {
                done++;
            }
            else if (stop.IsCancellationRequested)
            {
                return done == 0 ? problem : $"Canceled. {Wording.Count(done, "update", "updates")} installed before that";
            }
            else
            {
                problems.Add(problem);
            }
        }

        var stays = own.Count == 0 ? "" : $"{Phrases.Join(own.Select(i => i.Info.Name))} {(own.Count == 1 ? "stays as it is, because you made or changed it" : "stay as they are, because you made or changed them")}";
        _app.Announcer.Answer(Wording.Count(done, "update installed", "updates installed") + (stays.Length > 0 ? ". " + stays : ""));
        return problems.Count > 0 ? string.Join('\n', problems) : null;
    });
}
