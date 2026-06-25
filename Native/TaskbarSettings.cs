using System.Runtime.InteropServices;

namespace TaskbarTidy.Native;

internal static class TaskbarSettings
{
    private const uint ABM_GETSTATE = 0x00000004;
    private const uint ABM_SETSTATE = 0x0000000A;
    private const int ABS_AUTOHIDE = 0x00000001;

    public static bool GetAutoHide()
    {
        var data = AppBarData.Create();
        var state = SHAppBarMessage(ABM_GETSTATE, ref data);
        return ((int)state & ABS_AUTOHIDE) == ABS_AUTOHIDE;
    }

    public static void SetAutoHide(bool enabled)
    {
        var data = AppBarData.Create();
        var currentState = (int)SHAppBarMessage(ABM_GETSTATE, ref data);
        var newState = enabled
            ? currentState | ABS_AUTOHIDE
            : currentState & ~ABS_AUTOHIDE;

        data = AppBarData.Create();
        data.LParam = new IntPtr(newState);
        SHAppBarMessage(ABM_SETSTATE, ref data);
    }

    [DllImport("shell32.dll", SetLastError = true)]
    private static extern UIntPtr SHAppBarMessage(uint dwMessage, ref AppBarData pData);

    [StructLayout(LayoutKind.Sequential)]
    private struct AppBarData
    {
        public int CbSize;
        public nint HWnd;
        public uint UCallbackMessage;
        public uint UEdge;
        public Rect Rc;
        public nint LParam;

        public static AppBarData Create()
        {
            return new AppBarData
            {
                CbSize = Marshal.SizeOf<AppBarData>(),
            };
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }
}
