using Tack.Windows.Host;

namespace Tack.Services.Link;

/// <summary>
/// Development builds only: opens Settings as the tray does when Tack's own
/// window is posted <see cref="Message"/>, so a script can open it again and
/// again (to check that an open Settings comes forward, or to measure) without
/// a tray menu, which only a real click can drive. A wParam of 1 opens it
/// quietly, as a device asking does.
/// </summary>
public static class DevSettingsOpen
{
    /// <summary>WM_APP + 0x7E: far from the tray icon's WM_APP + 1.</summary>
    public const uint Message = 0x8000 + 0x7E;

    [System.Diagnostics.Conditional("DEBUG")]
    public static void Start(HostWindow host, SettingsHost settings) =>
        host.Listen(Message, (quiet, _) =>
        {
            if (quiet == 1)
            {
                settings.ShowQuietly(Core.Settings.SettingsRoute.PhoneId);
            }
            else
            {
                settings.Open();
            }
        });
}
