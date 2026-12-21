using Microsoft.UI.Xaml.Controls;
using Tack.Core.Settings;

namespace Tack.Settings.Sections;

/// <summary>Startup: Start with Windows, which is the Run value rather than board.json. A flip applies at once.</summary>
public sealed partial class StartupSection : UserControl, ISettingsSection
{
    SettingsContext? _context;

    public StartupSection() => InitializeComponent();

    public string Id => "startup";

    void ISettingsSection.Start(SettingsContext context)
    {
        _context = context;
        Autostart.Toggled += context.Settings.SetAutostart;
    }

    // Read from the Run key, not from board.json.
    void ISettingsSection.Render(TackSettings settings) => Autostart.IsOn = _context?.Settings.Autostart ?? false;
}
