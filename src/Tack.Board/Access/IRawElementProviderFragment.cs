using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace Tack.Board.Access;

/// <summary>
/// UI Automation's <c>IRawElementProviderFragment</c>: an element of a tree
/// served from one window, which UI Automation walks through
/// <see cref="Navigate"/>. In v-table order, HRESULTs returned; the runtime
/// id and the embedded roots are SAFEARRAY pointers.
/// </summary>
[GeneratedComInterface]
[Guid("f7063da8-8359-439c-9297-bbc5299a7d87")]
internal partial interface IRawElementProviderFragment
{
    /// <param name="direction">A NavigateDirection: the COM generator cannot see CsWin32's types.</param>
    [PreserveSig]
    int Navigate(int direction, out nint fragment);

    [PreserveSig]
    int GetRuntimeId(out nint ids);

    [PreserveSig]
    int GetBoundingRectangle(out UiaBounds rect);

    [PreserveSig]
    int GetEmbeddedFragmentRoots(out nint roots);

    [PreserveSig]
    int SetFocus();

    [PreserveSig]
    int GetFragmentRoot(out nint root);
}
