namespace Tack.Settings;

/// <summary>Facts fixed when Settings is built.</summary>
static class SettingsBuild
{
    /// <summary>
    /// A debug build: it talks only to a debug Tack (whose names differ from
    /// the installed one's), never to the installed Tack.
    /// </summary>
#if DEBUG
    public const bool IsDevelopment = true;
#else
    public const bool IsDevelopment = false;
#endif
}
