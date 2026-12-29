using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Threading;

namespace Dunk
{
    internal sealed partial class Desktop : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        internal struct CursorInfo
        {
            public int size, flags;
            public IntPtr handle;
            public int x, y;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct Device
        {
            public ushort page, usage;
            public uint flags;
            public IntPtr target;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct MouseInput
        {
            public uint kind, length;
            public IntPtr device, wParam;
            public ushort flags, alignment;
            public ushort buttonFlags, data;
            public uint rawButtons;
            public int x, y;
            public uint extra;
        }

        [DllImport("user32.dll", SetLastError=true)]
        static extern bool RegisterRawInputDevices(ref Device device, uint count, uint size);
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(System.Drawing.Point pt);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr handle, out uint pid);
        [DllImport("kernel32.dll")] static extern uint GetCurrentProcessId();
        [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(System.Drawing.Point pt, uint flags);
        [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr screen, int type, out uint dx, out uint dy);

        readonly HwndSource source;
        readonly Overlay layer;
        readonly GuardSession guard;
        readonly Animation animation;
        readonly Action<bool> click;
        readonly Stride stride = new Stride();
        internal bool Running { get { return animation.BuiltIn && stride.Moving; } }
        readonly Action<Exception> failure;
        readonly int inputBytes = Marshal.SizeOf(typeof(MouseInput));
        IntPtr monitor;
        int dpi = 96;
        bool listening, disposed, pending;
        public int Size = 60;

        public Desktop(HwndSource source, Animation animation, Action<bool> click, Action<Exception> failure)
        {
            this.source = source;
            this.animation = animation;
            this.click = click;
            this.failure = failure;
            layer = new Overlay();
            guard = new GuardSession();
        }

        public void Enable()
        {
            if (disposed) throw new ObjectDisposedException("Desktop");
            if (listening) return;
            try
            {
                source.AddHook(OnInput);
                if (!Listen(true)) throw new Win32Exception();
                listening = true;
                guard.Start();
                Refresh();
            }
            catch { Dispose(); throw; }
        }

        bool Listen(bool enable)
        {
            // Generic desktop / mouse only. Do not suppress legacy messages or capture input.
            Device device = new Device {page=1, usage=2, flags=enable ? 0x100u : 1u,
                target=enable ? source.Handle : IntPtr.Zero};
            return RegisterRawInputDevices(ref device, 1, (uint)Marshal.SizeOf(typeof(Device)));
        }

        IntPtr OnInput(IntPtr hwnd, int msg, IntPtr w, IntPtr l, ref bool handled)
        {
            if (msg == 0x02E0 || msg == 0x007E || msg == 0x001A) monitor = IntPtr.Zero;
            if (msg != 0x00FF || disposed || !listening) return IntPtr.Zero;
            uint bytes = (uint)inputBytes;
            MouseInput mouse;
            if (GetRawInputData(l, 0x10000003, out mouse, ref bytes, (uint)(8+2*IntPtr.Size)) != inputBytes ||
                mouse.kind != 0) return IntPtr.Zero;
            try
            {
                if ((mouse.buttonFlags & 5) != 0)
                {
                    CursorInfo state;
                    if (Read(out state) && !OnControlPanel(state))
                    {
                        if ((mouse.buttonFlags & 1) != 0) click(false);
                        if ((mouse.buttonFlags & 4) != 0) click(true);
                    }
                }
                if (!pending)
                {
                    pending = true;
                    source.Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(delegate {
                        pending = false;
                        if (!disposed) Refresh();
                    }));
                }
            }
            catch (Exception e) { failure(e); }
            // WPF/DefWindowProc still needs the original WM_INPUT for cleanup.
            return IntPtr.Zero;
        }

        static bool Read(out CursorInfo state)
        {
            state = new CursorInfo { size = Marshal.SizeOf(typeof(CursorInfo)) };
            return GetCursorInfo(ref state) && state.flags == 1 && state.handle != IntPtr.Zero;
        }

        bool OnControlPanel(CursorInfo state)
        {
            IntPtr hwnd = WindowFromPoint(new System.Drawing.Point(state.x,state.y));
            uint pid;
            return hwnd != layer.Handle && GetWindowThreadProcessId(hwnd,out pid) != 0 && pid == GetCurrentProcessId();
        }

        // The bottom of the compressed ball at impact is (162,193)
        // in the renderer's 200 x 200 coordinate system. Keep the actual
        // system hotspot where Windows put it; move only the artwork.
        internal static System.Drawing.Point Anchor(int side, bool builtIn)
        {
            if (!builtIn) return new System.Drawing.Point(side,side);
            return new System.Drawing.Point((side*162+100)/200,(side*193+100)/200);
        }

        public void Refresh()
        {
            if (disposed) return;
            try
            {
                if (!guard.Alive) throw new InvalidOperationException("指针保护进程已结束，已停止桌面模式。");
                CursorInfo state;
                // Visibility is independent of the cursor's shape and owner.
                // Only the click handlers filter out our own controls.
                if (!Read(out state))
                {
                    layer.Hide();
                    stride.Reset();
                    return;
                }
                IntPtr screen = MonitorFromPoint(new System.Drawing.Point(state.x,state.y),2);
                if (screen != monitor)
                {
                    monitor = screen;
                    uint dx,dy;
                    dpi = GetDpiForMonitor(screen,0,out dx,out dy)==0 ? (int)dx : 96;
                }
                int side = (Size*dpi+48)/96;
                var offset = Anchor(side,animation.BuiltIn);
                stride.Track(state.x,state.y);
                layer.ShowFrame(animation.ForMotion(stride),state.x-offset.X,state.y-offset.Y,side);
            }
            catch (Exception e) { failure(e); }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            try
            {
                if (listening) Listen(false);
                if (!source.IsDisposed) source.RemoveHook(OnInput);
            }
            finally
            {
                try { layer.Dispose(); }
                finally { guard.Dispose(); }
            }
        }
    }
}
