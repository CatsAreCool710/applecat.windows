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

using System.Collections.Concurrent;
using System.Diagnostics;
using AppleCat.Core;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace AppleCat;

/// <summary>
/// Plays sounds on a thread of its own, so that neither the window nor speech waits for them. They
/// can overlap. The sound card is let go when nothing has played for a while.
/// </summary>
internal sealed class SoundPlayer : IDisposable
{
    private static readonly WaveFormat Format = WaveFormat.CreateIeeeFloatWaveFormat(44100, 2);
    private static readonly TimeSpan Idle = TimeSpan.FromSeconds(10);

    /// <summary>The user's own file can be a whole song. This much of it is enough.</summary>
    private const int MostSeconds = 15;

    /// <summary>How long the last sounds may go on when AppleCat closes.</summary>
    private static readonly TimeSpan Ending = TimeSpan.FromSeconds(2);

    /// <summary>What the sound card still has to play after the mixer gave all.</summary>
    private const int Latency = 60;

    private readonly BlockingCollection<(string? Own, string Usual, float Volume)> _waiting = new(16);
    private readonly SoundCache _loaded = new();
    private readonly Thread _thread;
    private MixingSampleProvider? _mixer;
    private WasapiPlayer? _output;
    private string _device = "";

    public SoundPlayer()
    {
        _thread = new Thread(Work) { IsBackground = true, Name = "Sounds" };
        _thread.Start();
    }

    /// <summary>The file of AppleCat's own sound for something.</summary>
    public static string FileOf(SoundEvent sound) => Path.Combine(AppContext.BaseDirectory, "Sounds", Sounds.Of(sound).File + ".wav");

    /// <summary>Is told which sounds couldn't be played, and why.</summary>
    public Hearing? Hearing { get; init; }

    /// <summary>What plays the sounds, by its name, or empty for what Windows uses.</summary>
    public string Device { get; set; } = "";

    /// <summary>The names of what can play sounds now.</summary>
    public static IReadOnlyList<string> Devices()
    {
        try
        {
            using var all = new MMDeviceEnumerator();
            return [.. all.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active).Select(d => d.FriendlyName).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.CurrentCulture)];
        }
#pragma warning disable CA1031 // Without a sound service there are none, whatever it fails with.
        catch (Exception e)
