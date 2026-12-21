using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace Tack.Board.Harness.Uia;

/// <summary>UI Automation's <c>IUIAutomationPropertyChangedEventHandler</c>; the new value is a VARIANT passed by value.</summary>
[GeneratedComInterface]
[Guid("40cd37d4-c756-4b0c-8c6f-bddfeeb13b50")]
internal partial interface IPropertyHandler
{
    [PreserveSig]
    int HandlePropertyChangedEvent(nint sender, int propertyId, RawVariant value);
}
