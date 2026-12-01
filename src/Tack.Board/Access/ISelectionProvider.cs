using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace Tack.Board.Access;

/// <summary>UI Automation's <c>ISelectionProvider</c> (a list's selection). In v-table order, HRESULTs returned; BOOLs as ints.</summary>
[GeneratedComInterface]
[Guid("fb8b03af-3bdf-48d4-bd36-1a65793be168")]
internal partial interface ISelectionProvider
{
    /// <param name="selected">A SAFEARRAY of the selected elements' IRawElementProviderSimple pointers.</param>
    [PreserveSig]
    int GetSelection(out nint selected);

    [PreserveSig]
    int GetCanSelectMultiple(out int can);

    [PreserveSig]
    int GetIsSelectionRequired(out int required);
}
