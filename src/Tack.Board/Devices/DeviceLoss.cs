using System.Runtime.InteropServices;

namespace Tack.Board.Devices;

/// <summary>Which failures mean the GPU device is gone (removed, reset, or a driver update), so the board must be made again.</summary>
static class DeviceLoss
{
    const int Removed = unchecked((int)0x887A0005);
    const int Reset = unchecked((int)0x887A0007);
    const int RecreateTarget = unchecked((int)0x8899000C);

    public static bool Is(COMException e) => e.HResult is Removed or Reset or RecreateTarget;
}
