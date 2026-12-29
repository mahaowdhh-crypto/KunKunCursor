using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;

namespace Dunk
{
    // Only the short pointer is a Windows cursor. The animated part is a
    // separate click-through window, so the hotspot always trails by zero frames.
    internal static partial class Pointer
    {
        const int Normal = 32512;
        [StructLayout(LayoutKind.Sequential)]
        struct IconInfo { public int icon, x, y; public IntPtr mask, color; }

        [DllImport("user32.dll")] internal static extern IntPtr LoadCursor(IntPtr instance, IntPtr name);
        [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);
        [DllImport("user32.dll", SetLastError=true)] static extern IntPtr CreateIconIndirect(ref IconInfo info);
        [DllImport("user32.dll", SetLastError=true)] static extern IntPtr CopyIcon(IntPtr icon);
        [DllImport("user32.dll")] internal static extern bool DestroyCursor(IntPtr cursor);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);

        public static IntPtr Arrow { get { return LoadCursor(IntPtr.Zero, (IntPtr)Normal); } }

        public static IntPtr MakeTip()
        {
            int n = Math.Max(32, GetSystemMetrics(13));
            using (Bitmap pixels = new Bitmap(n, n, PixelFormat.Format32bppPArgb))
            using (Bitmap mask = new Bitmap(n, n, PixelFormat.Format1bppIndexed))
            using (Graphics g = Graphics.FromImage(pixels))
            using (Pen border = new Pen(Color.White, 2.3f))
            using (SolidBrush ink = new SolidBrush(Color.FromArgb(34, 28, 32)))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.ScaleTransform(n / 32f, n / 32f);
                border.LineJoin = LineJoin.Round;
                PointF[] tip = { new PointF(1,1), new PointF(15,7), new PointF(9,9), new PointF(7,15) };
                g.DrawPolygon(border, tip);
                g.FillPolygon(ink, tip);
                g.Flush();
                IconInfo info = new IconInfo();
                try
                {
                    info.mask = mask.GetHbitmap();
                    info.color = pixels.GetHbitmap(Color.FromArgb(0));
                    IntPtr h = CreateIconIndirect(ref info);
                    if (h == IntPtr.Zero) throw new Win32Exception();
                    return h;
                }
                finally
                {
                    if (info.color != IntPtr.Zero) DeleteObject(info.color);
                    if (info.mask != IntPtr.Zero) DeleteObject(info.mask);
                }
            }
        }

        // Runs in a second copy of the same exe. The child owns the complete
        // exchange, including the original handle. If the UI dies, its process
        // handle signals and the finally block still runs.
        public static int Guard(int pid, Guid key)
        {
            string name = GuardSession.Prefix(key);
            using (Process parent = Process.GetProcessById(pid))
            using (EventWaitHandle ready = EventWaitHandle.OpenExisting(name + "Ready"))
            using (EventWaitHandle stop = EventWaitHandle.OpenExisting(name + "Stop"))
            using (Mutex owner = new Mutex(false, @"Local\DunkPointerOwner.v1"))
            {
                try { if (!owner.WaitOne(2000)) return 2; } catch (AbandonedMutexException) {}
                try
                {
                    if (parent.HasExited || stop.WaitOne(0)) return 3;
                    IntPtr original = CopyIcon(Arrow);
                    if (original == IntPtr.Zero) return 4;
                    bool installed = false, restored = false;
                    try
                    {
                        // SetSystemCursor consumes a private cursor; never pass a shared handle.
                        IntPtr tip = MakeTip();
                        if (parent.HasExited || stop.WaitOne(0))
                        {
                            DestroyCursor(tip);
                            return 3;
                        }
                        if (!SetSystemCursor(tip, Normal)) return 5;
                        installed = true;
                        ready.Set();
                        while (!stop.WaitOne(200) && !parent.HasExited) {}
                    }
                    finally
                    {
                        if (!installed) DestroyCursor(original);
                        else
                        {
                            restored = SetSystemCursor(original, Normal);
                            if (!restored) restored = ReloadScheme();
                        }
                    }
                    return restored ? 0 : 6;
                }
                finally { owner.ReleaseMutex(); }
            }
        }

    }

    internal sealed class GuardSession : IDisposable
    {
        internal static string Prefix(Guid key) { return @"Local\Dunk-" + key.ToString("N"); }
        Process child;
        EventWaitHandle stop;
        bool running;
        internal bool Alive { get { return running && !child.HasExited; } }

        internal void Start()
        {
            Guid key = Guid.NewGuid();
            string name = Prefix(key);
            using (EventWaitHandle ready = new EventWaitHandle(false, EventResetMode.ManualReset, name + "Ready"))
            {
                stop = new EventWaitHandle(false, EventResetMode.ManualReset, name + "Stop");
                var start = new ProcessStartInfo(System.Windows.Forms.Application.ExecutablePath,
                    "--pointer " + Process.GetCurrentProcess().Id + " " + key.ToString("N"));
                start.UseShellExecute = false;
                start.CreateNoWindow = true;
                child = Process.Start(start);
                for (int i=0; i<100; i++)
                {
                    if (ready.WaitOne(40)) { running = true; return; }
                    if (child.HasExited) break;
                }
                Dispose();
                throw new InvalidOperationException("无法启用桌面光标。请确认只有一个程序在管理鼠标指针。");
            }
        }

        public void Dispose()
        {
            if (stop == null) return;
            try
            {
                stop.Set();
                if (child != null)
                {
                    bool finished = child.WaitForExit(2500);
                    if (!finished)
                    {
                        try { child.Kill(); child.WaitForExit(1000); }
                        catch (InvalidOperationException) {}
                        catch (Win32Exception) {}
                    }
                    bool needsRecovery = !finished || child.ExitCode == 6 ||
                        (running && child.ExitCode != 0) || child.ExitCode < 0;
                    if (needsRecovery && !Pointer.ReloadScheme())
                        throw new InvalidOperationException("恢复指针失败，请在 Windows 鼠标设置中重新应用原指针方案。");
                }
            }
            finally
            {
                if (child != null) child.Dispose();
                running = false;
                stop.Dispose();
                stop = null;
            }
        }
    }
}
