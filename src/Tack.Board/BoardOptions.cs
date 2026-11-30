using Tack.Board.Theme;
using Tack.Core.Pinboard.Life;

namespace Tack.Board;

/// <summary>How the board is run: its theme, whether it moves less than Windows says, and how long it stays warm after a tuck.</summary>
/// <param name="Theme">The theme, or Windows' own.</param>
/// <param name="Reduced">Less motion (true), full motion (false), or as Windows' "Animation effects" say (null).</param>
/// <param name="Grace">How long a tucked board keeps everything; <see cref="BoardLife.Grace"/> if not given.</param>
public sealed record BoardOptions(ThemeChoice Theme = ThemeChoice.System, bool? Reduced = null, TimeSpan? Grace = null);
