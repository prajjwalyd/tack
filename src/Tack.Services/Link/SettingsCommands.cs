using Tack.Core.Diagnostics;
using Tack.Core.Phone;
using Tack.Core.Updates;
using Tack.Link;
using Tack.Link.FromSettings;
using Tack.Link.FromTack;

namespace Tack.Services.Link;

/// <summary>
/// What Settings asks, done by the service that does it, exactly as the
/// Settings window did when it ran inside Tack: every change goes through
/// <see cref="SettingsChanges"/>, which saves board.json and tells everyone.
/// A question is answered through the reply it is handed. A change of a
/// motion setting shows on the board too (<see cref="Previews"/>), near
/// <paramref name="window"/>: Settings' window, 0 if not known. UI thread.
/// </summary>
sealed class SettingsCommands(SettingsChanges settings, Reveal reveal, Previews previews, IPhoneLink phone, IUpdater updater, Func<nint> window)
{
    public void Apply(LinkMessage message, Action<LinkMessage> reply)
    {
        switch (message)
        {
            case SetSwitch change:
                Switch(change.Which, change.On);
                break;
            case SetSpeed change:
                settings.SetReveal(change.Speed);
                break;
            case SetBoardSize change:
                settings.SetBoardSize(change.Percent);
                break;
            case SetFelt change:
                settings.SetFelt(change.Felt);
                break;
            case SetFrame change:
                settings.SetFrame(change.Frame);
                break;
            case SetPaper change:
                settings.SetPaper(change.Paper);
                break;
            case ResetAppearance:
                settings.ResetAppearance();
                break;
            case ForgetDevice change:
                settings.ForgetDevice(change.Key);
                break;
            case SetShortcuts change:
                reply(new ShortcutsAnswer(change.Ask, settings.SetShortcuts(change.Toggle, change.Pin)));
                break;
            case PauseShortcuts change:
                settings.PauseShortcuts(change.Paused);
                break;
            case HoldBoard change:
                reveal.HoldForSettings(change.Focused);
                break;
            case AnswerDevice answer:
                reply(new DeviceAnswer(answer.Ask, phone.Answer(answer.Key, answer.Allow)));
                break;
            case CheckForUpdate check:
                _ = AnswerUpdateAsync(check.Ask, updater.CheckAsync, reply);
                break;
            case InstallUpdate install:
                _ = AnswerUpdateAsync(install.Ask, updater.InstallAsync, reply);
                break;
            default:
                DevTrace.Write($"link: Settings sent {message.GetType().Name}, which Tack does not take");
                break;
        }
    }

    void Switch(SettingSwitch which, bool on)
    {
        Action<bool> set = which switch
        {
            SettingSwitch.Sound => settings.SetSound,
            SettingSwitch.EdgeReveal => settings.SetEdgeReveal,
            SettingSwitch.PinCopies => settings.SetPinCopies,
            SettingSwitch.Flight => settings.SetFlight,
            SettingSwitch.Slide => settings.SetSlide,
            SettingSwitch.Welcome => settings.SetWelcome,
            SettingSwitch.UpdatesCheck => settings.SetUpdatesCheck,
            SettingSwitch.Phone => settings.SetPhoneOn,
            SettingSwitch.Autostart => settings.SetAutostart,
            _ => _ => DevTrace.Write($"link: no switch {which}"),
        };
        var before = settings.Current;
        set(on);
        if (settings.Current == before)
        {
            return;
        }
        if (which == SettingSwitch.Slide)
        {
            previews.Slide(window());
        }
        else if (which == SettingSwitch.Flight)
        {
            previews.Flight(on, window());
        }
    }

    /// <summary>Runs a check or an install and answers with the status it ends in; null if it could not run.</summary>
    static async Task AnswerUpdateAsync(int ask, Func<Task<UpdateStatus?>> work, Action<LinkMessage> reply)
    {
        UpdateStatus? status = null;
        try
        {
            status = await work();
        }
        catch (Exception e)
        {
            // The updater reports its own failures in its status; this is anything else.
            DevTrace.Write($"link: update request failed: {e}");
        }
        reply(new UpdateAnswer(ask, status));
    }
}
