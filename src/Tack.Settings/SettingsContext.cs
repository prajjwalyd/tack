using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Tack.Settings.Connection;

namespace Tack.Settings;

/// <summary>
/// What the Settings window hands each of its sections: the settings, which
/// every change goes through to Tack, the way to another page or group, the window's spoken
/// status line, and word of the window losing the focus or closing. Every
/// member is for the UI thread.
/// </summary>
sealed class SettingsContext
{
    readonly Action<string> _go;
    readonly Func<bool> _onPhonePage;
    readonly Action _focusTop;
    readonly Action<string> _announce;

    public SettingsContext(
        RemoteSettings settings, string version, bool fromStore, FrameworkElement root, DispatcherQueue ui,
        Action<string> go, Func<bool> onPhonePage, Action focusTop, Action<string> announce)
    {
        (Settings, Version, FromStore, Root, Ui) = (settings, version, fromStore, root, ui);
        (_go, _onPhonePage, _focusTop, _announce) = (go, onPhonePage, focusTop, announce);
    }

    /// <summary>Reads the settings, Start with Windows and the shortcuts, and asks Tack to change them.</summary>
    public RemoteSettings Settings { get; }

    /// <summary>The window's content: for a part that must hear every key and click first (the shortcut field).</summary>
    public FrameworkElement Root { get; }

    /// <summary>The UI thread, for timers and for work that comes back from elsewhere.</summary>
    public DispatcherQueue Ui { get; }

    /// <summary>The running Tack's version, as "0.3.0".</summary>
    public string Version { get; }

    /// <summary>Tack is the Store build, which the Store updates: no updates of its own to show.</summary>
    public bool FromStore { get; }

    /// <summary>Whether the phone page is showing rather than the list.</summary>
    public bool OnPhonePage => _onPhonePage();

    /// <summary>The window lost the keyboard focus or is closing: anything listening stops, anything paused is given back.</summary>
    public event Action? Leaving;

    /// <summary>Goes where an id names, as a link would: "phone" is the phone page, any other id a group of the list.</summary>
    public void Go(string id) => _go(id);

    /// <summary>Moves the keyboard focus to the top of the page showing (its first control), as when the focused control goes away.</summary>
    public void FocusTop() => _focusTop();

    /// <summary>Says <paramref name="text"/> to a screen reader, politely, without moving anything on screen.</summary>
    public void Announce(string text) => _announce(text);

    internal void RaiseLeaving() => Leaving?.Invoke();
}
