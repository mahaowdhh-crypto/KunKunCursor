using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Windows.Media.Imaging;
using PixelFormats = System.Windows.Media.PixelFormats;

namespace Dunk
{
    internal static class Resources
    {
        public static Stream Open(string name)
        {
            Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
            if (stream == null) throw new FileNotFoundException(name);
            return stream;
        }

        public static BitmapImage Image(string name)
        {
            using (var data = Open(name))
            {
                BitmapImage image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.StreamSource = data;
                image.EndInit();
                image.Freeze();
                return image;
            }
        }
    }

    // A full left/right stride. Movement starts the cycle, a short grace period
    // keeps slow mice and touchpads from resetting it between input packets.
    internal sealed class Stride
    {
        readonly Stopwatch clock = Stopwatch.StartNew();
        long last = -1000, start;
        int x, y, turnX;
        bool known, hasDirection;
        internal bool FacingLeft { get; private set; }
        internal bool Moving { get { return clock.ElapsedMilliseconds - last < 105; } }
        internal void Reset()
        {
            known = hasDirection = FacingLeft = false;
            last = -1000;
        }
        internal void Track(int px, int py)
        {
            if (!known)
            {
                known = true;
                turnX = x = px;
                y = py;
                return;
            }
            if (x == px && y == py) return;
            long now = clock.ElapsedMilliseconds;
            if (now-last >= 105) start = now;
            // During a stride ignore one-pixel horizontal jitter. Accumulate
            // slow motion so a series of single-pixel steps still turns.
            if (px != x && (!hasDirection || now-last >= 105 || Math.Abs(px-turnX) >= 2))
            {
                FacingLeft = px < x;
                hasDirection = true;
                turnX = px;
            }
            x = px;
            y = py;
            last = now;
        }
        internal int Frame { get { return (int)((clock.ElapsedMilliseconds-start)/20 % 24); } }
    }

    internal sealed class Animation : IDisposable
    {
        const int Side = 192;
        readonly Bitmap[] builtIn = new Bitmap[25];
        readonly Bitmap[] running = new Bitmap[24];
        readonly Bitmap[] runningLeft = new Bitmap[24];
        readonly Dictionary<Bitmap,BitmapSource> cache = new Dictionary<Bitmap,BitmapSource>();
        readonly Stopwatch watch = new Stopwatch();
        CustomArt custom;
        public bool BuiltIn { get { return custom == null; } }
        public int Duration { get { return BuiltIn ? 384 : custom.DurationMs; } }
        public bool Playing { get { return watch.IsRunning && watch.ElapsedMilliseconds < Duration; } }
        public Bitmap Frame { get { return At(Playing ? (int)watch.ElapsedMilliseconds : -1); } }

        public Animation()
        {
            LoadFrames("chick.png",builtIn);
            LoadFrames("run.png",running);
            // Cache both orientations once. The native pointer and its hotspot
            // never flip, and the dribble and custom images stay untouched.
            for (int i=0;i<running.Length;i++)
            {
                runningLeft[i] = (Bitmap)running[i].Clone();
                runningLeft[i].RotateFlip(RotateFlipType.RotateNoneFlipX);
            }
        }

        static void LoadFrames(string name,Bitmap[] frames)
        {
            using (Stream data = Resources.Open(name))
            using (Bitmap strip = new Bitmap(data))
                for (int i=0; i<frames.Length; i++)
                    frames[i] = strip.Clone(new Rectangle(0, Side*i, Side, Side), PixelFormat.Format32bppArgb);
        }

        internal Bitmap ForMotion(Stride stride)
        {
            return BuiltIn && !Playing && stride.Moving ? RunAt(stride.Frame,stride.FacingLeft) : Frame;
        }

        internal Bitmap RunAt(int index, bool left = false)
        {
            return (left ? runningLeft : running)[index % running.Length];
        }

        public Bitmap At(int ms)
        {
            if (!BuiltIn) return custom.FrameAt(ms);
            return builtIn[ms < 0 || ms >= Duration ? 0 : (ms+8)/16];
        }

        public BitmapSource Preview(Bitmap frame)
        {
            BitmapSource image;
            if (!cache.TryGetValue(frame, out image))
            {
                var data = frame.LockBits(new Rectangle(0,0,Side,Side), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
                try
                {
                    image = BitmapSource.Create(Side,Side,96,96,PixelFormats.Pbgra32,null,
                        data.Scan0,data.Stride*Side,data.Stride);
                    image.Freeze();
                    cache.Add(frame, image);
                }
                finally { frame.UnlockBits(data); }
            }
            return image;
        }

        public void Start()
        {
            watch.Restart();
        }
        public void Change(CustomArt replacement)
        {
            watch.Reset();
            if (custom != null) custom.Dispose();
            custom = replacement;
            cache.Clear();
        }
        public void Dispose()
        {
            Change(null);
            foreach (Bitmap frame in builtIn) frame.Dispose();
            foreach (Bitmap frame in running) frame.Dispose();
            foreach (Bitmap frame in runningLeft) frame.Dispose();
        }
    }
}
