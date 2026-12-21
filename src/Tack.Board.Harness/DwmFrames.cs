using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Dwm;

namespace Tack.Board.Harness;

/// <summary>
/// How many frames the desktop composed, and how many refreshes the screen
/// made, by each filmed frame: while something moves, a refresh with no new
/// frame is a frame the motion dropped.
/// </summary>
sealed unsafe class DwmFrames
{
    readonly List<(ulong Frames, ulong Refreshes)> _marks = [];

    /// <summary>Notes the counts as the next frame is grabbed.</summary>
    public void Mark()
    {
        var info = new DWM_TIMING_INFO { cbSize = (uint)sizeof(DWM_TIMING_INFO) };
        _marks.Add(PInvoke.DwmGetCompositionTimingInfo(HWND.Null, &info).Succeeded ? (info.cFrame, info.cRefresh) : (0, 0));
    }

    /// <summary>Frames composed and refreshes made since the frame before <paramref name="frame"/>, as "+frames/+refreshes".</summary>
    public string Since(int frame) => frame < 1 || frame >= _marks.Count
        ? "-"
        : $"+{_marks[frame].Frames - _marks[frame - 1].Frames}/+{_marks[frame].Refreshes - _marks[frame - 1].Refreshes}";
}
