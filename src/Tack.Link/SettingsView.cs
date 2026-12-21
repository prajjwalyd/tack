using Tack.Core.Settings;
using Tack.Core.Shortcuts;

namespace Tack.Link;

/// <summary>Everything Settings shows of the settings: the saved ones, Start with Windows, and how the shortcuts registered.</summary>
/// <param name="Autostart">Whether the Run value (the Store build's startup task) is there: read from Windows, not from board.json.</param>
/// <param name="Shortcuts">The shortcuts as they stand: each one's chord and whether it works.</param>
/// <param name="AutostartBlock">Why Start with Windows is off and Tack may not turn it on, if it is.</param>
public sealed record SettingsView(TackSettings Settings, bool Autostart, ShortcutPair Shortcuts, AutostartBlock AutostartBlock = AutostartBlock.None);
