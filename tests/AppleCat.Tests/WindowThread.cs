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

using System.Runtime.ExceptionServices;
using System.Windows;
using System.Windows.Threading;
using AppleCat.Core;
using AppleCat.Core.Tests;

namespace AppleCat.Tests;

[CollectionDefinition(nameof(WindowThread), DisableParallelization = true)]
public sealed class WindowGroup : ICollectionFixture<WindowThread>
{
}

/// <summary>WPF has one application, on one thread. No test shows it.</summary>
public sealed class WindowThread : IDisposable
{
    private readonly TaskCompletionSource<Dispatcher> _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly ManualResetEventSlim _over = new();

    public WindowThread() => OwnDesktop.Run(hasOwn =>
    {
        HasOwnDesktop = hasOwn;
        try
        {
            Start();
        }
        finally
        {
            _over.Set();
        }
    });

    internal bool HasOwnDesktop { get; private set; }

    private void Start()
    {
        try
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            _ = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            FieldText.NeverOverwrite();
        }
#pragma warning disable CA1031 // Report a startup failure to the waiting tests.
        catch (Exception e)
#pragma warning restore CA1031
        {
            _ready.SetException(e);
            return;
        }

        _ready.SetResult(Dispatcher.CurrentDispatcher);
        Dispatcher.Run();
    }

    public void Dispose()
    {
        if (_ready.Task.IsCompletedSuccessfully)
        {
            _ready.Task.Result.BeginInvokeShutdown(DispatcherPriority.Send);
        }

        Assert.True(_over.Wait(TimeSpan.FromSeconds(5)), "The thread of the windows didn't stop");
        _over.Dispose();
    }

    private readonly SortedDictionary<int, string> _dump = [];

    internal void Dump(string file, int part, string text)
    {
        _dump[part] = text;
        File.WriteAllText(file, string.Concat(_dump.Values));
    }

    private static readonly AsyncLocal<List<TestApp>?> Apps = new();

    internal static TestApp Make(NetworkConfig? config = null)
    {
        var made = new TestApp(config);
        Apps.Value!.Add(made);
        return made;
    }

    public Task Run(Action test) => Run(() =>
    {
        test();
        return Task.CompletedTask;
    });

    public Task Run(Func<Task> test) => OnThread(test).WaitAsync(TimeSpan.FromMinutes(2), TestContext.Current.CancellationToken);

    private async Task OnThread(Func<Task> test)
    {
        var dispatcher = await _ready.Task;
        await dispatcher.InvokeAsync(async () =>
        {
            List<Exception> failed = [];
            List<TestApp> opened = [];
            Apps.Value = opened;
            try
            {
                Theme.Use(new Preferences { Theme = ThemeChoice.Light });
                await test();
            }
#pragma warning disable CA1031 // Run all of the cleanup even when the check or another cleanup failed.
            catch (Exception e)
            {
                failed.Add(e);
            }

            foreach (var app in opened)
            {
                try
                {
                    await app.DisposeAsync();
                }
                catch (Exception e)
                {
                    failed.Add(e);
                }
            }
#pragma warning restore CA1031

            Apps.Value = null;
            if (failed.Count == 1)
            {
                ExceptionDispatchInfo.Throw(failed[0]);
            }

            if (failed.Count > 0)
            {
                throw new AggregateException(failed);
            }
        }).Task.Unwrap();
    }
}
