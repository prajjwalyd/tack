using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Com;
using Windows.Win32.UI.Accessibility;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Tack.Board.Harness.Uia;

/// <summary>
/// A small UI Automation client, as a screen reader or Inspect sees a window:
/// it reads another process's windows (the harness's board, or the XAML
/// board of a development Tack) and walks their raw tree. Development only;
/// it reads, and acts only when asked to (a select, a press).
/// </summary>
static unsafe class UiaClient
{
    static readonly Guid AutomationClass = new("e22ad333-b25f-460c-83d0-0581107395c9");

    /// <summary>UI Automation itself, on a multithreaded apartment so its events come on its own threads.</summary>
    public static IUIAutomation5* Create()
    {
        PInvoke.CoInitializeEx(null, COINIT.COINIT_MULTITHREADED);
        var clsid = AutomationClass;
        var iid = IUIAutomation5.IID_Guid;
        IUIAutomation5* automation;
        PInvoke.CoCreateInstance(&clsid, null, CLSCTX.CLSCTX_INPROC_SERVER, &iid, (void**)&automation).ThrowOnFailure();
        return automation;
    }

    /// <summary>The visible top-level windows of process <paramref name="pid"/> that no other window owns, with their class names.</summary>
    public static List<(HWND Window, string Class)> Windows(uint pid)
    {
        var found = new List<(HWND, string)>();
        var handle = GCHandle.Alloc((pid, found));
        try
        {
            PInvoke.EnumWindows(&Each, (LPARAM)GCHandle.ToIntPtr(handle));
        }
        finally
        {
            handle.Free();
        }
        return found;
    }

    /// <summary>The window's tree, one line per element, indented by depth.</summary>
    public static List<string> Tree(IUIAutomation5* automation, HWND window)
    {
        var lines = new List<string>();
        var walker = automation->RawViewWalker;
        var root = automation->ElementFromHandle(window);
        Walk(walker, root, 0, lines);
        return lines;
    }

    /// <summary>One element as a line: its type, name and the properties the board's tree sets.</summary>
    public static string Describe(IUIAutomationElement* e)
    {
        string P(UIA_PROPERTY_ID id) => UiaValues.Of(e, id);
        var patterns = new List<string>();
        foreach (var (id, name) in Patterns)
        {
            if (P(id) == "true")
            {
                patterns.Add(name);
            }
        }
        return $"{UiaValues.ControlType(e)} name='{P(UIA_PROPERTY_ID.UIA_NamePropertyId)}' class='{P(UIA_PROPERTY_ID.UIA_ClassNamePropertyId)}'"
            + $" aid='{P(UIA_PROPERTY_ID.UIA_AutomationIdPropertyId)}' desc='{P(UIA_PROPERTY_ID.UIA_FullDescriptionPropertyId)}'"
            + $" help='{P(UIA_PROPERTY_ID.UIA_HelpTextPropertyId)}' focusable={P(UIA_PROPERTY_ID.UIA_IsKeyboardFocusablePropertyId)}"
            + $" focus={P(UIA_PROPERTY_ID.UIA_HasKeyboardFocusPropertyId)} selected={P(UIA_PROPERTY_ID.UIA_SelectionItemIsSelectedPropertyId)}"
            + $" offscreen={P(UIA_PROPERTY_ID.UIA_IsOffscreenPropertyId)} orient={P(UIA_PROPERTY_ID.UIA_OrientationPropertyId)}"
            + $" pos={P(UIA_PROPERTY_ID.UIA_PositionInSetPropertyId)}/{P(UIA_PROPERTY_ID.UIA_SizeOfSetPropertyId)}"
            + $" ctl={P(UIA_PROPERTY_ID.UIA_IsControlElementPropertyId)} content={P(UIA_PROPERTY_ID.UIA_IsContentElementPropertyId)}"
            + $" rect={P(UIA_PROPERTY_ID.UIA_BoundingRectanglePropertyId)} fw='{P(UIA_PROPERTY_ID.UIA_FrameworkIdPropertyId)}' [{string.Join(",", patterns)}]";
    }

    static readonly (UIA_PROPERTY_ID Id, string Name)[] Patterns =
    [
        (UIA_PROPERTY_ID.UIA_IsSelectionPatternAvailablePropertyId, "Selection"),
        (UIA_PROPERTY_ID.UIA_IsSelectionItemPatternAvailablePropertyId, "SelectionItem"),
        (UIA_PROPERTY_ID.UIA_IsInvokePatternAvailablePropertyId, "Invoke"),
        (UIA_PROPERTY_ID.UIA_IsScrollItemPatternAvailablePropertyId, "ScrollItem"),
        (UIA_PROPERTY_ID.UIA_IsTextPatternAvailablePropertyId, "Text"),
    ];

    static void Walk(IUIAutomationTreeWalker* walker, IUIAutomationElement* element, int depth, List<string> lines)
    {
        lines.Add(new string(' ', 2 * depth) + Describe(element));
        if (depth > 12)
        {
            return;
        }
        var child = walker->GetFirstChildElement(element);
        while (child is not null)
        {
            Walk(walker, child, depth + 1, lines);
            var next = walker->GetNextSiblingElement(child);
            child->Release();
            child = next;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    static BOOL Each(HWND window, LPARAM data)
    {
        var (pid, found) = ((uint, List<(HWND, string)>))GCHandle.FromIntPtr(data.Value).Target!;
        uint owner;
        PInvoke.GetWindowThreadProcessId(window, &owner);
        // An owned window (the board's input window) is in its owner's tree already.
        var owned = !PInvoke.GetWindow(window, GET_WINDOW_CMD.GW_OWNER).IsNull;
        if (owner == pid && PInvoke.IsWindowVisible(window) && !owned)
        {
            var name = stackalloc char[128];
            var length = PInvoke.GetClassName(window, name, 128);
            found.Add((window, new string(name, 0, length)));
        }
        return true;
    }
}
