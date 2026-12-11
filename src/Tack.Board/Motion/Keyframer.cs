using System.Diagnostics;
using System.Numerics;
using Tack.Core.Pinboard.Motion;
using Windows.UI.Composition;

namespace Tack.Board.Motion;

/// <summary>
/// Plays the board's motions on the compositor, off the UI thread, as the
/// XAML board's keyframer does: an easing from Core becomes keyframes played
/// straight between them, so every easing is exactly Core's. Transitions go
/// from wherever a channel is; sampled motions play Core's timelines, and can
/// be fired without hearing their end. Channels map to a
/// layer's properties: opacity, Offset.X and .Y from the layer's rest place
/// (<see cref="LayerPlaces"/>: a layer moved on X or Y is placed through
/// <see cref="Place"/>, never by its offset), Scale (uniform) or Scale.X and
/// .Y (not both on one layer), and RotationAngleInDegrees about the layer's
/// own axis and centre point. A channel put somewhere and kept there has
/// whatever ran on it stopped and is set straight on the layer. UI thread only.
/// </summary>
sealed class Keyframer(Compositor compositor)
{
    readonly HashSet<Playing> _playing = [];
    readonly Dictionary<(Visual, string), Playing> _owners = [];
    readonly LayerPlaces _places = new();
    readonly KeyFrames _frames = new(compositor);

    /// <summary>Motions still running.</summary>
    public int Running => _playing.Count;

    /// <summary>
    /// Plays <paramref name="motion"/> on <paramref name="visual"/>, after
    /// <paramref name="extraDelayMs"/> more than its own delay. A fill
    /// backwards shows the first frame during the delay; without a fill
    /// forwards the layer goes back to the underlying values at the end.
    /// <paramref name="done"/> runs when it ends, not when it is cancelled.
    /// </summary>
    public Playing Play(SampledMotion motion, Visual visual, Action? done = null, double extraDelayMs = 0)
    {
        var batch = compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
        var rest = motion.Channels.Any(Moves) ? RestOf(visual) : default;
        var playing = Start(visual, Animations(motion, visual, extraDelayMs));
        batch.End();
        batch.Completed += (_, _) =>
        {
            if (!playing.Finish())
            {
                return;
            }
            // Only what no later motion has taken over; held on, a layer placed anew meanwhile goes to its new place.
            foreach (var channel in motion.Channels.Where(c => playing.Properties.Contains(PropertyOf(c))))
            {
                if (motion.Fill is Fill.None or Fill.Backwards)
                {
                    Hold(visual, channel, motion.Underlying(channel));
                }
                else if (Moves(channel) && RestOf(visual) != rest)
                {
                    Hold(visual, channel, motion[channel][^1]);
                }
            }
            done?.Invoke();
        };
        return playing;
    }

    /// <summary>
    /// Plays <paramref name="motion"/> after <paramref name="delayMs"/> without
    /// hearing its end: no batch, so neither its delay nor its end ever wakes
    /// Tack (the breeze, planned ahead). It holds its last frame. It is over
    /// by the clock, and forgotten once it is.
    /// </summary>
    public Playing Fire(SampledMotion motion, Visual visual, double delayMs)
    {
        var now = Stopwatch.GetTimestamp();
        foreach (var ended in _playing.Where(p => p.EndsAt != 0 && p.EndsAt < now).ToArray())
        {
            ended.Expire();
        }
        var playing = Start(visual, Animations(motion, visual, delayMs));
        playing.EndsAt = now + (long)((motion.Delay + delayMs + motion.Duration) * Stopwatch.Frequency / 1000);
        return playing;
    }

    /// <summary>
    /// Glides one channel from wherever it is now, mid-motion or not, to
    /// <paramref name="target"/> along <paramref name="easing"/>: a transition.
    /// </summary>
    public Playing Transition(
        Visual visual, Channel channel, double target, double durationMs, Easing easing, double delayMs = 0, Action? done = null)
    {
        var batch = compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
        var moves = Moves(channel);
        var rest = moves ? RestOf(visual) : default;
        if (moves)
        {
            _places.Leave(visual, channel, target);
        }
        var to = moves ? _places.Rest(visual, channel) + target : target;
        var playing = Start(visual, [(PropertyOf(channel), _frames.Transition(channel, to, durationMs, easing, delayMs))]);
        batch.End();
        batch.Completed += (_, _) =>
        {
            if (!playing.Finish())
            {
                return;
            }
            if (moves && RestOf(visual) != rest)
            {
                Hold(visual, channel, target);
            }
            done?.Invoke();
        };
        return playing;
    }

