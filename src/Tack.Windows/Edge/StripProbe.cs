using System.Diagnostics;
using Tack.Core.Diagnostics;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Tack.Windows.Edge;

/// <summary>DEBUG: what a strip window really is, against what it should be.</summary>
internal static unsafe class StripProbe
{
    [Conditional("DEBUG")]
    public static void Write(string why, HWND strip)
    {
        RECT rect;
        var hasRect = PInvoke.GetWindowRect(strip, &rect);
        var ex = (WINDOW_EX_STYLE)PInvoke.GetWindowLongPtr(strip, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);
        var centre = new System.Drawing.Point((rect.left + rect.right) / 2, rect.top);
        var at = PInvoke.GetAncestor(PInvoke.WindowFromPhysicalPoint(centre), GET_ANCESTOR_FLAGS.GA_ROOT);
        DevTrace.Write($"strip probe ({why}): 0x{(nint)strip.Value:x} window {PInvoke.IsWindow(strip)} "
            + $"rect {(hasRect ? $"{rect.left},{rect.top}-{rect.right},{rect.bottom}" : "none")} "
            + $"visible {PInvoke.IsWindowVisible(strip)} topmost {ex.HasFlag(WINDOW_EX_STYLE.WS_EX_TOPMOST)} "
            + $"transparent {ex.HasFlag(WINDOW_EX_STYLE.WS_EX_TRANSPARENT)} at centre 0x{(nint)at.Value:x}{(at == strip ? " (itself)" : "")}");
    }
}
