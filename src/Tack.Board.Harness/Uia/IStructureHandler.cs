using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace Tack.Board.Harness.Uia;

/// <summary>UI Automation's <c>IUIAutomationStructureChangedEventHandler</c>; the runtime id is a SAFEARRAY pointer.</summary>
[GeneratedComInterface]
[Guid("e81d1b4e-11c5-42f8-9754-e7036c79f054")]
internal partial interface IStructureHandler
{
    [PreserveSig]
    int HandleStructureChangedEvent(nint sender, int change, nint runtimeId);
}
