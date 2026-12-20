using Microsoft.UI.Xaml.Controls;
using Tack.Core.Settings;

namespace Tack.Settings.Sections;

/// <summary>
/// General: the switches the tray's menu has too (Sound, Reveal at top edge,
/// Start with Windows), whether a snip flies onto the board, and whether the
/// board slides down rather than swinging. A flip applies at once; there is no Save.
/// </summary>
public sealed partial class GeneralSection : UserControl, ISettingsSection
{
    SettingsContext? _context;

    public GeneralSection() => InitializeComponent();

    public string Id => "general";

    void ISettingsSection.Start(SettingsContext context)
    {
        _context = context;
        Sound.Toggled += context.Settings.SetSound;
        Flight.Toggled += context.Settings.SetFlight;
        Slide.Toggled += context.Settings.SetSlide;
        EdgeReveal.Toggled += context.Settings.SetEdgeReveal;
        Autostart.Toggled += context.Settings.SetAutostart;
    }

    void ISettingsSection.Render(TackSettings settings)
    {
        Sound.IsOn = settings.Sound;
        Flight.IsOn = settings.Flight;
        Slide.IsOn = settings.Slide;
        EdgeReveal.IsOn = settings.EdgeReveal;
        // Read from the Run key, not from board.json.
        Autostart.IsOn = _context?.Settings.Autostart ?? false;
    }
}
