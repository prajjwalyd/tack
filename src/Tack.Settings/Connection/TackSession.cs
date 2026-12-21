using Tack.Link;
using Tack.Link.FromTack;

namespace Tack.Settings.Connection;

/// <summary>
/// Everything Settings has of Tack once connected: the settings, the phone
/// board and updates, each kept up to date from the link, and word of Tack
/// asking Settings to show a page or to close. UI thread.
/// </summary>
sealed class TackSession
{
    public TackSession(TackLink link)
    {
        Link = link;
        // The phone first: it takes the phone board from a settings change
        // before the settings tell the window, which renders the phone card too.
        Phone = new RemotePhone(link);
        Settings = new RemoteSettings(link);
        Updater = new RemoteUpdater(link);
        link.Received += message =>
        {
            switch (message)
            {
                case ShowPage show:
                    ShowAsked?.Invoke(show);
                    break;
                case CloseSettings:
                    CloseAsked?.Invoke();
                    break;
            }
        };
        link.Closed += () => CloseAsked?.Invoke();
        link.Start();
    }

    public TackLink Link { get; }

    public RemoteSettings Settings { get; }

    public RemotePhone Phone { get; }

    public RemoteUpdater Updater { get; }

    /// <summary>Tack's version, as "0.3.1".</summary>
    public string Version => Link.First.Version;

    /// <summary>Tack is the Store build, which the Store updates.</summary>
    public bool FromStore => Link.First.FromStore;

    /// <summary>Where the board was when Settings connected.</summary>
    public BoardMonitor Monitor => Link.First.Monitor;

    /// <summary>Settings was opened again while open: show this page.</summary>
    public event Action<ShowPage>? ShowAsked;

    /// <summary>Tack quit, asked Settings to close, or went away: Settings closes.</summary>
    public event Action? CloseAsked;
}
