namespace Tack.Core.Updates;

/// <summary>The page of a new version on GitHub, with its full release notes.</summary>
public static class ReleasePage
{
    const string Releases = "https://github.com/prajjwalyd/tack/releases/tag/v";

    /// <summary>The page of the version <paramref name="status"/> offers or is installing; null when it does neither.</summary>
    public static string? Of(UpdateStatus status) =>
        status is { State: UpdatePhase.Available or UpdatePhase.Downloading or UpdatePhase.Installing, Version: { Length: > 0 } version }
            ? Releases + version
            : null;
}
