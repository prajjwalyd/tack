using Tack.Core.Pinboard.Motion;
using Tack.Core.Reveal;

namespace Tack.Core.Tests.Reveal;

public class MotionPreviewsTests
{
    static readonly RevealSpeed[] All = [RevealSpeed.Instant, RevealSpeed.Normal, RevealSpeed.Slow];

    [Fact]
    public void The_slide_setting_shows_the_way_down_either_way()
    {
        Assert.Equal(MotionPreview.Reveal, MotionPreviews.ForSlide(reduced: false));
    }

    [Fact]
    public void The_flight_shows_a_card_flying_in_only_when_turned_on()
    {
        Assert.Equal(MotionPreview.Flight, MotionPreviews.ForFlight(on: true, reduced: false));
        Assert.Equal(MotionPreview.None, MotionPreviews.ForFlight(on: false, reduced: false));
    }

    [Fact]
    public void Nothing_plays_when_less_motion_is_asked_for()
    {
        Assert.Equal(MotionPreview.None, MotionPreviews.ForSlide(reduced: true));
        Assert.Equal(MotionPreview.None, MotionPreviews.ForFlight(on: true, reduced: true));
        Assert.Equal(MotionPreview.None, MotionPreviews.ForFlight(on: false, reduced: true));
    }

    [Fact]
    public void A_preview_keeps_the_board_down_for_its_motion_and_then_the_hold()
    {
        var clock = new MotionClock();
        clock.SetScale(RevealSpeed.Normal.MotionScale());
        Assert.Equal(clock.Scaled(Spring.Reveal.Ms) + MotionPreviews.HoldMs, MotionPreviews.Peek(MotionPreview.Reveal, RevealSpeed.Normal).TotalMilliseconds, 3);
        Assert.Equal(FlightTimes.At(clock).SettledAt + MotionPreviews.HoldMs, MotionPreviews.Peek(MotionPreview.Flight, RevealSpeed.Normal).TotalMilliseconds, 3);
    }

    [Fact]
    public void The_flight_s_card_lands_before_the_board_may_go()
    {
        foreach (var speed in All)
        {
            Assert.True(MotionPreviews.Peek(MotionPreview.Flight, speed) > MotionPreviews.Peek(MotionPreview.Reveal, speed), $"{speed}");
        }
    }

    [Fact]
    public void A_quicker_speed_shortens_the_motion_but_never_the_hold()
    {
        for (var i = 0; i < All.Length - 1; i++)
        {
            foreach (var preview in (MotionPreview[])[MotionPreview.Reveal, MotionPreview.Flight])
            {
                var (quicker, slower) = (MotionPreviews.Peek(preview, All[i]), MotionPreviews.Peek(preview, All[i + 1]));
                Assert.True(quicker < slower, $"{preview} at {All[i]}");
                Assert.True(quicker.TotalMilliseconds > MotionPreviews.HoldMs, $"{preview} at {All[i]}");
            }
        }
    }

    [Fact]
    public void Nothing_playing_keeps_nothing_down()
    {
        Assert.Equal(TimeSpan.Zero, MotionPreviews.Peek(MotionPreview.None, RevealSpeed.Slow));
    }
}
