using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace TaskbarTidy.Native;

internal static class WindowCloser
{
    private const int GWL_EXSTYLE = -20;
    private const uint GW_OWNER = 4;
    private const uint WM_CLOSE = 0x0010;
    private const long WS_EX_TOOLWINDOW = 0x00000080L;
    private const long WS_EX_APPWINDOW = 0x00040000L;
    private const uint DWMWA_CLOAKED = 14;

    private static readonly HashSet<string> ExcludedClassNames = new(StringComparer.Ordinal)
    {
        "Shell_TrayWnd",
        "Shell_SecondaryTrayWnd",
        "Progman",
        "WorkerW",
        "DV2ControlHost",
        "MsgrIMEWindowClass",
        "SysShadow",
        "IME",
        "Windows.UI.Core.CoreWindow",
    };

    public static CloseWindowsResult CloseNormalApplicationWindows(nint ownWindowHandle)
    {
        var currentProcessId = Environment.ProcessId;
        var targets = EnumerateNormalApplicationWindows(ownWindowHandle, currentProcessId);

        var closedCount = 0;
        foreach (var target in targets)
        {
            if (PostMessage(target.Handle, WM_CLOSE, UIntPtr.Zero, IntPtr.Zero))
            {
                closedCount++;
            }
        }

        return new CloseWindowsResult(closedCount);
    }

    private static IReadOnlyList<WindowTarget> EnumerateNormalApplicationWindows(nint ownWindowHandle, int currentProcessId)
    {
        var targets = new List<WindowTarget>();

        EnumWindows((hwnd, _) =>
        {
            if (IsNormalApplicationWindow(hwnd, ownWindowHandle, currentProcessId, out var title))
            {
                targets.Add(new WindowTarget(hwnd, title));
            }

            return true;
        }, IntPtr.Zero);

        return targets;
    }

    private static bool IsNormalApplicationWindow(nint hwnd, nint ownWindowHandle, int currentProcessId, out string title)
    {
        title = string.Empty;

        if (hwnd == IntPtr.Zero || hwnd == ownWindowHandle)
        {
            return false;
        }

        GetWindowThreadProcessId(hwnd, out var processId);
        if (processId == currentProcessId)
        {
            return false;
        }

        if (!IsWindowVisible(hwnd) || IsCloaked(hwnd))
        {
            return false;
        }

        title = GetWindowTitle(hwnd);
        if (string.IsNullOrWhiteSpace(title))
        {
            return false;
        }

        var className = GetWindowClassName(hwnd);
        if (ExcludedClassNames.Contains(className))
        {
            return false;
        }

        var exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
        if ((exStyle & WS_EX_TOOLWINDOW) == WS_EX_TOOLWINDOW)
        {
            return false;
        }

        var owner = GetWindow(hwnd, GW_OWNER);
        var isAppWindow = (exStyle & WS_EX_APPWINDOW) == WS_EX_APPWINDOW;
        if (owner != IntPtr.Zero && !isAppWindow)
        {
            return false;
        }

        return true;
    }

    private static bool IsCloaked(nint hwnd)
    {
        var result = DwmGetWindowAttribute(hwnd, DWMWA_CLOAKED, out var cloaked, Marshal.SizeOf<int>());
        return result == 0 && cloaked != 0;
    }

    private static long GetWindowLong(nint hwnd, int index)
    {
        return IntPtr.Size == 8
            ? GetWindowLongPtr64(hwnd, index).ToInt64()
            : GetWindowLong32(hwnd, index);
    }

    private static string GetWindowTitle(nint hwnd)
    {
        var length = GetWindowTextLength(hwnd);
        if (length <= 0)
        {
            return string.Empty;
        }

        var builder = new StringBuilder(length + 1);
        _ = GetWindowText(hwnd, builder, builder.Capacity);
        return builder.ToString();
    }

    private static string GetWindowClassName(nint hwnd)
    {
        var builder = new StringBuilder(256);
        _ = GetClassName(hwnd, builder, builder.Capacity);
        return builder.ToString();
    }

    private delegate bool EnumWindowsProc(nint hwnd, nint lParam);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, nint lParam);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(nint hWnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int GetWindowText(nint hWnd, StringBuilder lpString, int nMaxCount);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int GetWindowTextLength(nint hWnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int GetClassName(nint hWnd, StringBuilder lpClassName, int nMaxCount);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint GetWindowThreadProcessId(nint hWnd, out int lpdwProcessId);

    [DllImport("user32.dll", EntryPoint = "GetWindowLong")]
    private static extern int GetWindowLong32(nint hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtr")]
    private static extern nint GetWindowLongPtr64(nint hWnd, int nIndex);

    [DllImport("user32.dll")]
    private static extern nint GetWindow(nint hWnd, uint uCmd);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool PostMessage(nint hWnd, uint msg, UIntPtr wParam, IntPtr lParam);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(nint hwnd, uint dwAttribute, out int pvAttribute, int cbAttribute);

    private sealed record WindowTarget(nint Handle, string Title);
}

internal sealed record CloseWindowsResult(int ClosedCount);
