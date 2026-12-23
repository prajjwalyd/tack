using System.Text.Json;
using Tack.Core.Reveal;
using Tack.Core.Storage.Json;
using Tack.Core.Tests.Storage;

namespace Tack.Core.Tests.Reveal;

public class RevealSpeedTests
{
    static readonly RevealSpeed[] All = [RevealSpeed.Instant, RevealSpeed.Normal, RevealSpeed.Slow];

    static TimeSpan Ms(int n) => TimeSpan.FromMilliseconds(n);

    [Fact]
    public void Normal_is_the_default_and_slow_keeps_the_original_pace()
    {
        Assert.Equal(RevealSpeed.Normal, default(RevealSpeed));
        Assert.Equal(Ms(400), RevealSpeed.Slow.Dwell());
        Assert.Equal(1.0, RevealSpeed.Slow.MotionScale());
    }

    [Fact]
    public void Quicker_speeds_wait_less_and_move_quicker()
    {
        Assert.Equal(Ms(40), RevealSpeed.Instant.Dwell());
        Assert.Equal(Ms(150), RevealSpeed.Normal.Dwell());
        for (var i = 0; i < All.Length - 1; i++)
        {
            Assert.True(All[i].Dwell() < All[i + 1].Dwell());
            Assert.True(All[i].MotionScale() < All[i + 1].MotionScale());
        }
        // The presets are clearly different paces, not nearly the same.
        var (instant, normal, slow) = (All[0].MotionScale(), All[1].MotionScale(), All[2].MotionScale());
        Assert.True(normal / instant > 1.5 && slow / normal > 1.4, $"{instant} {normal} {slow}");
        Assert.True(instant > 0 && slow == 1.0);
    }

    [Fact]
    public void Every_wait_shortens_with_the_speed()
    {
        var waits = new (string Name, Func<RevealSpeed, TimeSpan> Wait)[]
        {
            ("stay", s => s.Stay()),
            ("notice peek", s => s.NoticePeek()),
            ("leave delay", s => s.LeaveDelay()),
        };
        foreach (var (name, wait) in waits)
        {
            var (instant, normal, slow) = (wait(RevealSpeed.Instant), wait(RevealSpeed.Normal), wait(RevealSpeed.Slow));
            Assert.True(instant < normal && normal < slow, $"{name}: {instant} {normal} {slow}");
        }
    }

    [Fact]
    public void The_stay_is_a_clear_step_from_one_speed_to_the_next()
    {
        // Seen as different paces, not nearly the same: each at least twice the one before.
        Assert.True(RevealSpeed.Normal.Stay() >= 2 * RevealSpeed.Instant.Stay());
        Assert.True(RevealSpeed.Slow.Stay() >= 2 * RevealSpeed.Normal.Stay());
        // At Instant there is still a moment to see what landed.
        Assert.True(RevealSpeed.Instant.Stay() >= Ms(300));
    }

    [Fact]
    public void A_notice_keeps_its_reading_time()
    {
        // Only what the quicker swing saves comes off.
        foreach (var speed in All)
        {
            Assert.Equal(Ms(600) - speed.Scaled(Ms(600)), Ms(1600) - speed.NoticePeek());
            Assert.True(speed.NoticePeek() > Ms(1000), speed.ToString());
        }
    }

    [Fact]
    public void Scaling_rounds_to_whole_milliseconds_and_never_reaches_zero()
    {
        foreach (var speed in All)
        {
            foreach (var d in new[] { Ms(1), Ms(2), Ms(3), Ms(190), Ms(3000) })
            {
                var scaled = speed.Scaled(d);
                Assert.True(scaled >= Ms(1), $"{speed} {d}");
                Assert.Equal(0, scaled.Ticks % TimeSpan.TicksPerMillisecond);
                Assert.True(scaled <= d);
            }
        }
        Assert.Equal(Ms(1), RevealSpeed.Instant.Scaled(Ms(1)));
    }

    [Fact]
    public void Reading_time_and_the_leave_delay_are_the_milliseconds_tack_0_2_used()
    {
        // Pinned to Tack 0.2's arithmetic: halves round away from zero, and
        // 190 x 0.35 comes out at exactly 66.5 in doubles, so 67.
        int[] Row(RevealSpeed s) => [.. new[] { s.NoticePeek(), s.LeaveDelay() }.Select(t => (int)t.TotalMilliseconds)];
        Assert.Equal([1600, 250], Row(RevealSpeed.Slow));
        Assert.Equal([1390, 163], Row(RevealSpeed.Normal));
        Assert.Equal([1210, 120], Row(RevealSpeed.Instant));
        Assert.Equal(Ms(67), RevealSpeed.Instant.Scaled(Ms(190)));
        // Slow plays any time as written.
        Assert.Equal(Ms(1234), RevealSpeed.Slow.Scaled(Ms(1234)));
    }

    [Fact]
    public void It_is_saved_as_a_lowercase_word()
    {
        foreach (var (speed, text) in All.Zip(["instant", "normal", "slow"]))
        {
            Assert.Equal($"\"{text}\"", ConverterText.Write(new RevealSpeedJsonConverter(), speed));
            Assert.Equal(speed, ConverterText.Read(new RevealSpeedJsonConverter(), $"\"{text}\""));
            Assert.Equal(speed, RevealSpeedTimes.Parse(text));
        }
    }

    [Fact]
    public void Anything_else_is_not_a_speed()
    {
        foreach (var bad in new[] { "", "Normal", "NORMAL", " normal", "turbo", "fast", "0" })
        {
            Assert.Null(RevealSpeedTimes.Parse(bad));
            var json = JsonSerializer.Serialize(bad);
            Assert.Equal(RevealSpeed.Normal, ConverterText.Read(new RevealSpeedJsonConverter(), json));
        }
    }
}
