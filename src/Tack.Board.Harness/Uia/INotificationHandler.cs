using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace Tack.Board.Harness.Uia;

/// <summary>UI Automation's <c>IUIAutomationNotificationEventHandler</c>; the words and the activity are BSTR pointers.</summary>
[GeneratedComInterface]
[Guid("c7cb2637-e6c2-4d0c-85de-4948c02175c7")]
internal partial interface INotificationHandler
{
    [PreserveSig]
    int HandleNotificationEvent(nint sender, int kind, int processing, nint words, nint activity);
}
