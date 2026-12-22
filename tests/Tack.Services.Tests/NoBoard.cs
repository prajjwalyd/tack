using Tack.Services.Pinboard;

namespace Tack.Services.Tests;

/// <summary>A board with no windows: nothing shows on screen.</summary>
sealed class NoBoard : IBoardHost
{
    public nint KeyboardWindow => 0;

    public bool Reduced => false;

    public void ShowAt(Placement place)
    {
    }

    public void MoveTo(Placement place)
    {
    }
}
