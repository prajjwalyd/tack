using Tack.Windows.Display;

namespace Tack.Settings;

/// <summary>
/// The phone's icon wherever Settings shows it, the phone card and a device
/// asking: a phone beside a PC, or on a PC whose icon font predates that one,
/// a phone beside a screen.
/// </summary>
static class PhoneGlyph
{
    public static readonly string Value = IconFont.Has('\uF6C6') ? "\uF6C6" : "\uE8CC";
}
