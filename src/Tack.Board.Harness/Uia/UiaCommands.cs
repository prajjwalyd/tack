using System.Globalization;
using System.Runtime.InteropServices.Marshalling;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Accessibility;

namespace Tack.Board.Harness.Uia;

/// <summary>
/// What <c>--uia PID COMMAND</c> does to another process's windows, as a
/// screen reader would, each line logged:
/// <list type="bullet">
/// <item><c>tree</c>: every visible window's raw tree, with the properties the board sets.</item>
/// <item><c>focus</c>: the element with the keyboard.</item>
/// <item><c>point X Y</c>: the element at a point on the screen, physical px.</item>
/// <item><c>select N</c>: selects the board's Nth item (0 first) through its SelectionItem pattern.</item>
/// <item><c>invoke NAME [N]</c>: presses the button named NAME (of the Nth item, if given).</item>
/// <item><c>listen SECONDS</c>: logs focus, selection, structure, property and notification events for that long.</item>
/// </list>
/// </summary>
static unsafe class UiaCommands
{
    /// <summary>
    /// Runs the command on a thread of its own, in the multithreaded apartment:
    /// the harness's main thread is single-threaded, and events for handlers
    /// made there would wait for a message loop that never runs.
    /// </summary>
    public static int Run(uint pid, string[] command)
    {
        var result = 1;
        var thread = new Thread(() => result = RunHere(pid, command));
        thread.SetApartmentState(ApartmentState.MTA);
        thread.Start();
        thread.Join();
        return result;
    }

    static int RunHere(uint pid, string[] command)
    {
        var automation = UiaClient.Create();
        var windows = UiaClient.Windows(pid);
        HarnessLog.Write($"uia: {string.Join(' ', command)} on {pid}: {windows.Count} windows");
        switch (command[0])
        {
            case "tree":
                foreach (var (window, name) in windows)
                {
                    HarnessLog.Write($"uia: window 0x{(nint)window.Value:x} {name}");
                    foreach (var line in UiaClient.Tree(automation, window))
                    {
                        HarnessLog.Write($"uia: {line}");
                    }
                }
                break;
            case "focus":
                HarnessLog.Write($"uia: focus {UiaClient.Describe(automation->GetFocusedElement())}");
                break;
            case "point":
                var at = new System.Drawing.Point(Number(command[1]), Number(command[2]));
                HarnessLog.Write($"uia: at {at.X},{at.Y}: {UiaClient.Describe(automation->ElementFromPoint(at))}");
                break;
            case "select":
                Act(Find(automation, windows, e => Is(e, "ListItem")), Number(command[1]), e =>
                    ((IUIAutomationSelectionItemPattern*)Element(e)->GetCurrentPattern(UIA_PATTERN_ID.UIA_SelectionItemPatternId))->Select());
                break;
            case "invoke":
                var item = command.Length > 2 ? Number(command[2]) : -1;
                var buttons = item < 0 ? Find(automation, windows, e => Is(e, "Button", command[1]))
                    : Find(automation, windows, e => Is(e, "ListItem")).Skip(item).Take(1)
                        .SelectMany(parent => Children(automation, parent).Where(e => Is(e, "Button", command[1]))).ToList();
                Act(buttons, 0, e => ((IUIAutomationInvokePattern*)Element(e)->GetCurrentPattern(UIA_PATTERN_ID.UIA_InvokePatternId))->Invoke());
                break;
            case "listen":
                Listen(automation, windows, Number(command[1]));
                break;
            default:
                HarnessLog.Write($"uia: not a command: {command[0]}");
                return 1;
        }
        return 0;
    }

