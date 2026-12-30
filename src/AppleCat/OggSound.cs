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

using System.IO;
using Concentus;
using Concentus.Oggfile;
using NAudio.Wave;
using NVorbis;

namespace AppleCat;

/// <summary>Reads ogg files, with Vorbis or Opus in them. Windows does that only with an extension that not every PC has.</summary>
internal sealed class OggSound : ISampleProvider, IDisposable
{
    /// <summary>Opus always gives this, whatever it was made from.</summary>
    private const int OpusRate = 48000;

    private readonly Stream _file;
    private readonly VorbisReader? _vorbis;
    private readonly OpusOggReadStream? _opus;
    private short[] _packet = [];
    private int _taken;

    private OggSound(Stream file, bool isOpus)
    {
        _file = file;
        if (isOpus)
        {
            // It would look for a library of the system first, and load whatever has its name.
            OpusCodecFactory.AttemptToUseNativeLibrary = false;
            _opus = new OpusOggReadStream(OpusCodecFactory.CreateDecoder(OpusRate, 2), file);
            WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(OpusRate, 2);
        }
        else
        {
            _vorbis = new VorbisReader(file, closeOnDispose: false);
            WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(_vorbis.SampleRate, _vorbis.Channels);
        }
    }

    public WaveFormat WaveFormat { get; }

    /// <summary>Opens a file by what is in it, or gives null when it is another kind of file.</summary>
    public static OggSound? Open(string path)
    {
        var file = File.OpenRead(path);
        try
        {
            Span<byte> start = stackalloc byte[64];
            start = start[..file.ReadAtLeast(start, start.Length, throwOnEndOfStream: false)];
            file.Position = 0;
            if (start.StartsWith("OggS"u8))
            {
                return start.IndexOf("OpusHead"u8) >= 0 ? new(file, isOpus: true)
                    : start.IndexOf("\u0001vorbis"u8) >= 0 ? new(file, isOpus: false)
                    : throw new InvalidDataException("An ogg file needs Vorbis or Opus in it");
            }
        }
        catch
        {
            file.Dispose();
            throw;
        }

        file.Dispose();
        return null;
    }

    public int Read(Span<float> buffer)
    {
        if (_vorbis is not null)
        {
            // It wants whole moments, with a sample for each side.
            return _vorbis.ReadSamples(buffer[..(buffer.Length - (buffer.Length % WaveFormat.Channels))]);
        }

        var count = 0;
        while (count < buffer.Length)
        {
            if (_taken == _packet.Length)
            {
                if (!_opus!.HasNextPacket)
                {
                    break;
                }

                (_packet, _taken) = (_opus.DecodeNextPacket() ?? [], 0);
                continue;
            }

            buffer[count++] = _packet[_taken++] / 32768f;
        }

        return count;
    }

    public void Dispose()
    {
        _vorbis?.Dispose();
        _file.Dispose();
    }
}
