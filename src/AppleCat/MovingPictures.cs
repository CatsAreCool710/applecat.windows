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

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using AppleCat.Core;

namespace AppleCat;

/// <summary>
/// Lets pictures with several frames move, where and as long as the settings allow it. While one is
/// still, or out of sight, it is an ordinary picture and costs nothing.
/// </summary>
internal static class MovingPictures
{
    private static readonly ConditionalWeakTable<byte[], StrongBox<Player?>> _known = [];

    /// <summary>Windows is set to show no animations. A test can say otherwise.</summary>
    internal static Func<bool> IsStill { get; set; } = () => !SystemParameters.ClientAreaAnimation;

    /// <summary>
    /// Makes a picture on screen move when it is time to. Gives null when it can't, or nothing may.
    /// </summary>
    /// <param name="element">What shows it.</param>
    /// <param name="still">What it shows while it doesn't move.</param>
    /// <param name="show">Shows another picture in it.</param>
    /// <param name="hasSwitch">A switch beside it decides, and not the time.</param>
    public static Viewer? Let(FrameworkElement element, ReadOnlyMemory<byte> file, ImageSource still, Action<ImageSource> show, bool hasSwitch = false) =>
        Theme.Preferences.Animations != Motion.Never && !IsStill() && MemoryMarshal.TryGetArray(file, out var held) && held is { Array: { } array, Offset: 0 } && held.Count == array.Length
            && _known.GetValue(array, a => new(MovingPicture.Read(a) is { } picture ? new Player(a, picture) : null)).Value is { } player
            ? new(element, player, still, show, hasSwitch) : null;

    /// <summary>What moves a file that was shown, for tests.</summary>
    internal static Player? PlayerOf(byte[] file) => _known.TryGetValue(file, out var its) ? its.Value : null;

    /// <summary>One place on screen that shows a picture.</summary>
    internal sealed class Viewer
    {
        private readonly FrameworkElement _element;
        private readonly Player _player;
        private readonly ImageSource _still;
        private readonly Action<ImageSource> _show;
        private readonly bool _hasSwitch;
        private Row? _row;
        private bool _isPointedAt;
        private TimeSpan _sinceSelected;

        public Viewer(FrameworkElement element, Player player, ImageSource still, Action<ImageSource> show, bool hasSwitch)
        {
            (_element, _player, _still, _show, _hasSwitch) = (element, player, still, show, hasSwitch);
            element.MouseEnter += (_, _) => PointAt(true);
            element.MouseLeave += (_, _) => PointAt(false);
            element.Loaded += (_, _) => Come();
            element.Unloaded += (_, _) => Go();
            element.IsVisibleChanged += (_, _) => Check();
            if (element.IsLoaded)
            {
                _isPointedAt = element.IsMouseOver;
                Come();
            }
        }

        /// <summary>It moves now.</summary>
        public bool IsMoving { get; private set; }

        /// <summary>The switch beside it is on.</summary>
        public bool IsSwitchedOn
        {
            get;
            set
            {
                field = value;
                Check();
            }
        }

        internal void Show(ImageSource source) => _show(source);

        internal void PointAt(bool isPointedAt)
        {
            _isPointedAt = isPointedAt;
            Check();
        }

        private void Come()
        {
            LeaveRow();
            DependencyObject? at = _element;
            while (at is not null and not Row)
            {
                // A picture between words isn't in the tree of what is drawn.
                at = VisualTreeHelper.GetParent(at) ?? LogicalTreeHelper.GetParent(at);
            }

            _row = at as Row;
            _row?.Selected += OnSelected;
            _row?.Unselected += OnSelected;
            Check();
        }

        private void Go()
        {
            LeaveRow();
            _isPointedAt = false;
            Check();
        }

        private void LeaveRow()
        {
            _row?.Selected -= OnSelected;
            _row?.Unselected -= OnSelected;
            _row = null;
        }

        private void OnSelected(object sender, RoutedEventArgs e)
        {
            _sinceSelected = default;
            Check();
        }

        /// <summary>Time has passed while it moved.</summary>
        internal void Pass(TimeSpan time)
        {
            _sinceSelected += _row?.IsSelected == true ? time : default;
            Check();
        }

