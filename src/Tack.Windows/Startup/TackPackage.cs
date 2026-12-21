namespace Tack.Windows.Startup;

/// <summary>
/// Tack's own MSIX package: the Store build. Packaged, the Store updates Tack,
/// Start with Windows is the package's startup task rather than the Run key,
/// and the data lives with the package. Another app's package, whose container
/// Tack can land in, is not this one (<see cref="PackageContainer"/>).
/// </summary>
public static class TackPackage
{
    /// <summary>The package's identity name, as installer/msix/Package.appxmanifest has it.</summary>
    public const string Name = "PrajjwalYadav.Tack-Pinboard";

    static readonly string? s_fullName = PackageNames.Own() is { } own && IsTacks(own) ? own : null;

    /// <summary>Whether this process runs as Tack's own package.</summary>
    public static bool Packaged => s_fullName is not null;

    /// <summary>
    /// The folder Windows writes the package's AppData to, or null unpackaged.
    /// Writes to %APPDATA% and %LOCALAPPDATA% land here anyway; Tack uses it by
    /// its real path, so the files it hands to other apps (opened, dragged
    /// out, copied) are where those apps can see them.
    /// </summary>
    public static string? LocalCache => s_fullName is { } name
        ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Packages", FamilyName(name), "LocalCache")
        : null;

    /// <summary>Whether <paramref name="fullName"/> is a full package name of Tack's own package.</summary>
    internal static bool IsTacks(string fullName) => fullName.StartsWith(Name + "_", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The family name in a full package name: a full name is
    /// Name_Version_Architecture_ResourceId_PublisherId, with no underscore
    /// inside any part, and the family is its name and publisher id.
    /// </summary>
    internal static string FamilyName(string fullName)
    {
        var parts = fullName.Split('_');
        return $"{parts[0]}_{parts[^1]}";
    }
}
