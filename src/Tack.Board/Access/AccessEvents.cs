using System.Runtime.InteropServices.Marshalling;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Variant;
using Windows.Win32.UI.Accessibility;
using Windows.Win32.UI.WindowsAndMessaging;
using Simple = Windows.Win32.UI.Accessibility.IRawElementProviderSimple;

namespace Tack.Board.Access;

/// <summary>
/// Raises the board's UI Automation events, as the XAML board's peers did,
/// and only while someone could hear them: a client has asked the board's
/// window for its tree, or a screen reader is running (Windows' screen reader
/// flag), and UI Automation says a client listens. Until then nothing here
/// loads UI Automation into the process. UI thread only.
/// </summary>
sealed unsafe class AccessEvents
{
    /// <summary>A client has asked the board's window for its tree.</summary>
    public bool Served { get; set; }

    /// <summary>Whether raising an event could reach anyone now.</summary>
    public bool Listening => (Served || ScreenReader()) && PInvoke.UiaClientsAreListening();

    public void Event(IRawElementProviderSimple element, UIA_EVENT_ID id) =>
        With(element, simple => PInvoke.UiaRaiseAutomationEvent((Simple*)simple, id));

    /// <summary>A property changed from <paramref name="old"/> to <paramref name="now"/> (VARIANTs from <see cref="Variants"/>, freed here).</summary>
    public void Property(IRawElementProviderSimple element, UIA_PROPERTY_ID id, VARIANT old, VARIANT now)
    {
        try
        {
            With(element, simple => PInvoke.UiaRaiseAutomationPropertyChangedEvent((Simple*)simple, id, old, now));
        }
        finally
        {
            Variants.Free(old);
            Variants.Free(now);
        }
    }

    /// <summary>The tree changed at <paramref name="element"/>, about the element with <paramref name="runtimeId"/>.</summary>
    public void Structure(IRawElementProviderSimple element, StructureChangeType change, int[] runtimeId) =>
        With(element, simple =>
        {
            fixed (int* ids = runtimeId)
            {
                return PInvoke.UiaRaiseStructureChangedEvent((Simple*)simple, change, ids, runtimeId.Length);
            }
        });

    /// <summary>Words for screen readers to say now, politely, replacing any of the same <paramref name="activity"/> still being said.</summary>
    public void Notify(IRawElementProviderSimple element, string text, string activity) =>
        With(element, simple =>
        {
            var words = Variants.Text(text);
            var kind = Variants.Text(activity);
            try
            {
                return PInvoke.UiaRaiseNotificationEvent((Simple*)simple, NotificationKind.NotificationKind_Other,
                    NotificationProcessing.NotificationProcessing_MostRecent, words.bstrVal, kind.bstrVal);
            }
            finally
            {
                Variants.Free(words);
                Variants.Free(kind);
            }
        });

    /// <summary>Hands UI Automation the element's own interface pointer for one call.</summary>
    static void With(IRawElementProviderSimple element, Func<nint, HRESULT> raise)
    {
        var pointer = ComInterfaceMarshaller<IRawElementProviderSimple>.ConvertToUnmanaged(element);
        try
        {
            raise((nint)pointer);
        }
        finally
        {
            ComInterfaceMarshaller<IRawElementProviderSimple>.Free(pointer);
        }
    }

    static bool ScreenReader()
    {
        BOOL on;
        return PInvoke.SystemParametersInfo(SYSTEM_PARAMETERS_INFO_ACTION.SPI_GETSCREENREADER, 0, &on, 0) && on;
    }
}