        /// <summary>Starts or stops it, as things are now.</summary>
        internal void Check()
        {
            var choice = Theme.Preferences.Animations;
            var isWanted = _element is { IsVisible: true, IsLoaded: true } && !_player.IsBroken
                && (_hasSwitch ? MovingPicture.Moves(choice, IsStill(), IsSwitchedOn || (_isPointedAt && choice == Motion.Hover), false, MovingPicture.Longest)
                    : MovingPicture.Moves(choice, IsStill(), _isPointedAt, false, _player.Shown)
                        || MovingPicture.Moves(choice == Motion.Never ? choice : Motion.Hover, IsStill(), false, _row?.IsSelected == true, _sinceSelected));
            if (isWanted == IsMoving)
            {
                return;
            }

            IsMoving = isWanted;
            if (isWanted)
            {
                _player.Add(this);
                _show(_player.Picture ?? _still);
            }
            else
            {
                _player.Remove(this);
                _show(_still);
            }
        }
    }

    /// <summary>The frames of one file. Everything that shows it at the same time shows the same one.</summary>
    internal sealed class Player(byte[] file, MovingPicture picture)
    {
        private readonly List<Viewer> _viewers = [];
        private DispatcherTimer? _clock;
        private DispatcherTimer? _reading;
        private MovingCanvas? _canvas;

        /// <summary>What it looks like now. Only there while it moves.</summary>
        public WriteableBitmap? Picture { get; private set; }

        /// <summary>For how long it moved by itself. It doesn't begin again when its row is drawn again.</summary>
        public TimeSpan Shown { get; private set; }

        /// <summary>Windows couldn't read one of its frames.</summary>
        public bool IsBroken { get; private set; }

        internal void Add(Viewer viewer)
        {
            _viewers.Add(viewer);
            if (_clock is not null)
            {
                return;
            }

            _canvas = new(picture);
            _clock = new(DispatcherPriority.Background);
            _clock.Tick += (_, _) => Tick();
            _ = DrawAsync();
        }

        internal void Remove(Viewer viewer)
        {
            _viewers.Remove(viewer);
            if (_viewers.Count == 0)
            {
                _clock?.Stop();
                (_clock, _canvas, Picture) = (null, null, null);
            }
        }

        /// <summary>The time of one frame is over.</summary>
        internal void Tick()
        {
            if (_clock is not { } clock)
            {
                return;
            }

            Shown += clock.Interval;
            foreach (var viewer in _viewers.ToList())
            {
                viewer.Pass(clock.Interval);
            }

            _ = DrawAsync();
        }

        private TimeSpan Read(MovingCanvas canvas)
        {
            var number = canvas.Next;
            var frame = picture.Frames[number];
            using var stream = new MemoryStream(picture.FileOf(file, number));
            var read = BitmapDecoder.Create(stream, BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad).Frames[0];
            if ((read.PixelWidth, read.PixelHeight) != (frame.Width, frame.Height))
            {
                throw new FileFormatException();
            }

            var pixels = new byte[frame.Width * frame.Height * 4];
            new FormatConvertedBitmap(read, PixelFormats.Bgra32, null, 0).CopyPixels(pixels, frame.Width * 4, 0);
            return canvas.Draw(pixels);
        }

        private async Task DrawAsync()
        {
            if (_canvas is not { } canvas || _clock is not { } clock || _reading == clock)
            {
                return;
            }

            // One reader has the canvas until the next frame is ready. The last viewer can
            // go away and a new one arrive in the meantime, with another clock and canvas.
            clock.Stop();
            _reading = clock;
            try
            {
                var interval = await Task.Run(() => Read(canvas));
                if (_clock != clock)
                {
                    return;
                }

                clock.Interval = interval;
                var isFirst = Picture is null;
                Picture ??= new(picture.Width, picture.Height, 96, 96, PixelFormats.Bgra32, null);
                Put(Picture, canvas);
                if (isFirst)
                {
                    foreach (var viewer in _viewers)
                    {
                        viewer.Show(Picture);
                    }
                }

                clock.Start();
            }
            catch (Exception e) when (Pictures.IsUnreadable(e))
            {
                if (_clock == clock)
                {
                    IsBroken = true;
                    foreach (var viewer in _viewers.ToList())
                    {
                        viewer.Check();
                    }
                }
            }
            finally
            {
                if (_reading == clock)
                {
                    _reading = null;
                }
            }
        }

        private static unsafe void Put(WriteableBitmap shown, MovingCanvas canvas)
        {
            shown.Lock();
            try
            {
                canvas.Pixels.CopyTo(new Span<byte>((void*)shown.BackBuffer, canvas.Pixels.Length));
                shown.AddDirtyRect(new(0, 0, shown.PixelWidth, shown.PixelHeight));
            }
            finally
            {
                shown.Unlock();
            }
        }
    }
}
