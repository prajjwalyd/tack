using Microsoft.UI.Xaml.Controls;
using Tack.Core.Settings;

namespace Tack.Settings.Sections;

/// <summary>Snips: whether a snip flies onto the board, and the sound when one is pinned. A flip applies at once.</summary>
public sealed partial class SnipsSection : UserControl, ISettingsSection
{
    public SnipsSection() => InitializeComponent();

    public string Id => "snips";

    void ISettingsSection.Start(SettingsContext context)
    {
        PinCopies.Toggled += context.Settings.SetPinCopies;
        Flight.Toggled += context.Settings.SetFlight;
        Sound.Toggled += context.Settings.SetSound;
    }

    void ISettingsSection.Render(TackSettings settings)
    {
        PinCopies.IsOn = settings.PinCopies;
        Flight.IsOn = settings.Flight;
        Sound.IsOn = settings.Sound;
    }
}
