using CoreVirtualKeyStates = Windows.UI.Core.CoreVirtualKeyStates;
using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Tack.Core.Diagnostics;
using Tack.Core.Settings;
using Tack.Link;
using Tack.Link.FromSettings;
using Tack.Link.FromTack;
using Tack.Settings.Connection;
using Tack.Windows.Windowing;
using Windows.System;

namespace Tack.Settings;

/// <summary>
/// The Settings window: one window, two pages switched in place as Windows
/// Settings does, the list of groups and the phone page. Every change applies
/// at once in Tack (<see cref="RemoteSettings"/>); there is no Save. While it
/// has the keyboard focus it holds the board down, so a change shows live.
/// Closing it, with Esc or its close button, closes Settings: the program
/// quits, and Tack starts it again the next time. Alt+Left goes back from the
/// phone page. UI thread only.
/// </summary>
public sealed partial class SettingsWindow : Window
{
    const string Activity = "Tack.Settings.Announcement";

    static readonly List<string> ListCrumbs = ["Settings"];
    static readonly List<string> PhoneCrumbs = ["Settings", "Use on your phone"];

    readonly TackSession _session;
    readonly RemoteSettings _settings;
    readonly SettingsContext _context;
    readonly ISettingsSection[] _sections;
    bool _loaded;
    bool _active;
    BoardMonitor? _monitor;
    int _placedFor;
    string? _wanted;

