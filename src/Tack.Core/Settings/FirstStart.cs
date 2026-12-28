using Tack.Core.Storage;

namespace Tack.Core.Settings;

/// <summary>
/// The very first start of Tack on a PC, which opens Settings with a short
/// welcome so a new user learns that Tack is in the tray and how to bring the
/// board down. Only a start that found no board.json at all is one: an
/// upgrade from 0.2 or 0.3 has the person's board.json, and so does every
/// later start, which opens Settings only when made by hand
/// (<see cref="QuietStart"/>).
/// </summary>
public static class FirstStart
{
    /// <summary>Whether a start that read board.json as <paramref name="loaded"/> welcomes the person.</summary>
    public static bool Welcomes(Loaded loaded) => loaded is Loaded.Missing;
}
