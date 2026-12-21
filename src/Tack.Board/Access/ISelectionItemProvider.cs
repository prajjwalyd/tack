using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace Tack.Board.Access;

/// <summary>UI Automation's <c>ISelectionItemProvider</c> (an item of a list's selection). In v-table order, HRESULTs returned.</summary>
[GeneratedComInterface]
[Guid("2acad808-b2d4-452d-a407-91ff1ad167b2")]
internal partial interface ISelectionItemProvider
{
    [PreserveSig]
    int Select();

    [PreserveSig]
    int AddToSelection();

    [PreserveSig]
    int RemoveFromSelection();

    [PreserveSig]
    int GetIsSelected(out int selected);

    [PreserveSig]
    int GetSelectionContainer(out nint container);
}