    static void Listen(IUIAutomation5* automation, List<(HWND Window, string Class)> windows, int seconds)
    {
        var log = new EventLog();
        var events = (IUIAutomationEventHandler*)ComInterfaceMarshaller<IEventHandler>.ConvertToUnmanaged(log);
        var focus = (IUIAutomationFocusChangedEventHandler*)ComInterfaceMarshaller<IFocusHandler>.ConvertToUnmanaged(log);
        var properties = (IUIAutomationPropertyChangedEventHandler*)ComInterfaceMarshaller<IPropertyHandler>.ConvertToUnmanaged(log);
        var structure = (IUIAutomationStructureChangedEventHandler*)ComInterfaceMarshaller<IStructureHandler>.ConvertToUnmanaged(log);
        var notes = (IUIAutomationNotificationEventHandler*)ComInterfaceMarshaller<INotificationHandler>.ConvertToUnmanaged(log);
        var cache = automation->CreateCacheRequest();
        cache->AddProperty(UIA_PROPERTY_ID.UIA_NamePropertyId);
        cache->AddProperty(UIA_PROPERTY_ID.UIA_ControlTypePropertyId);
        automation->AddFocusChangedEventHandler(cache, focus);
        var watched = stackalloc UIA_PROPERTY_ID[]
        {
            UIA_PROPERTY_ID.UIA_NamePropertyId, UIA_PROPERTY_ID.UIA_SelectionItemIsSelectedPropertyId, UIA_PROPERTY_ID.UIA_FullDescriptionPropertyId,
        };
        foreach (var (window, _) in windows)
        {
            var root = automation->ElementFromHandle(window);
            automation->AddAutomationEventHandler(UIA_EVENT_ID.UIA_SelectionItem_ElementSelectedEventId, root, TreeScope.TreeScope_Subtree, cache, events);
            automation->AddPropertyChangedEventHandlerNativeArray(root, TreeScope.TreeScope_Subtree, cache, properties, watched, 3);
            automation->AddStructureChangedEventHandler(root, TreeScope.TreeScope_Subtree, cache, structure);
            automation->AddNotificationEventHandler(root, TreeScope.TreeScope_Subtree, cache, notes);
        }
        HarnessLog.Write($"uia: listening for {seconds} s");
        Thread.Sleep(TimeSpan.FromSeconds(seconds));
        automation->RemoveAllEventHandlers();
        HarnessLog.Write("uia: done listening");
    }

    static void Act(List<nint> found, int index, Action<nint> act)
    {
        if (index >= found.Count)
        {
            HarnessLog.Write($"uia: nothing at {index} ({found.Count} found)");
            return;
        }
        HarnessLog.Write($"uia: acting on {UiaClient.Describe(Element(found[index]))}");
        act(found[index]);
        HarnessLog.Write("uia: done");
    }

    static IUIAutomationElement* Element(nint pointer) => (IUIAutomationElement*)pointer;

    static List<nint> Find(IUIAutomation5* automation, List<(HWND Window, string Class)> windows, Func<nint, bool> match)
    {
        var found = new List<nint>();
        foreach (var (window, _) in windows)
        {
            Collect(automation->RawViewWalker, automation->ElementFromHandle(window), match, found);
        }
        return found;
    }

    static List<nint> Children(IUIAutomation5* automation, nint parent)
    {
        var found = new List<nint>();
        var walker = automation->RawViewWalker;
        for (var child = walker->GetFirstChildElement((IUIAutomationElement*)parent); child is not null; child = walker->GetNextSiblingElement(child))
        {
            found.Add((nint)child);
        }
        return found;
    }

    static void Collect(IUIAutomationTreeWalker* walker, IUIAutomationElement* element, Func<nint, bool> match, List<nint> found)
    {
        if (match((nint)element))
        {
            found.Add((nint)element);
        }
        for (var child = walker->GetFirstChildElement(element); child is not null; child = walker->GetNextSiblingElement(child))
        {
            Collect(walker, child, match, found);
        }
    }

    static bool Is(nint element, string type, string? name = null) =>
        UiaValues.ControlType((IUIAutomationElement*)element) == type
        && (name is null || UiaValues.Of((IUIAutomationElement*)element, UIA_PROPERTY_ID.UIA_NamePropertyId) == name);

    static int Number(string text) => int.Parse(text, CultureInfo.InvariantCulture);
}
