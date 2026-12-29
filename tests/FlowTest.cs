// Linked INSTEAD OF src/Native.cs. No system cursor can be replaced by this binary.
using System;
using System.Diagnostics;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using Dunk;

namespace Dunk
{
    internal static partial class Pointer
    {
        static int calls;
        static bool SetSystemCursor(IntPtr cursor, int id)
        {
            if (id != 32512 || cursor == IntPtr.Zero || !DestroyCursor(cursor)) return false;
            using (var signal = EventWaitHandle.OpenExisting(FlowTest.Key + (++calls == 1 ? "put" : "back")))
                signal.Set();
            return true;
        }
        internal static bool ReloadScheme() { throw new Exception("Unexpected recovery path"); }
    }

    internal sealed partial class Desktop
    {
        internal static int Uploads;
        internal static Desktop Current;
        static IntPtr simulatedHandle = Pointer.Arrow;
        static int simulatedFlags = 1, simulatedX, simulatedY;
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
        [StructLayout(LayoutKind.Sequential)]
        struct Bounds { public int Left, Top, Right, Bottom; }
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd, out Bounds rect);

        static bool GetCursorInfo(ref CursorInfo info)
        {
            info.handle = simulatedHandle;
            info.flags = simulatedFlags;
            info.x = -30000+simulatedX;
            info.y = -30000+simulatedY;
            Uploads++;
            return true;
        }
        internal static void CursorState(IntPtr handle,int flags)
        {
            simulatedHandle = handle;
            simulatedFlags = flags;
            Current.Refresh();
        }
        internal static bool Visible { get { return IsWindowVisible(Current.layer.Handle); } }
        internal static bool MoveTo(int x,int y,bool left)
        {
            simulatedX = x;
            simulatedY = y;
            Current.Refresh();
            Bounds bounds;
            if (!Visible || !GetWindowRect(Current.layer.Handle,out bounds)) return false;
            var anchor = Anchor(bounds.Right-bounds.Left,true);
            return Current.Running && Current.stride.FacingLeft == left &&
                bounds.Left + anchor.X == -30000+x && bounds.Top + anchor.Y == -30000+y;
        }
        static uint GetRawInputData(IntPtr input, uint command, out MouseInput data, ref uint size, uint header)
        {
            data = new MouseInput();
            if (input != (IntPtr)1 && input != (IntPtr)2) return uint.MaxValue;
            if (size != header + 24 || Marshal.OffsetOf(typeof(MouseInput),"buttonFlags").ToInt32() != header + 4)
                throw new Exception("Mouse data layout");
            data.buttonFlags = input == (IntPtr)1 ? (ushort)1 : (ushort)4;
            return size;
        }
        internal static bool Mouse(int which)
        {
            var obj = Current;
            bool handled = false;
            obj.OnInput(obj.source.Handle,255,IntPtr.Zero,(IntPtr)which,ref handled);
            return handled;
        }
    }
}

