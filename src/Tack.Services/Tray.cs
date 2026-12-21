using Tack.Core;
using Tack.Core.Reveal;
using Tack.Core.Settings;
using Tack.Core.Updates;
using Tack.Windows.Host;
using Tack.Windows.Screenshots;
using Tack.Windows.Shell;
using Tack.Windows.Startup;

namespace Tack.Services;

/// <summary>
/// The notification area icon and its menu. A left click shows or hides the
/// board. The menu's switches are settings, changed through
/// <see cref="SettingsChanges"/> as Settings changes them, so the two always
/// agree; the menu is built afresh each time it opens. A shortcut another app
/// has gets a line of its own, which opens Settings at the shortcuts.
/// </summary>
public sealed class Tray : IDisposable
{
    readonly HostWindow _host;
    readonly Reveal _reveal;
    readonly Unpinning _unpinning;
    readonly SettingsChanges _settings;
    readonly IUpdater _updater;
    readonly Action<string?> _openSettings;
    readonly Action _quit;
    readonly TrayIcon _icon;

    /// <param name="updater">Updates: the updates item names a version that is ready, and checks.</param>
    /// <param name="openSettings">Opens Settings, at a section ("shortcuts", "phone", "updates", "startup") or at its top for null.</param>
    public Tray(
        HostWindow host, AppIdentity identity, Reveal reveal, Unpinning unpinning, SettingsChanges settings,
        IUpdater updater, Action<string?> openSettings, Action quit)
    {
        (_host, _reveal, _unpinning, _settings, _updater, _openSettings, _quit) =
            (host, reveal, unpinning, settings, updater, openSettings, quit);
        _icon = new TrayIcon(host, identity.DisplayName, Path.Combine(AppContext.BaseDirectory, "Assets", "Tack.ico"));
        _icon.Clicked += () => reveal.Toggle(RevealReason.Tray);
        _icon.MenuRequested += ShowMenu;
    }

    void ShowMenu((int X, int Y) at)
    {
        var settings = _settings.Current;
        var autostart = _settings.Autostart;
        // The shortcut sits in the menu's accelerator column, as text: Tack registers it itself.
        var show = settings.ToggleChord() is { } chord ? $"Show board\t{chord}" : "Show board";
        List<MenuItem> items =
        [
            new MenuItem(show, () => _reveal.Show(RevealReason.Tray)),
            new MenuItem("Use on your phone…", () => _openSettings("phone")),
            MenuItem.Separator,
            new MenuItem("Clear board", _unpinning.Clear),
            new MenuItem("Open Screenshots folder", () => ShellLauncher.Open(ScreenshotsFolder.Find())),
        ];
        // Right under "Open Screenshots folder", so it is seen.
        foreach (var taken in _settings.ShortcutsInUse)
        {
            items.Add(new MenuItem($"{taken} is in use by another app — Change…", () => _openSettings("shortcuts")));
        }
        items.AddRange(
        [
            MenuItem.Separator,
            new MenuItem("Settings…", () => _openSettings(null)),
            new MenuItem("Reveal at top edge", () => _settings.SetEdgeReveal(!settings.EdgeReveal), Checked: settings.EdgeReveal),
            new MenuItem("Sound", () => _settings.SetSound(!settings.Sound), Checked: settings.Sound),
            // Turned off in Windows, only Windows turns it on again: Settings at Startup says where.
            _settings.AutostartBlock == AutostartBlock.None
                ? new MenuItem("Start with Windows", () => _settings.SetAutostart(!autostart), Checked: autostart)
                : new MenuItem("Start with Windows", () => _openSettings("startup")),
            new MenuItem("Shortcuts…", () => _openSettings("shortcuts")),
        ]);
        // The Store updates the Store build.
        if (!TackPackage.Packaged)
        {
            items.Add(new MenuItem(UpdateWords.TrayLabel(_updater.Status), OpenUpdates));
        }
        items.AddRange([MenuItem.Separator, new MenuItem("Quit Tack", _quit)]);
        PopupMenu.ShowAt(_host.Handle, at, items);
    }

    /// <summary>
    /// Opens Settings at Updates. With a version ready, that is where to
    /// install it; otherwise Tack looks now, and Settings shows the answer.
    /// </summary>
    void OpenUpdates()
    {
        _openSettings("updates");
        if (_updater.Status.State != UpdatePhase.Available)
        {
            // The check ends in a status, never an exception, and Settings hears it.
            _ = _updater.CheckAsync();
        }
    }

    public void Dispose() => _icon.Dispose();
}
