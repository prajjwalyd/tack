namespace Tack.Core.Updates;

/// <summary>
/// What Settings is told about updates, whole, on every change: the phase and
/// what goes with it.
/// </summary>
public sealed record UpdateStatus
{
    public UpdatePhase State { get; init; }

    /// <summary>The new version, as "0.3.1", once one is known.</summary>
    public string? Version { get; init; }

    /// <summary>How much of the download is done, 0 to 1; null if it is not downloading or the size is not known.</summary>
    public double? Progress { get; init; }

    /// <summary>A short message for the person, never a raw error.</summary>
    public string? Error { get; init; }

    /// <summary>When the last successful check finished, ms since the Unix epoch.</summary>
    public long? CheckedAt { get; init; }

    /// <summary>Nothing checked yet.</summary>
    public static UpdateStatus Idle { get; } = new();

    /// <summary>Work is going on, so another check or install must not start.</summary>
    public bool Busy => State is UpdatePhase.Checking or UpdatePhase.Downloading or UpdatePhase.Installing;

    /// <summary>A check began: all but the last good time is dropped.</summary>
    public UpdateStatus Checking() => new() { State = UpdatePhase.Checking, CheckedAt = CheckedAt };

    /// <summary>A check found <paramref name="version"/>.</summary>
    public static UpdateStatus Found(string version, long nowMs) =>
        new() { State = UpdatePhase.Available, Version = version, CheckedAt = nowMs };

    /// <summary>A check found nothing newer.</summary>
    public static UpdateStatus UpToDate(long nowMs) => new() { State = UpdatePhase.UpToDate, CheckedAt = nowMs };

    /// <summary>A check or an install failed: <paramref name="message"/> is shown, the version and the last good time stay.</summary>
    public UpdateStatus Failed(string message) =>
        this with { State = UpdatePhase.Error, Progress = null, Error = message };
}
