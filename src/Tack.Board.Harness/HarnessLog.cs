using System.Diagnostics;
using System.Globalization;
using Tack.Core.Diagnostics;

namespace Tack.Board.Harness;

/// <summary>What the harness did and measured, one line each with the ms since it started, in a file if asked and in the debug trace; from any thread.</summary>
static class HarnessLog
{
    static readonly long Started = Stopwatch.GetTimestamp();
    static readonly Lock Gate = new();
    static string? s_file;

    public static void To(string? file) => s_file = file;

    public static void Write(string line)
    {
        var text = string.Create(CultureInfo.InvariantCulture, $"{Stopwatch.GetElapsedTime(Started).TotalMilliseconds:F1} {line}");
        DevTrace.Write($"harness: {text}");
        if (s_file is { } file)
        {
            // The probe and the stills write from threads of their own: two at once would fail to open the file.
            lock (Gate)
            {
                File.AppendAllText(file, text + "\n");
            }
        }
    }
}
