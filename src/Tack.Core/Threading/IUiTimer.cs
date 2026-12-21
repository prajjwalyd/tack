namespace Tack.Core.Threading;

/// <summary>
/// A one-shot timer on the UI thread, from <see cref="IUiQueue.CreateTimer"/>:
/// it fires once per start, unless stopped first. UI thread only.
/// </summary>
public interface IUiTimer
{
    /// <summary>Starts the countdown, or starts it again from the full delay if it is running.</summary>
    void Start();

    /// <summary>Stops the countdown; it does not fire. Nothing happens if it is not running.</summary>
    void Stop();
}
