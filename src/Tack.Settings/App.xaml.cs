using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Tack.Core;
using Tack.Core.Diagnostics;
using Tack.Settings.Connection;

namespace Tack.Settings;

/// <summary>
/// Settings, a program of its own. It connects to its Tack and opens the
/// Settings window at the page it was started with; when the window closes,
/// or Tack goes, it quits, so it holds no memory between opens. Without a
/// Tack to connect to, it says so and offers to start one.
/// </summary>
public partial class App : Application
{
    /// <summary>A running Tack's pipe is there at once; this is only for one that is busy.</summary>
    static readonly TimeSpan s_tackWait = TimeSpan.FromSeconds(2);

    readonly AppIdentity _identity;
    readonly string? _page;
    readonly bool _quietly;
    bool _open;

    /// <param name="page">Where to open (<see cref="Core.Settings.SettingsRoute"/>); null for the top of the list.</param>
    /// <param name="quietly">Without taking the keyboard: a device asking to use the board.</param>
    public App(AppIdentity identity, string? page, bool quietly)
    {
        (_identity, _page, _quietly) = (identity, page, quietly);
        InitializeComponent();
        // The program ends when Settings closes, not when a window does: the
        // "Tack isn't running" window gives way to Settings without ending it.
        DispatcherShutdownMode = DispatcherShutdownMode.OnExplicitShutdown;
        UnhandledException += (_, e) => DevTrace.Write($"unhandled on the UI thread: {e.Exception}");
    }

    protected override async void OnLaunched(LaunchActivatedEventArgs args)
    {
        var ui = DispatcherQueue.GetForCurrentThread();
        var (link, mismatch) = await TackLink.ConnectAsync(_identity.LinkName, s_tackWait, ui);
        if (link is not null)
        {
            Open(link, ui);
            return;
        }
        var waiting = new NoTackWindow(_identity.LinkName, mismatch is not null);
        waiting.Connected += started =>
        {
            Open(started, ui);
            waiting.Close();
        };
        waiting.Closed += (_, _) =>
        {
            if (!_open)
            {
                Exit();
            }
        };
        waiting.Activate();
    }

    void Open(TackLink link, DispatcherQueue ui)
    {
        _open = true;
        var window = new SettingsWindow(new TackSession(link));
        window.Closed += (_, _) => Exit();
        window.Open(_page ?? DevSettingsShot.Page, _quietly);
        TraceFirstFrame();
        DevSettingsShot.Start(window, ui);
    }

    /// <summary>Development builds: how long from the process starting to the window's first frame, for measuring.</summary>
    [System.Diagnostics.Conditional("DEBUG")]
    static void TraceFirstFrame()
    {
        void Rendered(object? sender, object e)
        {
            Microsoft.UI.Xaml.Media.CompositionTarget.Rendering -= Rendered;
            var since = DateTime.Now - System.Diagnostics.Process.GetCurrentProcess().StartTime;
            DevTrace.Write($"settings: first frame {since.TotalMilliseconds:F0} ms after the process started");
        }
        Microsoft.UI.Xaml.Media.CompositionTarget.Rendering += Rendered;
    }
}
