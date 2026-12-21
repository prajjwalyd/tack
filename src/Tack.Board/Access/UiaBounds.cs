using System.Runtime.InteropServices;

namespace Tack.Board.Access;

/// <summary>
/// UI Automation's <c>UiaRect</c>, declared here because the COM generator
/// cannot see CsWin32's: a box on the screen, physical px.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct UiaBounds
{
    public double Left;
    public double Top;
    public double Width;
    public double Height;
}
