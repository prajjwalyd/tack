using Tack.Core.Appearance;
using Tack.Core.Phone;
using Tack.Core.Reveal;
using Tack.Core.Settings;
using Tack.Core.Shortcuts;
using Tack.Core.Updates;
using Tack.Link.FromSettings;
using Tack.Link.FromTack;

namespace Tack.Link.Tests;

/// <summary>One message of every kind, each with values other than the defaults where it has any.</summary>
static class Samples
{
    public static readonly BoardMonitor Monitor = new(-1920, 40, 1920, 1040, 1.5);

    public static readonly TackSettings Settings = new()
    {
        Sound = false,
        Reveal = RevealSpeed.Slow,
        BoardSize = 130,
        Appearance = new AppearanceSettings { Felt = Felt.Parse("#12ab9f"), Frame = Frame.Parse("brass"), Paper = NotePaper.Parse("sky") },
        Updates = new UpdateSettings { Check = false },
        ToggleShortcut = "Win+Alt+B",
        PinShortcut = "",
        Phone = new PhoneSettings { On = true, Devices = [new Device { Key = "k1", Name = "pixel", ApprovedAt = 1_700_000_000_000 }] },
    };

    public static readonly SettingsView View = new(
        Settings, Autostart: false, new ShortcutPair(new ShortcutState("Win+Alt+B", ShortcutStatus.Ok), new ShortcutState("", ShortcutStatus.Off)),
        AutostartBlock.User);

    public static readonly PhoneState Phone = new()
    {
        On = true,
        NetBird = NetBirdState.Connected,
        Serving = true,
        Address = "http://my-pc.netbird.cloud:7717",
        Qr = QrEncoder.Encode("http://my-pc.netbird.cloud:7717"),
        Devices = Settings.Phone.Devices,
        Pending = [new Asking("k2", "tablet", "tablet.netbird.cloud", "100.64.0.9", "0427", 1_700_000_000_500)],
    };

    public static readonly UpdateStatus Update = UpdateStatus.Found("0.3.2", "Fixes — and \"quotes\" too.\nNew line.", 1_700_000_001_000);

    public static IEnumerable<LinkMessage> All() =>
    [
        new Hello(LinkProtocol.Version, 4242),
        new SetSwitch(SettingSwitch.EdgeReveal, false),
        new SetSpeed(RevealSpeed.Instant),
        new SetBoardSize(115),
        new SetFelt(Felt.Accent),
        new SetFrame(Frame.Parse("graphite")),
        new SetPaper(NotePaper.Parse("blush")),
        new ResetAppearance(),
        new ForgetDevice("k1"),
        new SetShortcuts(7, "Win+Alt+S", ""),
        new PauseShortcuts(true),
        new HoldBoard(true),
        new AnswerDevice(8, "k2", true),
        new CheckForUpdate(9),
        new InstallUpdate(10),
        new Mismatch(LinkProtocol.Version + 1),
        new Snapshot(LinkProtocol.Version, "0.3.1", View, Phone, Update, Monitor, FromStore: true),
        new SettingsChanged(View, Phone),
        new PhoneChanged(Phone),
        new UpdateChanged(Update),
        new ShowPage("phone", true, Monitor),
        new ShowPage(null, false, Monitor),
        new CloseSettings(),
        new ShortcutsAnswer(7, View.Shortcuts),
        new DeviceAnswer(8, false),
        new UpdateAnswer(9, Update),
        new UpdateAnswer(10, null),
    ];
}
