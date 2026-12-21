using Tack.Core.Diagnostics;

namespace Tack.Board.Access;

/// <summary>
/// The HRESULTs the board's tree answers UI Automation with. A call that
/// throws is traced and answered with a failure: an exception must never
/// unwind into UI Automation.
/// </summary>
static class Hr
{
    public const int Ok = 0;

    /// <summary>E_FAIL.</summary>
    public const int Failed = unchecked((int)0x80004005);

    /// <summary>UIA_E_ELEMENTNOTAVAILABLE: the element has gone from the board.</summary>
    public const int NotAvailable = unchecked((int)0x80040201);

    public static int Call(Action call)
    {
        try
        {
            call();
            return Ok;
        }
        catch (Exception e)
        {
            DevTrace.Write($"board: a screen reader's call failed: {e}");
            return Failed;
        }
    }
}
