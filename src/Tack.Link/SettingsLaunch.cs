namespace Tack.Link;

/// <summary>
/// How Tack starts Settings: Tack.Settings.exe from Tack's own folder, told
/// which page to open on and whether to show without taking the keyboard.
/// Settings is started for every open and quits when closed; while it is
/// open, Tack sends it <see cref="FromTack.ShowPage"/> instead.
/// </summary>
public static class SettingsLaunch
{
    /// <summary>Settings' program, beside Tack.exe.</summary>
    public const string ExeName = "Tack.Settings.exe";

    /// <summary>Tack's program, beside Tack.Settings.exe, which Settings starts when Tack is not running.</summary>
    public const string TackExeName = "Tack.exe";

    const string PageSwitch = "--page";
    const string QuietSwitch = "--quiet";

    /// <summary>The command line for <paramref name="page"/> (null for the top of the list), quietly or not.</summary>
    public static IReadOnlyList<string> Arguments(string? page, bool quietly)
    {
        var arguments = new List<string>();
        if (page is { Length: > 0 })
        {
            arguments.Add(PageSwitch);
            arguments.Add(page);
        }
        if (quietly)
        {
            arguments.Add(QuietSwitch);
        }
        return arguments;
    }

    /// <summary>What <see cref="Arguments"/> said. Anything else on the command line is ignored.</summary>
    public static (string? Page, bool Quietly) Parse(IReadOnlyList<string> arguments)
    {
        string? page = null;
        var quietly = false;
        for (var i = 0; i < arguments.Count; i++)
        {
            if (arguments[i] == PageSwitch && i + 1 < arguments.Count)
            {
                page = arguments[++i];
            }
            else if (arguments[i] == QuietSwitch)
            {
                quietly = true;
            }
        }
        return (page, quietly);
    }
}
