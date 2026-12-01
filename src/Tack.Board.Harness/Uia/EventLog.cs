using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using Windows.Win32.UI.Accessibility;

namespace Tack.Board.Harness.Uia;

/// <summary>
/// Hears the UI Automation events a screen reader would and logs each with
/// the element it came from: focus moves, a selection, the tree changing,
/// a property changing, and notifications. Called on UI Automation's own
/// threads; one line at a time.
/// </summary>
[GeneratedComClass]
internal sealed unsafe partial class EventLog : IEventHandler, IFocusHandler, IPropertyHandler, IStructureHandler, INotificationHandler
{
    readonly Lock _gate = new();

    public int HandleAutomationEvent(nint sender, int eventId) =>
        Write($"event {((UIA_EVENT_ID)eventId).ToString().Replace("UIA_", "")} on {Who(sender)}");

    public int HandleFocusChangedEvent(nint sender) => Write($"focus {Who(sender)}");

    public int HandlePropertyChangedEvent(nint sender, int propertyId, RawVariant value)
    {
        var text = value.Type switch
        {
            8 => Marshal.PtrToStringBSTR((nint)value.Value),
            3 => ((int)value.Value).ToString(System.Globalization.CultureInfo.InvariantCulture),
            11 => (short)value.Value != 0 ? "true" : "false",
            _ => $"(vt {value.Type})",
        };
        return Write($"property {((UIA_PROPERTY_ID)propertyId).ToString().Replace("UIA_", "")} = '{text}' on {Who(sender)}");
    }

    public int HandleStructureChangedEvent(nint sender, int change, nint runtimeId) =>
        Write($"structure {(StructureChangeType)change} on {Who(sender)}");

    public int HandleNotificationEvent(nint sender, int kind, int processing, nint words, nint activity) =>
        Write($"notification '{Marshal.PtrToStringBSTR(words)}' kind={(NotificationKind)kind} processing={(NotificationProcessing)processing} activity='{Marshal.PtrToStringBSTR(activity)}' on {Who(sender)}");

    /// <summary>The sender's type and name, as cached with the event: calling back into the board from here could wait on it while it raises the event.</summary>
    static string Who(nint sender)
    {
        try
        {
            var element = (IUIAutomationElement*)sender;
            var type = (UIA_CONTROLTYPE_ID)element->GetCachedPropertyValue(UIA_PROPERTY_ID.UIA_ControlTypePropertyId).lVal;
            var name = UiaValues.Text(element->GetCachedPropertyValue(UIA_PROPERTY_ID.UIA_NamePropertyId));
            return $"{type.ToString().Replace("UIA_", "").Replace("ControlTypeId", "")} '{name}'";
        }
        catch (Exception e)
        {
            return $"(gone: {e.Message})";
        }
    }

    int Write(string line)
    {
        lock (_gate)
        {
            HarnessLog.Write($"uia: {line}");
        }
        return 0;
    }
}