    /// <summary>
    /// Rests <paramref name="visual"/> at (<paramref name="x"/>, <paramref name="y"/>),
    /// at once on an axis no motion runs on. A motion running on X or Y plays
    /// on about the old place, and the layer goes to the new one when it ends.
    /// </summary>
    public void Place(Visual visual, double x, double y)
    {
        if (!_places.Rests(visual, new Vector2((float)x, (float)y)))
        {
            return;
        }
        if (!Owns(visual, Channel.X) && !Owns(visual, Channel.Y))
        {
            visual.Offset = _places.Offset(visual);
            return;
        }
        foreach (var channel in (Channel[])[Channel.X, Channel.Y])
        {
            if (!Owns(visual, channel))
            {
                Hold(visual, channel, _places.Held(visual, channel));
            }
        }
    }

    /// <summary>Puts a channel at <paramref name="value"/> now, taking it from any motion on it.</summary>
    public void Set(Visual visual, Channel channel, double value)
    {
        var property = PropertyOf(channel);
        if (_owners.Remove((visual, property), out var previous))
        {
            previous.Lose(property);
        }
        Hold(visual, channel, value);
    }

    /// <summary>Stops every motion still running, where it is.</summary>
    public void CancelAll()
    {
        foreach (var playing in _playing.ToArray())
        {
            playing.Cancel();
        }
    }

    /// <summary>A motion is over: it no longer owns its properties.</summary>
    internal void Forget(Playing playing)
    {
        _playing.Remove(playing);
        foreach (var property in playing.Properties)
        {
            if (_owners.TryGetValue((playing.Visual, property), out var owner) && owner == playing)
            {
                _owners.Remove((playing.Visual, property));
            }
        }
    }

    /// <summary>The property each channel drives.</summary>
    public static string PropertyOf(Channel channel) => channel switch
    {
        Channel.Opacity => "Opacity",
        Channel.X => "Offset.X",
        Channel.Y => "Offset.Y",
        Channel.Scale => "Scale",
        Channel.ScaleX => "Scale.X",
        Channel.ScaleY => "Scale.Y",
        _ => "RotationAngleInDegrees",
    };

    Playing Start(Visual visual, List<(string Property, KeyFrameAnimation Animation)> animations)
    {
        var playing = new Playing(this, visual, [.. animations.Select(a => a.Property)]);
        foreach (var (property, animation) in animations)
        {
            if (_owners.TryGetValue((visual, property), out var previous))
            {
                previous.Lose(property);
            }
            _owners[(visual, property)] = playing;
            visual.StartAnimation(property, animation);
        }
        _playing.Add(playing);
        return playing;
    }

    List<(string, KeyFrameAnimation)> Animations(SampledMotion motion, Visual visual, double extraDelayMs)
    {
        var animations = new List<(string, KeyFrameAnimation)>();
        foreach (var channel in motion.Channels)
        {
            var from = 0f;
            if (Moves(channel))
            {
                from = _places.Rest(visual, channel);
                var left = motion.Fill is Fill.None or Fill.Backwards ? motion.Underlying(channel) : motion[channel][^1];
                _places.Leave(visual, channel, left);
            }
            animations.Add((PropertyOf(channel), _frames.Sampled(motion, channel, from, extraDelayMs)));
        }
        return animations;
    }

    /// <summary>
    /// Puts a channel at <paramref name="value"/> and keeps it there: X and Y
    /// from the layer's rest place. Whatever ran on it stops, and the value is
    /// set on the layer, unless a motion moves the other axis of its offset or
    /// scale: setting the whole vector would stop that motion too, so this
    /// axis alone is held there by an animation.
    /// </summary>
    void Hold(Visual visual, Channel channel, double value)
    {
        var property = PropertyOf(channel);
        var at = (float)value;
        if (Moves(channel))
        {
            _places.Leave(visual, channel, value);
            at += _places.Rest(visual, channel);
        }
        if (OtherAxis(channel) is { } other && Owns(visual, other))
        {
            visual.StartAnimation(property, _frames.Hold(at));
            return;
        }
        visual.StopAnimation(property);
        switch (channel)
        {
            case Channel.Opacity:
                visual.Opacity = at;
                break;
            case Channel.X or Channel.Y:
                visual.Offset = _places.Offset(visual);
                break;
            case Channel.Scale:
                visual.Scale = new Vector3(at, at, 1);
                break;
            case Channel.ScaleX:
                visual.Scale = visual.Scale with { X = at };
                break;
            case Channel.ScaleY:
                visual.Scale = visual.Scale with { Y = at };
                break;
            default:
                visual.RotationAngleInDegrees = at;
                break;
        }
    }

    static bool Moves(Channel channel) => channel is Channel.X or Channel.Y;

    static Channel? OtherAxis(Channel channel) => channel switch
    {
        Channel.X => Channel.Y,
        Channel.Y => Channel.X,
        Channel.ScaleX => Channel.ScaleY,
        Channel.ScaleY => Channel.ScaleX,
        _ => null,
    };

    bool Owns(Visual visual, Channel channel) => _owners.ContainsKey((visual, PropertyOf(channel)));

    Vector2 RestOf(Visual visual) => new(_places.Rest(visual, Channel.X), _places.Rest(visual, Channel.Y));
}
