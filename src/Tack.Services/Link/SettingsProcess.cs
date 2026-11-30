using System.ComponentModel;
using System.Diagnostics;
using Tack.Core.Diagnostics;
using Tack.Link;

namespace Tack.Services.Link;

/// <summary>
/// Starting Tack.Settings.exe, and knowing for a few seconds after that one
/// is on its way, so a second open in that time waits for it rather than
/// starting another (which would find Settings' mutex taken and leave).
/// UI thread.
/// </summary>
sealed class SettingsProcess
{
    /// <summary>Long enough for a cold start on a slow PC; after it, an open starts Settings again.</summary>
    static readonly TimeSpan s_startWait = TimeSpan.FromSeconds(10);

    Process? _starting;
    long _startedAt;

    /// <summary>A Settings started and not yet connected, still running and not long ago.</summary>
    public bool Starting =>
        _starting is { HasExited: false } && Stopwatch.GetElapsedTime(_startedAt) < s_startWait;

    /// <summary>Starts Settings at <paramref name="page"/> (null for the top of the list), quietly or not.</summary>
    public void Start(string? page, bool quietly)
    {
        if (Find() is not { } exe)
        {
            DevTrace.Write($"settings: no {SettingsLaunch.ExeName} beside Tack");
            return;
        }
        var start = new ProcessStartInfo(exe)
        {
            UseShellExecute = false,
            WorkingDirectory = Path.GetDirectoryName(exe),
        };
        foreach (var argument in SettingsLaunch.Arguments(page, quietly))
        {
            start.ArgumentList.Add(argument);
        }
        try
        {
            Connected();
            _starting = Process.Start(start);
            _startedAt = Stopwatch.GetTimestamp();
        }
        catch (Win32Exception e)
        {
            DevTrace.Write($"settings: could not start {exe}: {e.Message}");
        }
    }

    /// <summary>The Settings started has connected, or another did: nothing is on its way any more.</summary>
    public void Connected()
    {
        _starting?.Dispose();
        _starting = null;
    }

    /// <summary>
    /// Settings beside Tack.exe, as installed and published. A build run from
    /// the repository keeps each program in its own project's bin folder, so
    /// there it is the Settings project's build of the same configuration.
    /// </summary>
    static string? Find()
    {
        var beside = Path.Combine(AppContext.BaseDirectory, SettingsLaunch.ExeName);
        if (File.Exists(beside))
        {
            return beside;
        }
        var separator = Path.DirectorySeparatorChar;
        var ownBin = $"{separator}Tack.App{separator}bin{separator}";
        var built = beside.Replace(ownBin, $"{separator}Tack.Settings{separator}bin{separator}", StringComparison.OrdinalIgnoreCase);
        return built != beside && File.Exists(built) ? built : null;
    }
}
