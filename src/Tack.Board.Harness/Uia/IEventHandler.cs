using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace Tack.Board.Harness.Uia;

/// <summary>UI Automation's <c>IUIAutomationEventHandler</c>, so a C# object can hear events under Native AOT.</summary>
[GeneratedComInterface]
[Guid("146c3c17-f12e-4e22-8c27-f894b9b79c69")]
internal partial interface IEventHandler
{
    [PreserveSig]
    int HandleAutomationEvent(nint sender, int eventId);
}
