using System.Runtime.InteropServices.Marshalling;
using Tack.Core.Pinboard.Access;
using Windows.Win32.System.Variant;
using Windows.Win32.UI.Accessibility;

namespace Tack.Board.Access;

/// <summary>
/// One element of the board's tree as UI Automation calls it: the list, a
/// print, a button, the status line or the tip, named by its key. Every call
/// looks the element up in the tree as it is now, so one that has gone
/// answers "not available" (a print unpinned, its visuals let go, the tip
/// closed). The patterns it answers to are <see cref="AccessProperties.Has"/>'s.
/// Nothing thrown here reaches UI Automation.
/// </summary>
[GeneratedComClass]
internal sealed unsafe partial class AccessElement(BoardAccess access, string key)
    : IRawElementProviderSimple, IRawElementProviderFragment, ISelectionProvider, ISelectionItemProvider, IInvokeProvider, IScrollItemProvider
{
    public string Key { get; } = key;

    /// <summary>The element as the tree has it now; null once it has gone.</summary>
    AccessNode? Node => access.Tree.Find(Key);

    public int GetProviderOptions(out int options)
    {
        options = AccessRoot.Options;
        return Hr.Ok;
    }

    public int GetPatternProvider(int patternId, out nint provider)
    {
        nint found = 0;
        var hr = Hr.Call(() =>
        {
            if (Node is { } node && AccessProperties.Has(node, (UIA_PATTERN_ID)patternId))
            {
                // Any of its interfaces is an IUnknown; UI Automation asks it for the pattern's.
                found = (nint)ComInterfaceMarshaller<IRawElementProviderSimple>.ConvertToUnmanaged(this);
            }
        });
        provider = found;
        return hr;
    }

    public int GetPropertyValue(int propertyId, nint value)
    {
        *(VARIANT*)value = default;
        return Hr.Call(() =>
        {
            if (Node is { } node)
            {
                *(VARIANT*)value = AccessProperties.Of(node, (UIA_PROPERTY_ID)propertyId, access.Scene);
            }
        });
    }

    public int GetHostRawElementProvider(out nint host)
    {
        host = 0;
        return Hr.Ok;
    }

    public int Navigate(int direction, out nint fragment)
    {
        nint found = 0;
        var hr = Hr.Call(() =>
        {
            var tree = access.Tree;
            found = (NavigateDirection)direction switch
            {
                NavigateDirection.NavigateDirection_Parent => tree.Parent(Key) is { } parent ? access.Fragment(parent.Key) : access.RootFragment(),
                NavigateDirection.NavigateDirection_NextSibling => access.Fragment(tree.Next(Key)?.Key),
                NavigateDirection.NavigateDirection_PreviousSibling => access.Fragment(tree.Previous(Key)?.Key),
                NavigateDirection.NavigateDirection_FirstChild => access.Fragment(tree.FirstChild(Key)?.Key),
                NavigateDirection.NavigateDirection_LastChild => access.Fragment(tree.LastChild(Key)?.Key),
                _ => 0,
            };
        });
        fragment = found;
        return hr;
    }

    public int GetRuntimeId(out nint ids)
    {
        ids = SafeArrays.Ints(access.RuntimeId(Key));
        return Hr.Ok;
    }

    public int GetBoundingRectangle(out UiaBounds rect)
    {
        var bounds = default(UiaBounds);
        var hr = Hr.Call(() =>
        {
            if (Node is { } node && access.Scene.Bounds(node) is { } r)
            {
                bounds = new UiaBounds { Left = r.X, Top = r.Y, Width = r.W, Height = r.H };
            }
        });
        rect = bounds;
        return hr;
    }

    public int GetEmbeddedFragmentRoots(out nint roots)
    {
        roots = 0;
        return Hr.Ok;
    }

    public int SetFocus() => Act(access.Actions.Focus);

    public int GetFragmentRoot(out nint root)
    {
        root = access.RootFragment();
        return Hr.Ok;
    }

    public int GetSelection(out nint selected)
    {
        selected = 0;
        nint array = 0;
        var hr = Hr.Call(() => array = access.Selection());
        selected = array;
        return hr;
    }

    public int GetCanSelectMultiple(out int can)
    {
        can = 0;
        return Hr.Ok;
    }

    public int GetIsSelectionRequired(out int required)
    {
        required = 0;
        return Hr.Ok;
    }

    public int Select() => Act(access.Actions.Select);

    public int AddToSelection() => Act(access.Actions.Select);

    /// <summary>The focus always rests on a print: it can move, never be taken away.</summary>
    public int RemoveFromSelection() => Hr.Ok;

    public int GetIsSelected(out int selected)
    {
        selected = access.Scene.SelectedKey == Key ? 1 : 0;
        return Hr.Ok;
    }

    public int GetSelectionContainer(out nint container)
    {
        container = access.Simple(BoardTree.BoardKey);
        return Hr.Ok;
    }

    public int Invoke() => Act(access.Actions.Invoke);

    public int ScrollIntoView() => Act(access.Scene.Show);

    /// <summary>Does <paramref name="act"/> to the element if it is still there.</summary>
    int Act(Action<AccessNode> act)
    {
        if (Node is not { } node)
        {
            return Hr.NotAvailable;
        }
        return Hr.Call(() => act(node));
    }
}
