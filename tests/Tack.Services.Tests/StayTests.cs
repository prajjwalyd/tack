using Tack.Core.Reveal;

namespace Tack.Services.Tests;

/// <summary>How long the board stays down by itself, as the app's own reveal and clear leave it.</summary>
public sealed class StayTests
{
    static readonly RevealSpeed[] s_all = [RevealSpeed.Instant, RevealSpeed.Normal, RevealSpeed.Slow];

    /// <summary>The board goes up a leave delay after <paramref name="landing"/> and the stay: later only by the time the call itself took.</summary>
    static void StaysToShow(RevealSpeed speed, TimeSpan landing, TimeSpan? stays)
    {
        Assert.NotNull(stays);
        Assert.True(stays >= landing + speed.Stay() + speed.LeaveDelay(), $"{speed}: {stays}");
    }

    [Fact]
    public void A_capture_stays_until_it_has_landed_and_a_beat_more_flying_in_or_not()
    {
        foreach (var speed in s_all)
        {
            using (var board = new LiveBoard(speed, flight: true))
            {
                StaysToShow(speed, Landing.Flight(speed), board.StaysAfter(board.Capture));
            }
            using (var board = new LiveBoard(speed, flight: false))
            {
                StaysToShow(speed, Landing.PinOn(speed), board.StaysAfter(board.Capture));
            }
        }
    }

    [Fact]
    public void A_capture_that_comes_as_the_pointer_has_just_left_the_board_is_seen_landing_too()
    {
        foreach (var speed in s_all)
        {
            using var board = new LiveBoard(speed);
            board.Capture();
            // On the board and off it again: it is about to go up.
            Assert.True(board.StaysAfter(board.Reveal.Visited) < speed.Stay());
            StaysToShow(speed, Landing.Flight(speed), board.StaysAfter(board.Capture));
        }
    }

    [Fact]
    public void Undo_brings_the_prints_back_to_a_board_that_stays_to_show_them()
    {
        foreach (var speed in s_all)
        {
            using var board = new LiveBoard(speed);
            board.Reveal.Show(RevealReason.Hotkey);
            Assert.Null(board.StaysAfter(board.ClearAPrint));
            StaysToShow(speed, Landing.Restore(speed), board.StaysAfter(board.Undo));
        }
    }

    [Fact]
    public void Undo_running_out_sends_the_board_up_a_leave_delay_later()
    {
        // At Slow the leave delay and the stay are furthest apart, so a busy PC cannot blur them.
        using var board = new LiveBoard(RevealSpeed.Slow);
        board.Reveal.Show(RevealReason.Hotkey);
        board.ClearAPrint();
        Assert.True(board.StaysAfter(board.UndoRunsOut) < RevealSpeed.Slow.Stay());
    }
}
