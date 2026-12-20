using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Tack.Core.Settings;

namespace Tack.Settings.Sections;

/// <summary>
/// The welcome at the top of Settings, on Tack's very first start on a PC
/// (<see cref="FirstStart"/>): that Tack is in the tray, and how to bring the
/// board down, as the settings stand (the top edge if it is on, the shortcut
/// with its keys if there is one). Shown once: Tack is told it has been the
/// moment it shows, and it stays in this window until dismissed or closed.
/// </summary>
public sealed partial class WelcomeCard : UserControl, ISettingsSection
{
    SettingsContext? _context;
    string _ways = "";

    public WelcomeCard()
    {
        InitializeComponent();
        Dismiss.Click += (_, _) =>
        {
            Visibility = Visibility.Collapsed;
            _context?.FocusTop();
        };
    }

    public string Id => "welcome";

    void ISettingsSection.Start(SettingsContext context)
    {
        _context = context;
        if (context.Settings.Current.Welcome)
        {
            Visibility = Visibility.Visible;
            context.Settings.WelcomeShown();
        }
    }

    void ISettingsSection.Render(TackSettings settings)
    {
        var keys = settings.ToggleChord()?.ToString().Split('+') ?? [];
        var ways = $"{settings.EdgeReveal} {string.Join('+', keys)}";
        if (ways == _ways)
        {
            return;
        }
        _ways = ways;
        Ways.Children.Clear();
        if (settings.EdgeReveal)
        {
            Ways.Children.Add(Line("\uE74A", "Move the pointer to the top edge of the screen", []));
        }
        if (keys.Length > 0)
        {
            Ways.Children.Add(Line("\uE765", settings.EdgeReveal ? "Or press" : "Press", keys));
        }
        if (Ways.Children.Count == 0)
        {
            Ways.Children.Add(Line("\uE8B7", "Click Tack's icon in the tray", []));
        }
    }

    /// <summary>One way down: its icon, its words, and the keys to press as keycaps.</summary>
    StackPanel Line(string glyph, string words, string[] keys)
    {
        var line = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        line.Children.Add(new FontIcon { Glyph = glyph, Style = Look("WelcomeWayIcon") });
        line.Children.Add(new TextBlock { Text = words, Style = Look("WelcomeWay") });
        var caps = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5, Margin = new Thickness(2, 0, 0, 0) };
        foreach (var key in keys)
        {
            caps.Children.Add(new Border
            {
                Style = Look("WelcomeKey"),
                Child = new Border
                {
                    Style = Look("WelcomeKeyTop"),
                    Child = new TextBlock { Text = key, Style = Look("WelcomeKeyText") },
                },
            });
        }
        line.Children.Add(caps);
        return line;
    }

    Style Look(string key) => (Style)Resources[key];
}
