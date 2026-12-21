using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Tack.Core.Phone;
using Tack.Core.Settings;
using Tack.Settings.Connection;
using Tack.Windows.Display;

namespace Tack.Settings.Sections;

/// <summary>
/// Phone: a group of its own, one card, Use on your phone. It says how the phone
/// link stands (<see cref="PhoneWords.Card"/>), with a dot by tone, and holds
/// one button that opens the phone page, where the switch, the code and the
/// allowed devices are. A change of its line is said aloud while the list shows.
/// </summary>
public sealed partial class PhoneCard : UserControl, ISettingsSection
{
    SettingsContext? _context;
    RemotePhone? _link;
    PhoneSettings? _saved;
    string? _shown;

    public PhoneCard()
    {
        InitializeComponent();
        // A phone beside a PC, or on a PC whose icon font predates it, a phone beside a screen.
        Icon.Glyph = IconFont.Has('\uF6C6') ? "\uF6C6" : "\uE8CC";
        Show(PhoneWords.Card(null));
    }

    public string Id => SettingsRoute.PhoneId;

    void ISettingsSection.Start(SettingsContext context)
    {
        _context = context;
        Open.Click += (_, _) => context.Go(SettingsRoute.PhoneId);
    }

    void ISettingsSection.Render(TackSettings settings)
    {
        _saved = settings.Phone;
        Refresh();
    }

    /// <summary>
    /// Shows what <paramref name="link"/> tells from now on, rather than the
    /// saved settings alone. The window renders again on its changes.
    /// </summary>
    internal void Use(RemotePhone link)
    {
        _link = link;
        Refresh();
    }

    void Refresh()
    {
        if (_saved is null)
        {
            return;
        }
        var card = PhoneWords.Card(_link?.State(_saved) ?? PhoneState.Saved(_saved));
        Show(card);
        // Said only while the list shows: the phone page speaks for itself.
        if (_shown is not null && _shown != card.Status && _context is { OnPhonePage: false })
        {
            _context.Announce(PhoneWords.CardAnnouncement(card));
        }
        _shown = card.Status;
    }

    void Show(PhoneCardView card)
    {
        Status.Text = card.Status;
        OkDot.Visibility = Seen(card.Tone == PhoneTone.Ok);
        AttentionDot.Visibility = Seen(card.Tone == PhoneTone.Attention);
        WarnDot.Visibility = Seen(card.Tone == PhoneTone.Warn);
        if (Open.Content as string != card.Button)
        {
            Open.Content = card.Button;
            Open.Style = XamlStyles.App(card.Accent ? "AccentButtonStyle" : "DefaultButtonStyle");
        }
        AutomationProperties.SetHelpText(Open, card.Status);
    }

    static Visibility Seen(bool shown) => shown ? Visibility.Visible : Visibility.Collapsed;
}
