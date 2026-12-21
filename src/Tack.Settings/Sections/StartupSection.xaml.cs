using Microsoft.UI.Xaml.Controls;
using Tack.Core.Settings;

namespace Tack.Settings.Sections;

/// <summary>
/// Startup: Start with Windows, which is the Run value (the Store build's
/// startup task) rather than board.json. A flip applies at once. A startup
/// task turned off in Windows stays off whatever the switch says, so the row
/// says where to turn it on.
/// </summary>
public sealed partial class StartupSection : UserControl, ISettingsSection
{
    const string Usual = "Open Tack in the tray when you sign in";

    SettingsContext? _context;

    public StartupSection() => InitializeComponent();

    public string Id => "startup";

    void ISettingsSection.Start(SettingsContext context)
    {
        _context = context;
        Autostart.Toggled += context.Settings.SetAutostart;
    }

    // Read from Windows, not from board.json.
    void ISettingsSection.Render(TackSettings settings)
    {
        Autostart.IsOn = _context?.Settings.Autostart ?? false;
        Autostart.Description = (_context?.Settings.AutostartBlock ?? AutostartBlock.None) switch
        {
            AutostartBlock.User => "Turned off in Windows Settings > Apps > Startup",
            AutostartBlock.Policy => "Turned off by your organization",
            _ => Usual,
        };
    }
}
