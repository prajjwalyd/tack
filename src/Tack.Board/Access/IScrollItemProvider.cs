using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace Tack.Board.Access;

/// <summary>UI Automation's <c>IScrollItemProvider</c>: an element brought into view, as every XAML element could be. Returns an HRESULT.</summary>
[GeneratedComInterface]
[Guid("2360c714-4bf1-4b26-ba65-9b21316127eb")]
internal partial interface IScrollItemProvider
{
    [PreserveSig]
    int ScrollIntoView();
}
