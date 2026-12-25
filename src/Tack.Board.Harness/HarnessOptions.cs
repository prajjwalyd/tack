using System.Globalization;
using Tack.Board.Theme;

namespace Tack.Board.Harness;

/// <summary>
/// What the harness was asked, from its command line:
/// <list type="bullet">
/// <item><c>--prints N</c>: a synthetic board of N prints (photos, notes, files), made in memory.</item>
/// <item><c>--update VERSION</c>: show a synthetic update and log presses.</item>
/// <item><c>--home DIR</c>: the prints and look of a Tack home (DIR\Roaming\board.json), read as Tack restores them.</item>
/// <item><c>--make-home DIR</c>: writes a synthetic home of <c>--prints N</c> there and exits, for the measuring scripts to run Tack on too.</item>
/// <item><c>--felt</c>, <c>--frame</c>, <c>--paper</c>: the look (a preset's id, "accent" or "#rrggbb" for the felt).</item>
/// <item><c>--theme light|dark</c>, <c>--reduced</c>, <c>--grace-ms N</c>, <c>--mute</c> (no tock or pop), <c>--no-flight</c> (the flight switched off), <c>--slide</c> (the board slides down rather than swinging), <c>--speed slow|normal|instant</c>, <c>--size PERCENT</c> (the board's size, as Settings sets it; written into the home with <c>--make-home</c>).</item>
/// <item><c>--reveal</c>: reveals at once; <c>--shot FILE</c>: reveals, saves a picture once settled, and exits.</item>
/// <item><c>--log FILE</c>: appends what happens and the timings.</item>
/// <item><c>--keyboard</c>: a reveal by the hotkey (or the scripts' Reveal) really takes the keyboard, as the app gives it.</item>
/// <item><c>--tray</c>: every reveal is the tray's, as a debug Tack's board picture brings it down: the keyboard is left alone.</item>
/// <item><c>--edge</c>: every reveal is the top edge's, from the middle strip of the edge over the pointer's monitor, with the way from there to the board.</item>
/// <item><c>--uia PID COMMAND …</c>: no board; a UI Automation client reads or acts on another process's windows (<see cref="Uia.UiaCommands"/>). Last on the line.</item>
/// </list>
/// </summary>
sealed record HarnessOptions
{
    public int Prints { get; init; } = 8;

    public string? Update { get; init; }

    public string? Home { get; init; }

    public string? MakeHome { get; init; }

    public string? Felt { get; init; }

    public string? Frame { get; init; }

    public string? Paper { get; init; }

    public ThemeChoice Theme { get; init; } = ThemeChoice.System;

    public bool Reduced { get; init; }

    public bool Mute { get; init; }

    public bool NoFlight { get; init; }

    public bool Slide { get; init; }

    public Tack.Core.Reveal.RevealSpeed? Speed { get; init; }

    public int? Size { get; init; }

    public TimeSpan? Grace { get; init; }

    public bool Reveal { get; init; }

    public string? Shot { get; init; }

    public string? Log { get; init; }

    public bool Keyboard { get; init; }

    public bool Tray { get; init; }

    public bool Edge { get; init; }

    /// <summary>A UI Automation client's process id and command, instead of a board.</summary>
    public string[]? Uia { get; init; }

    public static HarnessOptions Parse(string[] args)
    {
        var options = new HarnessOptions();
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] == "--uia")
            {
                return options with { Uia = args[(i + 1)..] };
            }
            string Next() => i + 1 < args.Length ? args[++i] : throw new ArgumentException($"{args[i]} needs a value");
            options = args[i] switch
            {
                "--prints" => options with { Prints = int.Parse(Next(), CultureInfo.InvariantCulture) },
                "--update" => options with { Update = Next() },
                "--home" => options with { Home = Path.GetFullPath(Next()) },
                "--make-home" => options with { MakeHome = Path.GetFullPath(Next()) },
                "--felt" => options with { Felt = Next() },
                "--frame" => options with { Frame = Next() },
                "--paper" => options with { Paper = Next() },
                "--theme" => options with { Theme = Next() == "dark" ? ThemeChoice.Dark : ThemeChoice.Light },
                "--reduced" => options with { Reduced = true },
                "--mute" => options with { Mute = true },
                "--no-flight" => options with { NoFlight = true },
                "--slide" => options with { Slide = true },
                "--speed" => options with { Speed = Enum.Parse<Tack.Core.Reveal.RevealSpeed>(Next(), ignoreCase: true) },
                "--size" => options with { Size = int.Parse(Next(), CultureInfo.InvariantCulture) },
                "--grace-ms" => options with { Grace = TimeSpan.FromMilliseconds(int.Parse(Next(), CultureInfo.InvariantCulture)) },
                "--reveal" => options with { Reveal = true },
                "--shot" => options with { Shot = Path.GetFullPath(Next()), Reveal = true },
                "--log" => options with { Log = Path.GetFullPath(Next()) },
                "--keyboard" => options with { Keyboard = true },
                "--tray" => options with { Tray = true },
                "--edge" => options with { Edge = true },
                _ => throw new ArgumentException($"not an option: {args[i]}"),
            };
        }
        return options;
    }
}
