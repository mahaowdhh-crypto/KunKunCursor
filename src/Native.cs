using System;
using System.Runtime.InteropServices;

namespace Dunk
{
    // Separated so the integration test can link a simulated desktop only.
    internal static partial class Pointer
    {
        [DllImport("user32.dll", SetLastError=true)] static extern bool SetSystemCursor(IntPtr cursor, int id);
        [DllImport("user32.dll", SetLastError=true)] static extern bool SystemParametersInfo(int action, int param, IntPtr data, int flags);
        internal static bool ReloadScheme() { return SystemParametersInfo(0x0057, 0, IntPtr.Zero, 0); }
    }

    internal sealed partial class Desktop
    {
        [DllImport("user32.dll")] static extern uint GetRawInputData(IntPtr input, uint command, out MouseInput data, ref uint size, uint header);
        [DllImport("user32.dll")] static extern bool GetCursorInfo(ref CursorInfo info);
    }
}
