using Tack.Core.Phone;
using Tack.Core.Updates;
using Tack.Link;
using Tack.Link.FromTack;
using Tack.Windows.Startup;

namespace Tack.Services.Link;

/// <summary>What Settings is sent, read from the services as they stand. UI thread.</summary>
static class SettingsViews
{
    public static SettingsView View(SettingsChanges settings) =>
        new(settings.Current, settings.Autostart, settings.Shortcuts, settings.AutostartBlock);

    public static Snapshot Snapshot(SettingsChanges settings, IPhoneLink phone, IUpdater updater, AppState state) =>
        new(LinkProtocol.Version, BuildInfo.Version, View(settings), phone.State(settings.Current.Phone), updater.Status, Monitor(state), TackPackage.Packaged);

    /// <summary>The monitor the board is down on, or will come down on: under the pointer, as a reveal picks it.</summary>
    public static BoardMonitor Monitor(AppState state)
    {
        (int X, int Y)? shownAt;
        lock (state.Gate)
        {
            shownAt = state.View.Shown ? (state.View.WindowPos.X, state.View.WindowPos.Y) : null;
        }
        var on = shownAt is var (x, y) ? Placement.At(x, y) : Placement.UnderPointer();
        return new BoardMonitor(on.Position.X, on.Position.Y, on.Size.W, on.Size.H, on.Scale);
    }
}
