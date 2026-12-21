using Windows.Win32;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Tack.Windows.Input;

/// <summary>The double-click speed and drag distance the user has set in Windows, so the board's gestures feel like every other app's.</summary>
public static class MouseSettings
{
    /// <summary>The longest gap, in ms, between the presses of a double click.</summary>
    public static int DoubleClickMs() => (int)PInvoke.GetDoubleClickTime();

    /// <summary>
    /// How far a press moves, in logical px, before it is a drag: Windows' drag
    /// box at 96 DPI, its wider side, as the board measures in a straight line.
    /// Zero when Windows will not say.
    /// </summary>
    public static double DragPx() => Math.Max(
        PInvoke.GetSystemMetricsForDpi(SYSTEM_METRICS_INDEX.SM_CXDRAG, 96),
        PInvoke.GetSystemMetricsForDpi(SYSTEM_METRICS_INDEX.SM_CYDRAG, 96));
}
