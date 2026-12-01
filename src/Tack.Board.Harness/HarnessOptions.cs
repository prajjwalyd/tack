using System.Globalization;
using Tack.Board.Theme;

namespace Tack.Board.Harness;

/// <summary>
/// What the harness was asked, from its command line:
/// <list type="bullet">
/// <item><c>--prints N</c>: a synthetic board of N prints (photos, notes, files), made in memory.</item>
/// <item><c>--home DIR</c>: the prints and look of a Tack home (DIR\Roaming\board.json), read as Tack restores them.</item>
/// <item><c>--make-home DIR</c>: writes a synthetic home of <c>--prints N</c> there and exits, for the XAML board to read too.</item>
/// <item><c>--felt</c>, <c>--frame</c>, <c>--paper</c>: the look (a preset's id, "accent" or "#rrggbb" for the felt).</item>
/// <item><c>--theme light|dark</c>, <c>--reduced</c>, <c>--grace-ms N</c>, <c>--mute</c> (no tock or pop), <c>--no-flight</c> (the flight switched off), <c>--speed slow|normal|instant</c>.</item>
/// <item><c>--reveal</c>: reveals at once; <c>--shot FILE</c>: reveals, saves a picture once settled, and exits.</item>
/// <item><c>--log FILE</c>: appends what happens and the timings.</item>
/// </list>
/// </summary>
sealed record HarnessOptions
{
    public int Prints { get; init; } = 8;

    public string? Home { get; init; }

    public string? MakeHome { get; init; }

    public string? Felt { get; init; }

    public string? Frame { get; init; }

    public string? Paper { get; init; }

    public ThemeChoice Theme { get; init; } = ThemeChoice.System;

    public bool Reduced { get; init; }

    public bool Mute { get; init; }

    public bool NoFlight { get; init; }

    public Tack.Core.Reveal.RevealSpeed? Speed { get; init; }

    public TimeSpan? Grace { get; init; }

    public bool Reveal { get; init; }

    public string? Shot { get; init; }

    public string? Log { get; init; }

    public static HarnessOptions Parse(string[] args)
    {
        var options = new HarnessOptions();
        for (var i = 0; i < args.Length; i++)
        {
            string Next() => i + 1 < args.Length ? args[++i] : throw new ArgumentException($"{args[i]} needs a value");
            options = args[i] switch
            {
                "--prints" => options with { Prints = int.Parse(Next(), CultureInfo.InvariantCulture) },
                "--home" => options with { Home = Path.GetFullPath(Next()) },
                "--make-home" => options with { MakeHome = Path.GetFullPath(Next()) },
                "--felt" => options with { Felt = Next() },
                "--frame" => options with { Frame = Next() },
                "--paper" => options with { Paper = Next() },
                "--theme" => options with { Theme = Next() == "dark" ? ThemeChoice.Dark : ThemeChoice.Light },
                "--reduced" => options with { Reduced = true },
                "--mute" => options with { Mute = true },
                "--no-flight" => options with { NoFlight = true },
                "--speed" => options with { Speed = Enum.Parse<Tack.Core.Reveal.RevealSpeed>(Next(), ignoreCase: true) },
                "--grace-ms" => options with { Grace = TimeSpan.FromMilliseconds(int.Parse(Next(), CultureInfo.InvariantCulture)) },
                "--reveal" => options with { Reveal = true },
                "--shot" => options with { Shot = Path.GetFullPath(Next()), Reveal = true },
                "--log" => options with { Log = Path.GetFullPath(Next()) },
                _ => throw new ArgumentException($"not an option: {args[i]}"),
            };
        }
        return options;
    }
}
