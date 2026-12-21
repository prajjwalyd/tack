using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace Tack.Board.Access;

/// <summary>
/// UI Automation's <c>IRawElementProviderSimple</c>, declared here so a C#
/// object can be one under Native AOT. The methods are in v-table order;
/// interface pointers and the VARIANT go out as raw pointers, and every
/// method returns an HRESULT, so nothing thrown ever reaches UI Automation.
/// </summary>
[GeneratedComInterface]
[Guid("d6dd68d1-86fd-4332-8666-9abedea2d24c")]
internal partial interface IRawElementProviderSimple
{
    [PreserveSig]
    int GetProviderOptions(out int options);

    [PreserveSig]
    int GetPatternProvider(int patternId, out nint provider);

    /// <param name="value">A VARIANT to fill; left empty for a property the element does not have.</param>
    [PreserveSig]
    int GetPropertyValue(int propertyId, nint value);

    [PreserveSig]
    int GetHostRawElementProvider(out nint host);
}
