using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Tack.Core.Diagnostics;
using Tack.Windows.Imaging;
using Tack.Windows.Windowing;

namespace Tack.Settings;

/// <summary>
/// Development builds only: opens Settings on a chosen section and, if asked,
/// saves a picture of it, so its look can be checked without the tray. The picture is the window alone, title bar and all, drawn by the
/// window itself into memory, never a grab of the screen, so nothing else on
/// screen can end up in it.
/// </summary>
/// <remarks>
/// TACK_DEBUG_SETTINGS=&lt;section&gt; opens it there ("top" for the top of the
/// list, "phone" for the phone page, "all" for a picture of each in turn). TACK_DEBUG_SETTINGS_SHOT=&lt;file&gt; also
/// writes a PNG of it there once it has settled, and
/// TACK_DEBUG_SETTINGS_THEME=light or dark draws it in that theme
/// (scripts/dev/settings-shot.ps1 sets them and starts this program beside a
/// development Tack).
/// </remarks>
static class DevSettingsShot
{
    static readonly TimeSpan Settle = TimeSpan.FromMilliseconds(1200);
    static readonly TimeSpan Retry = TimeSpan.FromMilliseconds(500);

    static DispatcherQueueTimer? s_timer;

    /// <summary>The section TACK_DEBUG_SETTINGS names, when no page was asked for; null for the top, and always in a release build.</summary>
    public static string? Page
    {
        get
        {
#if DEBUG
            return Environment.GetEnvironmentVariable("TACK_DEBUG_SETTINGS") is { Length: > 0 } section and not ("top" or "all") ? section : null;
#else
            return null;
#endif
        }
    }

    [System.Diagnostics.Conditional("DEBUG")]
    public static void Start(SettingsWindow window, DispatcherQueue ui)
    {
        if (Environment.GetEnvironmentVariable("TACK_DEBUG_SETTINGS") is not { Length: > 0 })
        {
            return;
        }
        if (window.Content is FrameworkElement content && Environment.GetEnvironmentVariable("TACK_DEBUG_SETTINGS_THEME") is { } theme)
        {
            content.RequestedTheme = theme switch
            {
                "dark" => ElementTheme.Dark,
                "light" => ElementTheme.Light,
                _ => ElementTheme.Default,
            };
        }
        if (Environment.GetEnvironmentVariable("TACK_DEBUG_SETTINGS_SHOT") is not { Length: > 0 } file)
        {
            return;
        }
        s_timer = ui.CreateTimer();
        s_timer.Interval = Settle;
        s_timer.IsRepeating = false;
        s_timer.Tick += async (_, _) =>
        {
            try
            {
                if (Environment.GetEnvironmentVariable("TACK_DEBUG_SETTINGS") == "all")
                {
                    await SaveEveryAsync(window, file);
                }
                else
                {
                    await SaveAsync(window, file);
                }
            }
            catch (Exception e)
            {
                DevTrace.Write($"settings picture failed: {e}");
            }
        };
        s_timer.Start();
    }

    /// <summary>
    /// TACK_DEBUG_SETTINGS=all: a picture of the top, of each group and of the
    /// phone page, one after another in the one window, as
    /// "&lt;file&gt;-&lt;id&gt;.png", so a whole set takes one start; the file itself is written last.
    /// </summary>
    static async Task SaveEveryAsync(SettingsWindow window, string file)
    {
        var stem = Path.Combine(Path.GetDirectoryName(file)!, Path.GetFileNameWithoutExtension(file));
        foreach (var id in window.PageIds)
        {
            window.Go(id == "top" ? null : id);
            await Task.Delay(Retry);
            await SaveAsync(window, $"{stem}-{id}.png");
        }
        window.Go(null);
        await Task.Delay(Retry);
        await SaveAsync(window, file);
    }

    static async Task SaveAsync(SettingsWindow? window, string file)
    {
        // The window's first frame can still be on its way: a black picture is taken again.
        for (var attempt = 0; attempt < 5; attempt++)
        {
            if (window is null)
            {
                break;
            }
            if (WindowPicture.Of(window.Handle) is { } picture && !Blank(picture))
            {
                await File.WriteAllBytesAsync(file, await PictureEncoder.PngAsync(picture));
                var (at, size) = (window.AppWindow.Position, window.AppWindow.Size);
                DevTrace.Write($"settings picture: {file}, window at {at.X},{at.Y} size {size.Width}x{size.Height}");
                return;
            }
            await Task.Delay(Retry);
        }
        DevTrace.Write("settings picture: the window is not open or not drawn");
    }

    /// <summary>
    /// Nothing drawn: the window's middle row is black from edge to edge. One
    /// pixel is not enough: the phone page's QR code sits in the middle.
    /// </summary>
    static bool Blank(Picture picture)
    {
        var row = picture.Height / 2 * picture.Width * 4;
        for (var x = 0; x < picture.Width; x++)
        {
            var at = row + (x * 4);
            if (picture.Bgra[at] != 0 || picture.Bgra[at + 1] != 0 || picture.Bgra[at + 2] != 0)
            {
                return false;
            }
        }
        return true;
    }
}
