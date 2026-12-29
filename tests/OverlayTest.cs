using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Dunk;

internal static class OverlayTest
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, out Rect rect);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr window);
    [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr window, int index);
    [DllImport("user32.dll")] private static extern int GetGuiResources(IntPtr process, int kind);
    [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr w, IntPtr l);

    private static void Check(bool passed, string label)
    {
        if (!passed) throw new Exception(label);
    }

    private static void Expect(IntPtr window, int x, int y, int side)
    {
        Rect r;
        Check(IsWindowVisible(window), "not shown");
        Check(GetWindowRect(window, out r) && r.Left == x && r.Top == y &&
              r.Right == x + side && r.Bottom == y + side, "wrong overlay position or size");
    }

    [STAThread]
    private static int Main()
    {
        try
        {
            const int x = -30000, y = -30000;
            Check(!SystemInformation.VirtualScreen.IntersectsWith(new Rectangle(x, y, 1024, 1024)),
                "No reserved offscreen area");
            using (var process = Process.GetCurrentProcess())
            using (var a = new Bitmap(192, 192, PixelFormat.Format32bppPArgb))
            using (var b = new Bitmap(192, 192))
            {
                using (var g = Graphics.FromImage(a)) g.FillEllipse(Brushes.Red, 20, 20, 150, 150);
                using (var g = Graphics.FromImage(b)) g.Clear(Color.FromArgb(120, 10, 220, 30));
                IntPtr window;
                var overlay = new Overlay();
                using (overlay)
                {
                    window = overlay.Handle;
                    Check(IsWindow(window) && !IsWindowVisible(window), "initial state");
                    overlay.ShowFrame(a, x, y, 70);
                    Expect(window, x, y, 70);
                    const int required = 0x080800A8;
                    Check((GetWindowLong(window, -20) & required) == required, "overlay styles");
                    Check(SendMessage(window, 0x84, IntPtr.Zero, IntPtr.Zero).ToInt32() == -1, "hit test");
                    Check(SendMessage(window, 0x21, IntPtr.Zero, IntPtr.Zero).ToInt32() == 3, "activation");
                    overlay.ShowFrame(a, x + 20, y + 40, 70);
                    Expect(window, x + 20, y + 40, 70);
                    overlay.ShowFrame(a, x, y, 260);
                    Expect(window, x, y, 260);
                    overlay.Hide();
                    overlay.Hide();
                    Check(!IsWindowVisible(window), "hide");
                    overlay.ShowFrame(a, x, y, 30);
                    Expect(window, x, y, 30);

                    int before = GetGuiResources(process.Handle, 0);
                    for (int i = 0; i < 300; i++)
                    {
                        int side = 30 + i % 87;
                        overlay.ShowFrame(i % 2 == 0 ? b : a, x + i, y, side);
                        Expect(window, x + i, y, side);
                    }
                    int after = GetGuiResources(process.Handle, 0);
                    Check(before > 0 && after <= before + 2, "GDI handle leak");
                    Console.WriteLine("GDI objects: {0} -> {1}", before, after);
                }
                Check(!IsWindow(window), "window not destroyed");
                overlay.Dispose();
                try { overlay.ShowFrame(a, x, y, 60); throw new Exception("use after dispose"); }
                catch (ObjectDisposedException) { }
            }
            Console.WriteLine("Overlay OK");
            return 0;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine(e);
            return 1;
        }
    }
}
