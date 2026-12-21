using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace Tack.Board.Access;

/// <summary>
/// UI Automation's <c>IRawElementProviderFragmentRoot</c>: the top of a tree
/// served from one window, which finds the element at a point on the screen
/// and the one with the keyboard. In v-table order, HRESULTs returned.
/// </summary>
[GeneratedComInterface]
[Guid("620ce2a5-ab8f-40a9-86cb-de3c75599b58")]
internal partial interface IRawElementProviderFragmentRoot
{
    [PreserveSig]
    int ElementProviderFromPoint(double x, double y, out nint fragment);

    [PreserveSig]
    int GetFocus(out nint fragment);
}
