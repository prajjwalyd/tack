using Windows.Win32;
using Windows.Win32.System.Variant;

namespace Tack.Board.Access;

/// <summary>The SAFEARRAYs UI Automation takes runtime ids and selections in; the receiver frees them.</summary>
static unsafe class SafeArrays
{
    /// <summary>An array of whole numbers: a runtime id.</summary>
    public static nint Ints(ReadOnlySpan<int> values)
    {
        var array = PInvoke.SafeArrayCreateVector(VARENUM.VT_I4, 0, (uint)values.Length);
        for (var i = 0; i < values.Length; i++)
        {
            var value = values[i];
            PInvoke.SafeArrayPutElement(array, &i, &value);
        }
        return (nint)array;
    }

    /// <summary>An array of interface pointers (each AddRef'd by the array): a selection.</summary>
    public static nint Unknowns(IReadOnlyList<nint> pointers)
    {
        var array = PInvoke.SafeArrayCreateVector(VARENUM.VT_UNKNOWN, 0, (uint)pointers.Count);
        for (var i = 0; i < pointers.Count; i++)
        {
            PInvoke.SafeArrayPutElement(array, &i, (void*)pointers[i]);
        }
        return (nint)array;
    }
}
