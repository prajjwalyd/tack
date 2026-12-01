using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Variant;

namespace Tack.Board.Access;

/// <summary>
/// The VARIANTs UI Automation takes property values in: words (a BSTR the
/// receiver frees, or for an event, the raiser), whole numbers, booleans and
/// nothing at all, which means "this element has no such property".
/// </summary>
static unsafe class Variants
{
    public static VARIANT Text(string text)
    {
        var value = default(VARIANT);
        value.vt = VARENUM.VT_BSTR;
        fixed (char* chars = text)
        {
            value.bstrVal = PInvoke.SysAllocString(chars);
        }
        return value;
    }

    public static VARIANT Int(int number)
    {
        var value = default(VARIANT);
        value.vt = VARENUM.VT_I4;
        value.lVal = number;
        return value;
    }

    public static VARIANT Bool(bool on)
    {
        var value = default(VARIANT);
        value.vt = VARENUM.VT_BOOL;
        value.boolVal = on ? VARIANT_BOOL.VARIANT_TRUE : VARIANT_BOOL.VARIANT_FALSE;
        return value;
    }

    /// <summary>Frees the words a VARIANT made here holds, once an event has been raised with it.</summary>
    public static void Free(VARIANT value)
    {
        if (value.vt == VARENUM.VT_BSTR)
        {
            PInvoke.SysFreeString(value.bstrVal);
        }
    }
}
