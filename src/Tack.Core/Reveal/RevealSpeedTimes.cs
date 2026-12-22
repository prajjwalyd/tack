namespace Tack.Core.Reveal;

/// <summary>
/// What a <see cref="RevealSpeed"/> means in time, from one row of numbers for
/// each (<see cref="Row"/>). Every timer in the app is one of these classes,
/// and Slow is always the original pace:
/// <list type="bullet">
/// <item>A, animation: scales with <see cref="MotionScale"/> (<see cref="Scaled"/>).</item>
/// <item>B, a hold, stay or wait after an event: the speed's own number (<see cref="Stay"/>, <see cref="LeaveDelay"/>), or, on the board, scales with a floor.</item>
/// <item>C, never scales: an input threshold, a physical gesture's time, or a delay that exists for correctness.</item>
/// <item>D, reading time: text keeps the time it needs (<see cref="NoticePeek"/>; the one-time tip is a fixed 9 s).</item>
/// <item>E, accessibility: reduced motion is the board's own job.</item>
/// </list>
/// </summary>
public static class RevealSpeedTimes
{
    static readonly TimeSpan NoticePeekTime = TimeSpan.FromMilliseconds(1600);

    /// <summary>The reveal swing at Slow: what a faster speed saves a notice.</summary>
    static readonly TimeSpan NoticeSwing = TimeSpan.FromMilliseconds(600);

    /// <summary>All that sets the speeds apart: what motion is multiplied by, and each wait in ms.</summary>
    static (double Motion, int Dwell, int Stay, int LeaveDelay) Row(RevealSpeed speed) => speed switch
    {
        RevealSpeed.Instant => (0.35, 40, 350, 120),
        RevealSpeed.Slow => (1.0, 400, 1800, 250),
        _ => (0.65, 150, 800, 163),
    };

    /// <summary>What every animation's duration is multiplied by; 1 is the original pace.</summary>
    public static double MotionScale(this RevealSpeed speed) => Row(speed).Motion;

    /// <summary>How long the pointer must rest on the top edge before the board reveals.</summary>
    public static TimeSpan Dwell(this RevealSpeed speed) => TimeSpan.FromMilliseconds(Row(speed).Dwell);

    /// <summary>How long the board stays down on its own once what arrived has landed (<see cref="Landing"/>), however it arrived. Class B.</summary>
    public static TimeSpan Stay(this RevealSpeed speed) => TimeSpan.FromMilliseconds(Row(speed).Stay);

    /// <summary>The grace once the pointer is outside the board's zone, so a brief overshoot does not tuck it. Class B.</summary>
    public static TimeSpan LeaveDelay(this RevealSpeed speed) => TimeSpan.FromMilliseconds(Row(speed).LeaveDelay);

    /// <summary>
    /// <paramref name="d"/> at this speed (class A, no floor), to whole
    /// milliseconds and never below 1 ms. Slow is <paramref name="d"/> itself.
    /// Halves round away from zero, as Tack 0.2's did.
    /// </summary>
    public static TimeSpan Scaled(this RevealSpeed speed, TimeSpan d)
    {
        var scale = speed.MotionScale();
        if (scale == 1.0)
        {
            return d;
        }
        var ms = Math.Max(Math.Round(d.TotalSeconds * 1000.0 * scale, MidpointRounding.AwayFromZero), 1.0);
        return TimeSpan.FromMilliseconds((long)ms);
    }

    /// <summary>How long the board stays down for a notice alone. Class D: only what the quicker swing saves comes off.</summary>
    public static TimeSpan NoticePeek(this RevealSpeed speed) => NoticePeekTime - (NoticeSwing - speed.Scaled(NoticeSwing));

    /// <summary>"instant", "normal" or "slow" exactly; anything else is null.</summary>
    public static RevealSpeed? Parse(string text) => text switch
    {
        "instant" => RevealSpeed.Instant,
        "normal" => RevealSpeed.Normal,
        "slow" => RevealSpeed.Slow,
        _ => null,
    };

    /// <summary>The saved text.</summary>
    public static string Id(this RevealSpeed speed) => speed switch
    {
        RevealSpeed.Instant => "instant",
        RevealSpeed.Slow => "slow",
        _ => "normal",
    };
}