    /// <param name="session">Tack: the settings, the phone board and updates, which the sections show and render again when they change.</param>
    internal SettingsWindow(TackSession session)
    {
        (_session, _settings) = (session, session.Settings);
        InitializeComponent();
        Handle = WinRT.Interop.WindowNative.GetWindowHandle(this);
        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "Tack.ico"));
        AppWindow.TitleBar.PreferredTheme = TitleBarTheme.UseDefaultAppMode;
        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsResizable = false;
            presenter.IsMaximizable = false;
            presenter.IsMinimizable = false;
        }
        _context = new SettingsContext(_settings, session.Version, session.FromStore, Root, DispatcherQueue, Go, () => PhoneScroll.Visibility == Visibility.Visible, FocusTop, Announce);
        _sections = [WelcomeCard, BoardSection, SnipsSection, AppearanceSection, ShortcutsSection, PhoneCardSection, StartupSection, UpdatesSection, PhonePage];
        foreach (var section in _sections)
        {
            section.Start(_context);
        }
        PhoneCardSection.Use(session.Phone);
        PhonePage.Use(session.Phone);
        UpdatesSection.Use(session.Updater);
        Render();
        _settings.Changed += Render;
        session.Phone.Changed += RenderPhone;
        session.Updater.StatusChanged += UpdatesSection.ShowStatus;
        session.ShowAsked += ShowAgain;
        session.CloseAsked += Close;
        Activated += OnActivated;
        Closed += OnClosed;
        Root.KeyDown += OnKeyDown;
        Root.Loaded += OnLoaded;
        Crumbs.ItemClicked += (_, e) =>
        {
            if (e.Index == 0 && PhoneScroll.Visibility == Visibility.Visible)
            {
                ToList();
            }
        };
        ListScroll.ViewChanged += (_, _) => SyncHead();
        PhoneScroll.ViewChanged += (_, _) => SyncHead();
    }

    /// <summary>The window's handle, for placing it.</summary>
    public nint Handle { get; }

    /// <summary>Every place a link can go, for pictures of each: "top", each group of the list in order, and "phone".</summary>
    internal IEnumerable<string> PageIds =>
        ["top", .. _sections.Where(s => s is not Pages.PhonePage and not Sections.WelcomeCard && s.Id != SettingsRoute.PhoneId).Select(s => s.Id), SettingsRoute.PhoneId];

    /// <summary>
    /// Shows the window for the first time at <paramref name="page"/> (null
    /// for the top of the list), under the board, with the keyboard focus or
    /// <paramref name="quietly"/> without it.
    /// </summary>
    internal void Open(string? page, bool quietly)
    {
        Place(_session.Monitor);
        if (quietly)
        {
            AppWindow.Show(activateWindow: false);
        }
        else
        {
            Activate();
        }
        Go(page);
    }

    /// <summary>
    /// Tack was asked for Settings while it is open. Quietly, it stays where it
    /// is and flashes its taskbar button, as Tack 0.2 asked for attention;
    /// otherwise it moves under the board again, comes to the front (Tack let
    /// it) and goes to the page, if one was named.
    /// </summary>
    void ShowAgain(ShowPage show)
    {
        DevTrace.Write($"settings: Tack shows {show.Page ?? "it"}{(show.Quietly ? " quietly" : "")}");
        if (show.Quietly)
        {
            Attention.Ask(Handle);
            return;
        }
        Place(show.Monitor);
        Activate();
        if (show.Page is not null)
        {
            Go(show.Page);
        }
    }

    /// <summary>
    /// Goes where <paramref name="id"/> names (<see cref="SettingsRoute"/>): the
    /// phone page, a group of the list scrolled to the top, or the top of the
    /// list. The keyboard focus follows only while the window has it, so one
    /// that opened by itself never takes the keyboard from another app.
    /// </summary>
    internal void Go(string? id)
    {
        if (!_loaded)
        {
            _wanted = id;
            return;
        }
        Show(SettingsRoute.Of(id));
    }

    /// <summary>Back from the phone page to the list, at the card it was opened from.</summary>
    void ToList() => Show(new SettingsRoute(false, SettingsRoute.PhoneId));

    void Show(SettingsRoute route)
    {
        var phone = route.Phone;
        ListScroll.Visibility = phone ? Visibility.Collapsed : Visibility.Visible;
        PhoneScroll.Visibility = phone ? Visibility.Visible : Visibility.Collapsed;
        Crumbs.ItemsSource = phone ? PhoneCrumbs : ListCrumbs;
        FrameworkElement? target = phone ? PhonePage : Array.Find(_sections, s => s.Id == route.Section) as FrameworkElement;
        if (phone)
        {
            PhoneScroll.ChangeView(null, 0, null, disableAnimation: true);
        }
        else if (target is not null)
        {
            Root.UpdateLayout();
            var top = target.TransformToVisual(List).TransformPoint(default).Y;
            // A little air above the heading, as at the top of the list.
            ListScroll.ChangeView(null, Math.Max(0, top - 4), null, disableAnimation: true);
        }
        else
        {
            ListScroll.ChangeView(null, 0, null, disableAnimation: true);
        }
        SyncHead();
        if (_active && target is not null && FocusManager.FindFirstFocusableElement(target) is Control first)
        {
            first.Focus(FocusState.Programmatic);
        }
    }

    void OnLoaded(object sender, RoutedEventArgs e)
    {
        _loaded = true;
        Go(_wanted);
    }

    void Render()
    {
        var settings = _settings.Current;
        if (_monitor is { } monitor && settings.BoardSize != _placedFor)
        {
            // The board grew or shrank under it: the window moves to stay clear of it, up or down only.
            Place(monitor);
        }
        foreach (var section in _sections)
        {
            section.Render(settings);
        }
    }

    /// <summary>The phone board changed by itself (NetBird, serving, a device asking): only its card and page show that.</summary>
    void RenderPhone()
    {
        var settings = _settings.Current;
        ((ISettingsSection)PhoneCardSection).Render(settings);
        ((ISettingsSection)PhonePage).Render(settings);
    }

    /// <summary>Under the board on <paramref name="monitor"/>, clear of it at the size it is drawn at now.</summary>
    void Place(BoardMonitor monitor)
    {
        (_monitor, _placedFor) = (monitor, _settings.Current.BoardSize);
        SettingsPlacer.Place(this, Handle, monitor, _placedFor);
    }

    /// <summary>The settings hold: the board stays down while this window has the keyboard focus.</summary>
    void OnActivated(object sender, WindowActivatedEventArgs args)
    {
        _active = args.WindowActivationState != WindowActivationState.Deactivated;
        if (!_active)
        {
            _context.RaiseLeaving();
        }
        _session.Link.Send(new HoldBoard(_active));
    }

    /// <summary>Closed, by the person or because Tack asked or went: Settings quits after it.</summary>
    void OnClosed(object sender, WindowEventArgs args)
    {
        _settings.Changed -= Render;
        _session.Phone.Changed -= RenderPhone;
        _session.Updater.StatusChanged -= UpdatesSection.ShowStatus;
        _session.ShowAsked -= ShowAgain;
        _session.CloseAsked -= Close;
        Leave();
    }

    void Leave()
    {
        _active = false;
        _context.RaiseLeaving();
        // Closed while a shortcut was listening: the shortcuts come back. Tack
        // does both when the pipe closes too, however Settings ends.
        _settings.PauseShortcuts(false);
        _session.Link.Send(new HoldBoard(false));
    }

    void OnKeyDown(object sender, KeyRoutedEventArgs e)
    {
        var alt = InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Menu).HasFlag(CoreVirtualKeyStates.Down);
        if (e.Key == VirtualKey.Escape && !alt)
        {
            e.Handled = true;
            Close();
        }
        else if (e.Key == VirtualKey.Left && alt && PhoneScroll.Visibility == Visibility.Visible)
        {
            e.Handled = true;
            ToList();
        }
    }

    /// <summary>A hairline under the title once something is scrolled beneath it.</summary>
    void SyncHead()
    {
        var scroll = PhoneScroll.Visibility == Visibility.Visible ? PhoneScroll : ListScroll;
        HeadLine.Opacity = scroll.VerticalOffset > 0 ? 1 : 0;
    }

    void FocusTop()
    {
        var page = PhoneScroll.Visibility == Visibility.Visible ? (DependencyObject)PhonePage : List;
        if (FocusManager.FindFirstFocusableElement(page) is Control first)
        {
            first.Focus(FocusState.Programmatic);
        }
    }

    void Announce(string text)
    {
        Live.Text = text;
        var peer = FrameworkElementAutomationPeer.FromElement(Live) ?? FrameworkElementAutomationPeer.CreatePeerForElement(Live);
        peer?.RaiseNotificationEvent(AutomationNotificationKind.Other, AutomationNotificationProcessing.MostRecent, text, Activity);
    }
}
