using Tack.Core.Appearance;
using Tack.Core.Reveal;
using Tack.Core.Settings;

namespace Tack.Board;

/// <summary>The settings the board is drawn and moved by: the felt, the frame, the note paper and the Speed setting's motion scale.</summary>
public sealed record BoardAppearance(Felt Felt, Frame Frame, NotePaper Paper, double MotionScale)
{
    public static BoardAppearance Default { get; } = Of(new TackSettings());

    public static BoardAppearance Of(TackSettings settings) => new(
        settings.Appearance.Felt, settings.Appearance.Frame, settings.Appearance.Paper, settings.Reveal.MotionScale());
}
