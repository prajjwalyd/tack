using System.ComponentModel;
using System.Diagnostics;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Tack.Core;
using Tack.Core.Diagnostics;
using Tack.Link;
using Tack.Settings.Connection;
using Tack.Windows.Windowing;
using Windows.Graphics;

namespace Tack.Settings;

/// <summary>
/// What Settings shows when there is no Tack to change: it says so plainly
/// and offers to start Tack, then opens once Tack answers. Settings changes
/// nothing itself, so without Tack it has nothing to show. Also says when the
/// Tack running is another version, which only a restart of Tack mends.
/// </summary>
sealed partial class NoTackWindow : Window
{
    /// <summary>A Tack just started makes its pipe within a second or two; a slow PC gets longer.</summary>
    static readonly TimeSpan s_startWait = TimeSpan.FromSeconds(15);

    readonly string _linkName;
    readonly TextBlock _heading = new() { Style = XamlStyles.App("SubtitleTextBlockStyle") };
    readonly TextBlock _text = new() { TextWrapping = TextWrapping.Wrap };
    readonly Button _start = new() { Content = "Start Tack", Style = XamlStyles.App("AccentButtonStyle") };

    /// <param name="linkName">The pipe of the Tack this Settings belongs to.</param>
    /// <param name="mismatch">Tack is running, but speaks another protocol.</param>
    public NoTackWindow(string linkName, bool mismatch)
    {
        _linkName = linkName;
        Title = "Tack settings";
        SystemBackdrop = new MicaBackdrop();
        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "Tack.ico"));
        AppWindow.TitleBar.PreferredTheme = TitleBarTheme.UseDefaultAppMode;
        var close = new Button { Content = "Close" };
        close.Click += (_, _) => Close();
        _start.Click += (_, _) => _ = StartTackAsync();
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        if (!mismatch)
        {
            buttons.Children.Add(_start);
        }
        buttons.Children.Add(close);
        var page = new StackPanel { Padding = new Thickness(24), Spacing = 12 };
        page.Children.Add(_heading);
        page.Children.Add(_text);
        page.Children.Add(buttons);
        Content = page;
        if (mismatch)
        {
            Say("Tack needs a restart", "This Settings belongs to another version of Tack than the one running. Quit Tack from its icon in the tray and start it again.");
        }
        else
        {
            Say("Tack isn't running", "Settings changes how Tack works, so Tack has to be running. Start it, and Settings opens.");
        }
        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsResizable = false;
            presenter.IsMaximizable = false;
            presenter.IsMinimizable = false;
        }
        Size(460, 210);
    }

    /// <summary>Tack started and answered: Settings opens with this link. UI thread.</summary>
    public event Action<TackLink>? Connected;

    async Task StartTackAsync()
    {
        _start.IsEnabled = false;
        Say("Starting Tack…", "Settings opens as soon as Tack is ready");
        if (!StartTack())
        {
            Failed();
            return;
        }
        var ui = DispatcherQueue.GetForCurrentThread();
        var (link, _) = await TackLink.ConnectAsync(_linkName, s_startWait, ui);
        if (link is null)
        {
            Failed();
            return;
        }
        Connected?.Invoke(link);
    }

    /// <summary>Quietly: this Settings opens once Tack answers, so Tack need not open one.</summary>
    static bool StartTack()
    {
        if (SettingsLaunch.Find(AppContext.BaseDirectory, SettingsLaunch.TackExeName, "Tack.Settings", "Tack", File.Exists) is not { } exe)
        {
            DevTrace.Write("settings: no Tack.exe beside Settings");
            return false;
        }
        try
        {
            using var started = Process.Start(new ProcessStartInfo(exe, QuietStart.Argument) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(exe) });
            return started is not null;
        }
        catch (Win32Exception e)
        {
            DevTrace.Write($"settings: could not start Tack: {e.Message}");
            return false;
        }
    }

    void Failed()
    {
        Say("Tack didn't start", "Start Tack from the Start menu, then open Settings from its icon in the tray");
        _start.IsEnabled = true;
    }

    void Say(string heading, string text) => (_heading.Text, _text.Text) = (heading, text);

    /// <summary>Sizes the window in logical px and centres it on the primary monitor's work area.</summary>
    void Size(int width, int height)
    {
        var scale = WindowScale.Of(WinRT.Interop.WindowNative.GetWindowHandle(this));
        var size = new SizeInt32((int)Math.Round(width * scale), (int)Math.Round(height * scale));
        var work = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary).WorkArea;
        AppWindow.MoveAndResize(new RectInt32(work.X + ((work.Width - size.Width) / 2), work.Y + ((work.Height - size.Height) / 2), size.Width, size.Height));
    }
}