internal class FlowTest
{
    public static string Key { get { return Environment.GetEnvironmentVariable("DUNK_TEST_KEY"); } }
    static void Check(bool x,string note) { if (!x) throw new Exception(note); }
    [STAThread]
    static int Main(string[] args)
    {
        try
        {
            if (args.Length == 3 && args[0]=="--pointer")
                return Dunk.Pointer.Guard(int.Parse(args[1]),Guid.Parse(args[2]));
            if (args.Length > 0 && args[0]=="--vanish")
            {
                var guard = new GuardSession();
                guard.Start();
                Environment.Exit(0); // Deliberately skip disposal in this test-only parent.
            }
            Environment.SetEnvironmentVariable("DUNK_TEST_KEY",@"Local\DunkTest."+Guid.NewGuid().ToString("N"));
            new Application();
            using (var put = new EventWaitHandle(false,EventResetMode.AutoReset,Key+"put"))
            using (var back = new EventWaitHandle(false,EventResetMode.AutoReset,Key+"back"))
            using (var panel = new Dunk.Panel(true))
            {
                Check(!System.Windows.Forms.SystemInformation.VirtualScreen.IntersectsWith(
                    new System.Drawing.Rectangle(-30512,-30512,1024,1024)),"offscreen space");
                var hwnd = new WindowInteropHelper(panel.View).EnsureHandle();
                Check(!put.WaitOne(0),"startup changed cursor");
                panel.Toggle();
                Check(put.WaitOne(1000) && Desktop.Uploads>0 && panel.Find<TextBlock>("StateText").Text=="已启用","enable");
                Desktop.Current = (Desktop)typeof(Dunk.Panel).GetField("desktop",
                    System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(panel);
                var hand = Pointer.LoadCursor(IntPtr.Zero,(IntPtr)32649);
                var text = Pointer.LoadCursor(IntPtr.Zero,(IntPtr)32513);
                Check(hand != IntPtr.Zero && text != IntPtr.Zero,"standard cursor handles");
                foreach (var handle in new[] {Pointer.Arrow,hand,text,(IntPtr)0x7777,hand,Pointer.Arrow})
                {
                    Desktop.CursorState(handle,1);
                    Check(Desktop.Visible && !Desktop.Current.Running && !panel.Art.Playing,
                        "idle overlay disappeared on visible cursor "+handle);
                }
                foreach (var flags in new[] {0,2})
                {
                    Desktop.CursorState(hand,flags);
                    Check(!Desktop.Visible,"hidden or suppressed cursor "+flags);
                    Desktop.CursorState(text,1);
                    Check(Desktop.Visible && !Desktop.Current.Running,"stationary overlay recovery");
                }
                Check(Desktop.MoveTo(20,0,false),"right run on I-beam");
                Check(Desktop.MoveTo(-20,0,true),"left run on I-beam");
                Desktop.CursorState(hand,1);
                Check(Desktop.MoveTo(-20,24,true),"vertical motion keeps left direction on hand");
                Check(Desktop.MoveTo(15,24,false),"right turn on hand");
                Check(Desktop.MoveTo(15,-12,false),"vertical motion keeps right direction");
                Thread.Sleep(135);
                Desktop.Current.Refresh();
                Check(Desktop.Visible && !Desktop.Current.Running,"hand remains visible at rest");
                Check(!Desktop.Mouse(2) && !panel.Art.Playing && panel.Voices.Playing=="ask","right click");
                Check(!Desktop.Mouse(1) && panel.Art.Playing && panel.Voices.Playing=="cluck","left click not swallowed");
                Desktop.CursorState(text,1);
                Check(Desktop.Visible,"visible during dribble");
                Thread.Sleep(420);
                Desktop.Current.Refresh();
                Check(!panel.Art.Playing && Desktop.Visible,"I-beam after dribble");
                foreach (int size in new int[]{42,60,82})
                    foreach (int dpi in new int[]{96,120,144,192,240})
                    {
                        int side=(size*dpi+48)/96;
                        var offset=Desktop.Anchor(side,true);
                        Check(Math.Abs(offset.X-side*.81)<=.501 && Math.Abs(offset.Y-side*.965)<=.501,"ball hotspot");
                    }
                panel.Toggle();
                Check(back.WaitOne(1000) && panel.Find<TextBlock>("StateText").Text=="未启用","disable");
                panel.Toggle();
                Check(put.WaitOne(1000),"re-enable");
                panel.View.Close();
                Check(back.WaitOne(1000),"window close recovery");
                var start = new ProcessStartInfo(System.Windows.Forms.Application.ExecutablePath,"--vanish");
                start.UseShellExecute = false;
                start.CreateNoWindow = true;
                using (var parent=Process.Start(start))
                {
                    Check(put.WaitOne(5000) && parent.WaitForExit(5000) && parent.ExitCode==0,"test parent");
                    Check(back.WaitOne(3000),"orphan recovery");
                }
            }
            Console.WriteLine("Simulated cursor flow OK: visibility, facing, hotspot, clicks, disable, close, parent loss");
            return 0;
        }
        catch(Exception e) { Console.Error.WriteLine(e); return 1; }
    }
}
