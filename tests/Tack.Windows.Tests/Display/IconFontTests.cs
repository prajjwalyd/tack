using Tack.Windows.Display;

namespace Tack.Windows.Tests.Display;

public sealed class IconFontTests
{
    [Fact]
    public void The_phone_cards_fallback_is_in_the_font_every_Windows_11_has() => Assert.True(IconFont.Has('\uE8CC'));

    [Fact]
    public void A_character_the_font_does_not_draw_is_not_had() => Assert.False(IconFont.Has('\u4E00'));
}
