using System.Globalization;
using Windows.Win32;
using Windows.Win32.System.Variant;
using Windows.Win32.UI.Accessibility;

namespace Tack.Board.Harness.Uia;

/// <summary>An element's UI Automation properties as words, for the harness's tree dumps and event logs.</summary>
static unsafe class UiaValues
{
    /// <summary>The property's value as text: words, a number, true or false, a box; empty for none.</summary>
    public static string Of(IUIAutomationElement* element, UIA_PROPERTY_ID id)
    {
        var value = element->GetCurrentPropertyValue(id);
        try
        {
            return Text(value);
        }
        finally
        {
            if (value.vt == VARENUM.VT_BSTR)
            {
                PInvoke.SysFreeString(value.bstrVal);
            }
        }
    }

    public static string Text(VARIANT value) => value.vt switch
    {
        VARENUM.VT_BSTR => value.bstrVal.ToString() ?? string.Empty,
        VARENUM.VT_I4 => value.lVal.ToString(CultureInfo.InvariantCulture),
        VARENUM.VT_BOOL => value.boolVal.Value != 0 ? "true" : "false",
        VARENUM.VT_R8 | VARENUM.VT_ARRAY => Doubles(value),
        VARENUM.VT_EMPTY => string.Empty,
        _ => $"(vt {(int)value.vt})",
    };

    /// <summary>The control type's name, as Inspect shows it.</summary>
    public static string ControlType(IUIAutomationElement* element)
    {
        var id = element->GetCurrentPropertyValue(UIA_PROPERTY_ID.UIA_ControlTypePropertyId).lVal;
        return ((UIA_CONTROLTYPE_ID)id).ToString().Replace("UIA_", "").Replace("ControlTypeId", "");
    }

    static string Doubles(VARIANT value)
    {
        var array = value.parray;
        var parts = new List<string>();
        int upper;
        PInvoke.SafeArrayGetUBound(array, 1, &upper);
        for (var i = 0; i <= upper; i++)
        {
            double item;
            PInvoke.SafeArrayGetElement(array, &i, &item);
            parts.Add(item.ToString("0.#", CultureInfo.InvariantCulture));
        }
        PInvoke.SafeArrayDestroy(array);
        return string.Join(",", parts);
    }
}
