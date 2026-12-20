using System.Globalization;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Tack.Core.Reveal;
using Tack.Core.Settings;

namespace Tack.Settings.Sections;

/// <summary>
/// Board: revealing at the top edge, the board's size (one of
/// <see cref="BoardSizes.Stops"/>, named by its percentage as Windows names a
/// display's scale), the speed (Instant, Normal or Slow) and the slide. Each
/// applies at once, and the board, held down while Settings has the focus,
/// shows it live; there is no Save.
/// </summary>
public sealed partial class BoardSection : UserControl, ISettingsSection
{
    static readonly RevealSpeed[] s_speeds = [RevealSpeed.Instant, RevealSpeed.Normal, RevealSpeed.Slow];

    SettingsContext? _context;
    bool _showing;

    public BoardSection()
    {
        InitializeComponent();
        foreach (var stop in BoardSizes.Stops)
        {
            var percent = stop.ToString(CultureInfo.CurrentCulture) + "%";
            Sizes.Items.Add(stop == BoardSizes.Default ? $"{percent} (default)" : percent);
        }
        AutomationProperties.SetHelpText(Sizes, SizeDescription.Text);
        AutomationProperties.SetHelpText(Speeds, SpeedDescription.Text);
        Sizes.SelectionChanged += OnSizeChanged;
        Speeds.SelectionChanged += OnSpeedChanged;
    }

    public string Id => "board";

    void ISettingsSection.Start(SettingsContext context)
    {
        _context = context;
        EdgeReveal.Toggled += context.Settings.SetEdgeReveal;
        Slide.Toggled += context.Settings.SetSlide;
    }

    void ISettingsSection.Render(TackSettings settings)
    {
        EdgeReveal.IsOn = settings.EdgeReveal;
        Slide.IsOn = settings.Slide;
        _showing = true;
        Sizes.SelectedIndex = BoardSizes.Stops.ToList().IndexOf(BoardSizes.Snap(settings.BoardSize));
        Speeds.SelectedIndex = Array.IndexOf(s_speeds, settings.Reveal);
        _showing = false;
    }

    void OnSizeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_showing && Sizes.SelectedIndex is >= 0 and var index && index < BoardSizes.Stops.Count)
        {
            _context?.Settings.SetBoardSize(BoardSizes.Stops[index]);
        }
    }

    void OnSpeedChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_showing && Speeds.SelectedIndex is >= 0 and var index && index < s_speeds.Length)
        {
            _context?.Settings.SetReveal(s_speeds[index]);
        }
    }
}
