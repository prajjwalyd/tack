using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace Tack.Board.Harness.Uia;

/// <summary>UI Automation's <c>IUIAutomationFocusChangedEventHandler</c>.</summary>
[GeneratedComInterface]
[Guid("c270f6b5-5c69-4290-9745-7a7f97169468")]
internal partial interface IFocusHandler
{
    [PreserveSig]
    int HandleFocusChangedEvent(nint sender);
}
