using Tack.Core.Threading;

namespace Tack.Windows.Host;

/// <summary>
/// A one-shot <see cref="IUiTimer"/> from <see cref="LoopQueue"/>: a Windows
/// timer on Tack's hidden window, armed by each start and killed when it
/// fires or is stopped. Windows times it to its tick (about 16 ms at the
/// least), which is what every timer on the UI thread asks for. UI thread only.
/// </summary>
sealed class LoopTimer(LoopQueue queue, nuint id, TimeSpan delay, Action tick) : IUiTimer
{
    public nuint Id { get; } = id;

    public Action Tick { get; } = tick;

    public void Start() => queue.Arm(this, (uint)Math.Clamp(Math.Ceiling(delay.TotalMilliseconds), 0, int.MaxValue));

    public void Stop() => queue.Disarm(this);
}
