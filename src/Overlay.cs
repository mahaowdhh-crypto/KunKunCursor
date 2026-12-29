using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Dunk
{
    // The host owns the UI thread, DPI conversion and the immutable source frames.
    internal sealed class Overlay : NativeWindow, IDisposable
    {
        private const int Popup = unchecked((int)0x80000000);
        private const int Layered = 0x80000, Transparent = 0x20, NoActivate = 0x08000000;
        private const int ToolWindow = 0x80, Topmost = 8;
        private const uint NoSize = 1, NoFocus = 0x10, Show = 0x40, NoOwnerZOrder = 0x200;
        private Bitmap lastFrame;
        private int lastSide, lastX, lastY;

        public Overlay()
        {
            CreateHandle(new CreateParams {
                Style = Popup,
                ExStyle = Layered | Transparent | NoActivate | ToolWindow | Topmost,
                Width = 1, Height = 1
            });
        }

        protected override void WndProc(ref Message m)
        {
            // The layered transparent style handles cross-process hit testing too.
            if (m.Msg == 0x84) { m.Result = new IntPtr(-1); return; } // HTTRANSPARENT
            if (m.Msg == 0x21) { m.Result = new IntPtr(3); return; }  // MA_NOACTIVATE
            base.WndProc(ref m);
        }

        public void ShowFrame(Bitmap frame, int x, int y, int side)
        {
            if (Handle == IntPtr.Zero) throw new ObjectDisposedException("Overlay");
            if (frame == null) throw new ArgumentNullException("frame");
            if (side <= 0 || side > 1024) throw new ArgumentOutOfRangeException("side");

            bool redraw = frame != lastFrame || side != lastSide;
            if (redraw) Upload(frame, new Point(x, y), side);
            // UpdateLayeredWindow retains both the pixels and the window position.
            // Ordinary mouse motion needs only a move, without a rescale or a blit.
            if (lastFrame == null || (!redraw && (x != lastX || y != lastY)))
            {
                uint flags = NoSize | NoFocus | NoOwnerZOrder;
                if (lastFrame == null) flags |= Show;
                if (!SetWindowPos(Handle, new IntPtr(-1), x, y, 0, 0, flags))
                    throw new Win32Exception();
            }
            lastFrame = frame;
            lastSide = side;
            lastX = x;
            lastY = y;
        }

        private void Upload(Bitmap frame, Point position, int side)
        {
            // Draw directly into a top-down premultiplied BGRA DIB. In particular,
            // GetHbitmap with an opaque background would flatten the alpha channel.
            var header = new BitmapHeader {
                Size = (uint)Marshal.SizeOf(typeof(BitmapHeader)),
                Width = side, Height = -side, Planes = 1, Bits = 32
            };
            IntPtr pixels;
            IntPtr dc = CreateCompatibleDC(IntPtr.Zero);
            if (dc == IntPtr.Zero) throw new Win32Exception();
            IntPtr dib = IntPtr.Zero, old = IntPtr.Zero;
            try
            {
                dib = CreateDIBSection(dc, ref header, 0, out pixels, IntPtr.Zero, 0);
                if (dib == IntPtr.Zero || pixels == IntPtr.Zero) throw new Win32Exception();
                using (var surface = new Bitmap(side, side, side * 4, PixelFormat.Format32bppPArgb, pixels))
                using (var g = Graphics.FromImage(surface))
                using (var edges = new ImageAttributes())
                {
                    g.CompositingMode = CompositingMode.SourceCopy;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    edges.SetWrapMode(WrapMode.TileFlipXY);
                    g.DrawImage(frame, new Rectangle(0, 0, side, side),
                                0, 0, frame.Width, frame.Height, GraphicsUnit.Pixel, edges);
                }
                old = SelectObject(dc, dib);
                if (old == IntPtr.Zero) throw new Win32Exception();
                Point origin = Point.Empty;
                Size size = new Size(side, side);
                var blend = new Blend { Opacity = 255, AlphaFormat = 1 };
                if (!UpdateLayeredWindow(Handle, IntPtr.Zero, ref position, ref size,
                                         dc, ref origin, 0, ref blend, 2))
                    throw new Win32Exception();
            }
            finally
            {
                if (old != IntPtr.Zero) SelectObject(dc, old);
                if (dib != IntPtr.Zero) DeleteObject(dib);
                DeleteDC(dc);
            }
        }

        public void Hide()
        {
            if (Handle != IntPtr.Zero && lastFrame != null) ShowWindow(Handle, 0);
            lastFrame = null;
        }

        public void Dispose()
        {
            if (Handle != IntPtr.Zero) DestroyHandle();
            lastFrame = null;
            GC.SuppressFinalize(this);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BitmapHeader
        {
            public uint Size;
            public int Width, Height;
            public ushort Planes, Bits;
            public uint Compression, SizeImage;
            public int XPelsPerMeter, YPelsPerMeter;
            public uint ColorsUsed, ColorsImportant;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Blend { public byte Operation, Flags, Opacity, AlphaFormat; }

        [DllImport("gdi32.dll", SetLastError = true)]
        private static extern IntPtr CreateCompatibleDC(IntPtr target);
        [DllImport("gdi32.dll", SetLastError = true)]
        private static extern IntPtr CreateDIBSection(IntPtr dc, ref BitmapHeader header, uint usage,
                                                     out IntPtr pixels, IntPtr section, uint offset);
        [DllImport("gdi32.dll", SetLastError = true)]
        private static extern IntPtr SelectObject(IntPtr dc, IntPtr bitmap);
        [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UpdateLayeredWindow(IntPtr window, IntPtr target, ref Point position,
            ref Size size, IntPtr dc, ref Point origin, uint key, ref Blend blend, uint flags);
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y,
                                                int width, int height, uint flags);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr window, int command);
    }
}