#pragma warning restore CA1031
        {
            ErrorLog.Write(e);
            return [];
        }
    }

    /// <summary>The device that was chosen, or null when it isn't there now.</summary>
    private static MMDevice? Find(string name)
    {
        if (name.Length == 0)
        {
            return null;
        }

        using var all = new MMDeviceEnumerator();
        return all.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active).FirstOrDefault(d => d.FriendlyName.Equals(name, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Plays the user's file for something if there is one, and AppleCat's if not.</summary>
    public void Play(SoundEvent sound, IReadOnlyDictionary<SoundEvent, string> files, int volume) => Play(files.GetValueOrDefault(sound), FileOf(sound), volume);

    /// <summary>Plays a file of a script or plugin.</summary>
    public void Play(string path, int volume) => Play(null, path, volume);

    /// <summary>Ears hear steps of loudness, not of strength. Too many at once: the newest can go.</summary>
    private void Play(string? own, string usual, int volume)
    {
        if (!_waiting.TryAdd((own, usual, (float)Math.Pow(Math.Clamp(volume, 0, 100) / 100.0, 2))))
        {
            Hearing?.NotPlayed(NameOf(usual), "too many sounds wait for the sound card");
        }
    }

    private static string NameOf(string path) => Path.GetFileNameWithoutExtension(path);

    public void Dispose()
    {
        _waiting.CompleteAdding();
        if (_thread.Join(Ending + TimeSpan.FromSeconds(1)))
        {
            _waiting.Dispose();
        }
    }

    /// <summary>Reads a file into samples as the mixer wants them.</summary>
    internal static float[] Read(string path)
    {
        using var ogg = OggSound.Open(path);
        using WaveStream? reader = ogg is not null ? null : path.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) ? new WaveFileReader(path) : new MediaFoundationReader(path);
        var samples = ogg ?? reader!.ToSampleProvider();
        if (samples.WaveFormat.SampleRate != Format.SampleRate)
        {
            samples = new WdlResamplingSampleProvider(samples, Format.SampleRate);
        }

        if (samples.WaveFormat.Channels == 1)
        {
            samples = new MonoToStereoSampleProvider(samples);
        }
        else if (samples.WaveFormat.Channels != 2)
        {
            throw new InvalidDataException("Only mono and stereo sounds can be played");
        }

        var most = Format.SampleRate * Format.Channels * MostSeconds;
        var all = new List<float>();
        var buffer = new float[Format.SampleRate];
        while (all.Count < most && samples.Read(buffer.AsSpan()) is > 0 and var count)
        {
            all.AddRange(buffer.AsSpan(0, count));
        }

        return [.. all];
    }

    private void Work()
    {
        while (!_waiting.IsCompleted)
        {
            if (!_waiting.TryTake(out var next, _output is null ? Timeout.InfiniteTimeSpan : Idle))
            {
                if (_mixer?.MixerInputs.Any() != true)
                {
                    Release();
                }

                continue;
            }

            if ((Load(next.Own) ?? Load(next.Usual)) is not { } samples)
            {
                Hearing?.NotPlayed(NameOf(next.Usual), "its file is missing or can't be read");
                continue;
            }

            try
            {
                var wanted = Device;
                if (_output is null || _output.PlaybackState != PlaybackState.Playing || _device != wanted)
                {
                    Release();
                    _mixer = new MixingSampleProvider(Format) { ReadFully = true };
                    _device = wanted;
                    var builder = new WasapiPlayerBuilder().WithSharedMode().WithLatency(Latency);
                    _output = Find(wanted) is { } device ? builder.WithDevice(device).Build()
                        : builder.WithDefaultDeviceStreamRouting().BuildAsync().GetAwaiter().GetResult();
                    _output.Init(_mixer.ToWaveProvider());
                    _output.Play();
                }

                _mixer!.AddMixerInput((ISampleProvider)new Samples(samples, next.Volume));
            }
#pragma warning disable CA1031 // No sound card, one that was pulled out, or one that is taken: never a reason to end.
            catch (Exception e)
#pragma warning restore CA1031
            {
                ErrorLog.Write(e);
                Hearing?.NotPlayed(NameOf(next.Usual), $"{(Device.Length > 0 ? Device : "the sound card")} can't be used: {e.Message.ReplaceLineEndings(" ").TrimEnd('.', ' ')}");
                Release();
            }
        }

        // What was asked for last, such as the sound of disconnecting, is heard to its end.
        var since = Stopwatch.GetTimestamp();
        while (_output?.PlaybackState == PlaybackState.Playing && _mixer!.MixerInputs.Any() && Stopwatch.GetElapsedTime(since) < Ending)
        {
            Thread.Sleep(20);
        }

        if (_output is not null)
        {
            Thread.Sleep(2 * Latency);
        }

        Release();
    }

    /// <summary>The sound in a file, or null when there is none. A file that is locked now can be fine later.</summary>
    private float[]? Load(string? path)
    {
        try
        {
            if (!File.Exists(path))
            {
                return null;
            }

            return _loaded.Load(path, File.GetLastWriteTimeUtc(path), Read);
        }
#pragma warning disable CA1031 // The user's file can be anything at all.
        catch (Exception e)
#pragma warning restore CA1031
        {
            ErrorLog.Write(e);
            return null;
        }
    }

    private void Release()
    {
        try
        {
            _output?.Dispose();
        }
#pragma warning disable CA1031 // As above.
        catch (Exception e)
#pragma warning restore CA1031
        {
            ErrorLog.Write(e);
        }

        _output = null;
        _mixer = null;
    }

    /// <summary>One sound on its way through the mixer.</summary>
    private sealed class Samples(float[] samples, float volume) : ISampleProvider
    {
        private int _at;

        public WaveFormat WaveFormat => Format;

        public int Read(Span<float> buffer)
        {
            var count = Math.Min(buffer.Length, samples.Length - _at);
            for (var i = 0; i < count; i++)
            {
                buffer[i] = samples[_at + i] * volume;
            }

            _at += count;
            return count;
        }
    }
}

internal sealed class SoundCache
{
    private const int MostBytes = 50_000_000;
    private readonly Dictionary<string, (DateTime Written, float[] Samples, long Last)> _loaded = new(StringComparer.OrdinalIgnoreCase);
    private long _times;

    public long Bytes { get; private set; }

    public float[] Load(string path, DateTime written, Func<string, float[]> read)
    {
        if (_loaded.TryGetValue(path, out var known))
        {
            if (known.Written == written)
            {
                _loaded[path] = (written, known.Samples, ++_times);
                return known.Samples;
            }

            Forget(path);
        }

        var samples = read(path);
        var size = samples.LongLength * sizeof(float);
        while (Bytes + size > MostBytes && _loaded.Count > 0)
        {
            Forget(_loaded.MinBy(pair => pair.Value.Last).Key);
        }

        if (size is > 0 and <= MostBytes)
        {
            _loaded[path] = (written, samples, ++_times);
            Bytes += size;
        }

        return samples;
    }

    private void Forget(string path)
    {
        Bytes -= _loaded[path].Samples.LongLength * sizeof(float);
        _loaded.Remove(path);
    }
}
