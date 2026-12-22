using Tack.Core.Appearance;
using Tack.Core.Reveal;
using Tack.Core.Settings;
using Tack.Core.Shortcuts;
using Tack.Link;
using Tack.Link.FromSettings;
using Tack.Link.FromTack;

namespace Tack.Settings.Connection;

/// <summary>
/// The settings as Settings sees them: they live in Tack, which is the only
/// one that changes or saves them. Each change is asked of Tack, which applies
/// it, saves board.json and sends the settings back; only then do they change
/// here, through <see cref="Changed"/>, so Settings never shows what Tack did
/// not keep. Changes made elsewhere (the tray) arrive the same way. UI thread.
/// </summary>
sealed class RemoteSettings
{
    readonly TackLink _link;
    SettingsView _view;

    public RemoteSettings(TackLink link)
    {
        (_link, _view) = (link, link.First.Settings);
        link.Received += message =>
        {
            if (message is SettingsChanged changed)
            {
                _view = changed.Settings;
                Changed?.Invoke();
            }
        };
    }

    /// <summary>Something Settings shows changed: a setting, Start with Windows or how the shortcuts registered.</summary>
    public event Action? Changed;

    /// <summary>The settings as Tack last sent them.</summary>
    public TackSettings Current => _view.Settings;

    /// <summary>Whether Tack starts with Windows: Tack reads the Run key (the Store build's startup task), not board.json.</summary>
    public bool Autostart => _view.Autostart;

    /// <summary>Why Start with Windows is off and Tack may not turn it on, if it is.</summary>
    public AutostartBlock AutostartBlock => _view.AutostartBlock;

    /// <summary>The shortcuts and how registering them went.</summary>
    public ShortcutPair Shortcuts => _view.Shortcuts;

    public void SetSound(bool on) => Switch(SettingSwitch.Sound, on);

    public void SetEdgeReveal(bool on) => Switch(SettingSwitch.EdgeReveal, on);

    public void SetPinCopies(bool on) => Switch(SettingSwitch.PinCopies, on);

    public void SetFlight(bool on) => Switch(SettingSwitch.Flight, on);

    public void SetSlide(bool on) => Switch(SettingSwitch.Slide, on);

    /// <summary>The welcome has been shown: Tack never asks for it again.</summary>
    public void WelcomeShown() => Switch(SettingSwitch.Welcome, false);

    public void SetUpdatesCheck(bool on) => Switch(SettingSwitch.UpdatesCheck, on);

    public void SetPhoneOn(bool on) => Switch(SettingSwitch.Phone, on);

    public void SetAutostart(bool on) => Switch(SettingSwitch.Autostart, on);

    public void SetReveal(RevealSpeed speed) => _link.Send(new SetSpeed(speed));

    /// <summary>How big the board is drawn, a percentage; Tack snaps it to a size there is.</summary>
    public void SetBoardSize(int percent) => _link.Send(new SetBoardSize(percent));

    public void SetFelt(Felt felt) => _link.Send(new SetFelt(felt));

    public void SetFrame(Frame frame) => _link.Send(new SetFrame(frame));

    public void SetPaper(NotePaper paper) => _link.Send(new SetPaper(paper));

    /// <summary>The board colour, the frame and the note paper back to the way Tack started.</summary>
    public void ResetAppearance() => _link.Send(new ResetAppearance());

    /// <summary>Removes an allowed device: it has to ask again.</summary>
    public void ForgetDevice(string key) => _link.Send(new ForgetDevice(key));

    /// <summary>
    /// Asks Tack for both shortcuts ("Win+Alt+S"; empty turns one off). Tack
    /// keeps them only if both are valid and free, and says how each fared;
    /// if Tack is gone, the shortcuts as they were.
    /// </summary>
    public async Task<ShortcutPair> SetShortcutsAsync(string toggle, string pin) =>
        (await _link.AskAsync<ShortcutsAnswer>(ask => new SetShortcuts(ask, toggle, pin)))?.Result ?? Shortcuts;

    /// <summary>Settings listens for a chord (true) or is done listening; Tack's shortcuts let go meanwhile.</summary>
    public void PauseShortcuts(bool paused) => _link.Send(new PauseShortcuts(paused));

    void Switch(SettingSwitch which, bool on) => _link.Send(new SetSwitch(which, on));
}
