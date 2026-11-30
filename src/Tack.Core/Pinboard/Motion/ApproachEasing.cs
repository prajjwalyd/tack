namespace Tack.Core.Pinboard.Motion;

/// <summary>
/// An exponential approach played as one motion: what <see cref="Input.ScrollModel"/>
/// does a frame at a time, closing the gap by the same share each moment with
/// a time constant of <c>tau</c>, scaled so the motion ends exactly on its
/// target after <c>duration</c> (where the model snaps there). The compositor
/// can then play a glide with no frame callback in the app.
/// </summary>
public sealed class ApproachEasing : Easing
{
    readonly double _ratio;
    readonly double _end;

    /// <param name="durationMs">How long the motion lasts, ms.</param>
    /// <param name="tauMs">The approach's time constant, ms.</param>
    public ApproachEasing(double durationMs, double tauMs)
    {
        _ratio = tauMs > 0 ? durationMs / tauMs : double.PositiveInfinity;
        _end = 1 - Math.Exp(-_ratio);
    }

    public override double At(double x)
    {
        if (x >= 1 || !double.IsFinite(_ratio) || _end <= 0)
        {
            return x >= 1 ? 1 : x <= 0 ? 0 : 1;
        }
        return x <= 0 ? 0 : (1 - Math.Exp(-x * _ratio)) / _end;
    }
}
