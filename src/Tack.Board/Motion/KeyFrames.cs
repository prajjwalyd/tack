using System.Globalization;
using System.Numerics;
using Tack.Core.Pinboard.Motion;
using Windows.UI.Composition;

namespace Tack.Board.Motion;

/// <summary>
/// Makes the <see cref="Keyframer"/>'s animations: Core's sampled frames
/// played straight between them, transitions from wherever a channel is,
/// and holds. A uniform scale is a Vector3 animation, every other channel a
/// scalar one. UI thread only.
/// </summary>
sealed class KeyFrames(Compositor compositor)
{
    CompositionEasingFunction? _linear;

    CompositionEasingFunction Linear => _linear ??= compositor.CreateLinearEasingFunction();

    /// <summary>
    /// <paramref name="channel"/>'s part of <paramref name="motion"/>, each value
    /// <paramref name="from"/> on (an offset's rest place, else 0), after
    /// <paramref name="extraDelayMs"/> more than the motion's own delay.
    /// </summary>
    public KeyFrameAnimation Sampled(SampledMotion motion, Channel channel, float from, double extraDelayMs)
    {
        KeyFrameAnimation animation;
        var values = motion[channel];
        if (channel == Channel.Scale)
        {
            var scale = compositor.CreateVector3KeyFrameAnimation();
            for (var i = 0; i < motion.Times.Count; i++)
            {
                var s = (float)values[i];
                scale.InsertKeyFrame((float)motion.Times[i], new Vector3(s, s, 1), Linear);
            }
            animation = scale;
        }
        else
        {
            var scalar = compositor.CreateScalarKeyFrameAnimation();
            for (var i = 0; i < motion.Times.Count; i++)
            {
                scalar.InsertKeyFrame((float)motion.Times[i], from + (float)values[i], Linear);
            }
            animation = scalar;
        }
        Time(animation, motion.Duration, motion.Delay + extraDelayMs, motion.Fill is Fill.Backwards or Fill.Both);
        return animation;
    }

    /// <summary>A glide of <paramref name="channel"/> from wherever it is to <paramref name="to"/> along <paramref name="easing"/>.</summary>
    public KeyFrameAnimation Transition(Channel channel, double to, double durationMs, Easing easing, double delayMs)
    {
        KeyFrameAnimation animation;
        var target = Number(to);
        if (channel == Channel.Scale)
        {
            var scale = compositor.CreateVector3KeyFrameAnimation();
            foreach (var (t, e) in TransitionFrames(durationMs, easing))
            {
                scale.InsertExpressionKeyFrame(t, $"this.StartingValue + (Vector3({target}, {target}, 1) - this.StartingValue) * {Number(e)}", Linear);
            }
            animation = scale;
        }
        else
        {
            var scalar = compositor.CreateScalarKeyFrameAnimation();
            foreach (var (t, e) in TransitionFrames(durationMs, easing))
            {
                var value = $"this.StartingValue + ({target} - this.StartingValue) * {Number(e)}";
                scalar.InsertExpressionKeyFrame(t, channel == Channel.Opacity ? $"Clamp({value}, 0, 1)" : value, Linear);
            }
            animation = scalar;
        }
        Time(animation, durationMs, delayMs, backwards: false);
        return animation;
    }

    /// <summary>Puts <paramref name="channel"/> at <paramref name="value"/> and keeps it there, sub-properties included.</summary>
    public KeyFrameAnimation Hold(Channel channel, float value)
    {
        KeyFrameAnimation animation;
        if (channel == Channel.Scale)
        {
            var scale = compositor.CreateVector3KeyFrameAnimation();
            scale.InsertKeyFrame(1, new Vector3(value, value, 1), Linear);
            animation = scale;
        }
        else
        {
            var scalar = compositor.CreateScalarKeyFrameAnimation();
            scalar.InsertKeyFrame(1, value, Linear);
            animation = scalar;
        }
        animation.Duration = TimeSpan.FromMilliseconds(1);
        return animation;
    }

    static void Time(KeyFrameAnimation animation, double durationMs, double delayMs, bool backwards)
    {
        animation.Duration = TimeSpan.FromMilliseconds(Math.Max(1, durationMs));
        if (delayMs > 0)
        {
            animation.DelayTime = TimeSpan.FromMilliseconds(delayMs);
            animation.DelayBehavior = backwards
                ? AnimationDelayBehavior.SetInitialValueBeforeDelay
                : AnimationDelayBehavior.SetInitialValueAfterDelay;
        }
    }

    /// <summary>A transition's frames: progress at most 120 a second, plus the easing's corners, with the eased progress at each.</summary>
    static IEnumerable<(float T, double E)> TransitionFrames(double durationMs, Easing easing)
    {
        var count = Math.Max(2, (int)Math.Ceiling(durationMs / Timeline.DefaultFrameMs));
        var times = Enumerable.Range(0, count + 1).Select(i => i / (double)count).Concat(easing.Knots);
        return times.Select(t => (float)t).Distinct().Order().Select(t => (t, t >= 1 ? 1.0 : easing.At(t)));
    }

    /// <summary>A number as the expression language reads it: invariant, never in exponent form.</summary>
    static string Number(double value) => value.ToString("0.#########", CultureInfo.InvariantCulture);
}
