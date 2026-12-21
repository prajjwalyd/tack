using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Variant;
using Windows.Win32.UI.Accessibility;
using Simple = Windows.Win32.UI.Accessibility.IRawElementProviderSimple;

namespace Tack.Board.Access;

/// <summary>
/// The top of the board's tree: its input window, which Windows itself
/// describes (a pane named for the window's title, "Tack", where it is on
/// the screen), with the list, the status line and the tip under it. It
/// finds the element at a point and the one with the keyboard. Nothing
/// thrown here reaches UI Automation.
/// </summary>
[System.Runtime.InteropServices.Marshalling.GeneratedComClass]
internal sealed unsafe partial class AccessRoot(BoardAccess access, nint window)
    : IRawElementProviderSimple, IRawElementProviderFragment, IRawElementProviderFragmentRoot
{
    /// <summary>
    /// Served from the board's process, called as COM's rules have it: on the
    /// board's own thread, which made it.
    /// </summary>
    public const int Options = (int)(ProviderOptions.ProviderOptions_ServerSideProvider | ProviderOptions.ProviderOptions_UseComThreading);

    public int GetProviderOptions(out int options)
    {
        options = Options;
        return Hr.Ok;
    }

    public int GetPatternProvider(int patternId, out nint provider)
    {
        provider = 0;
        return Hr.Ok;
    }

    /// <summary>The window's own properties come from Windows (<see cref="GetHostRawElementProvider"/>).</summary>
    public int GetPropertyValue(int propertyId, nint value)
    {
        *(VARIANT*)value = default;
        return Hr.Ok;
    }

    public int GetHostRawElementProvider(out nint host)
    {
        Simple* provider = null;
        var hr = PInvoke.UiaHostProviderFromHwnd((HWND)window, &provider);
        host = (nint)provider;
        return hr.Value;
    }

    public int Navigate(int direction, out nint fragment)
    {
        nint found = 0;
        var hr = Hr.Call(() =>
        {
            var tree = access.Tree;
            found = (NavigateDirection)direction switch
            {
                NavigateDirection.NavigateDirection_FirstChild => access.Fragment(tree.FirstChild(null)?.Key),
                NavigateDirection.NavigateDirection_LastChild => access.Fragment(tree.LastChild(null)?.Key),
                // Its parent and siblings are the window's, which Windows knows.
                _ => 0,
            };
        });
        fragment = found;
        return hr;
    }

    /// <summary>None of its own: the window's is Windows'.</summary>
    public int GetRuntimeId(out nint ids)
    {
        ids = 0;
        return Hr.Ok;
    }

    /// <summary>Empty: Windows takes the window's own.</summary>
    public int GetBoundingRectangle(out UiaBounds rect)
    {
        rect = default;
        return Hr.Ok;
    }

    public int GetEmbeddedFragmentRoots(out nint roots)
    {
        roots = 0;
        return Hr.Ok;
    }

    public int SetFocus() => Hr.Ok;

    public int GetFragmentRoot(out nint root)
    {
        root = access.RootFragment();
        return Hr.Ok;
    }

    public int ElementProviderFromPoint(double x, double y, out nint fragment)
    {
        nint found = 0;
        var hr = Hr.Call(() => found = access.Fragment(access.Scene.KeyAt((int)Math.Floor(x), (int)Math.Floor(y))));
        fragment = found;
        return hr;
    }

    public int GetFocus(out nint fragment)
    {
        nint found = 0;
        var hr = Hr.Call(() => found = access.Fragment(access.Scene.FocusKey));
        fragment = found;
        return hr;
    }
}
