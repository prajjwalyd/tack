using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace Tack.Board.Access;

/// <summary>UI Automation's <c>IInvokeProvider</c>: a button pressed. Returns an HRESULT.</summary>
[GeneratedComInterface]
[Guid("54fcb24b-e18e-47a2-b4d3-eccbe77599a2")]
internal partial interface IInvokeProvider
{
    [PreserveSig]
    int Invoke();
}
