using System.Globalization;
using Tack.Board.Motion;
using Tack.Core.Pinboard;
using Tack.Core.Pinboard.Motion;
using Windows.UI.Composition;

namespace Tack.Board.Chrome;

/// <summary>
/// How wide the chrome is drawn, as the compositor plays it: the board's own
/// width, or on the way to it from the width it had, centred on the board.
/// The chrome's parts bind their sizes and right-hand places to it once, so
/// a change of width glides in the compositor alone: the frame, its corners
/// and the felt's wool keep their own size at every width between, and
/// nothing is laid out again per frame. UI thread only.
/// </summary>
sealed class ChromeWidth
{
    /// <summary>The drawn width, as the bindings' expressions read it.</summary>
    const string Drawn = "chrome.Drawn";

    readonly Compositor _compositor;
    readonly CompositionPropertySet _set;
    readonly KeyFrames _frames;

    /// <summary>Counts the changes of width: a glide that ends after another change is not heard.</summary>
    int _changes;

    /// <param name="cork">The chrome's own layer, kept centred on the board while it is drawn at another width.</param>
    public ChromeWidth(Compositor compositor, Visual cork)
    {
        _compositor = compositor;
        _frames = new KeyFrames(compositor);
        _set = compositor.CreatePropertySet();
        // The narrowest board until it is laid out, as the hinge starts: no part is ever less than nothing wide.
        _set.InsertScalar("Width", (float)BoardMetrics.MinWidth);
        _set.InsertScalar("Drawn", (float)BoardMetrics.MinWidth);
        Bind(cork, "Offset", $"Vector3((chrome.Width - {Drawn}) / 2, 0, 0)");
    }

    /// <summary>The board is <paramref name="width"/> wide, and drawn so now.</summary>
    public void Set(double width)
    {
        _changes++;
        _set.StopAnimation("Drawn");
        _set.InsertScalar("Width", (float)width);
        _set.InsertScalar("Drawn", (float)width);
    }

    /// <summary>
    /// The board is <paramref name="width"/> wide, drawn gliding there from
    /// however wide it is drawn now, over <paramref name="ms"/> along
    /// <paramref name="easing"/>; <paramref name="done"/> runs once it is
    /// there, unless another change comes first.
    /// </summary>
    public void Glide(double width, double ms, Easing easing, Action done)
    {
        var change = ++_changes;
        _set.InsertScalar("Width", (float)width);
        var batch = _compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
        // A width glides from wherever it is, as an offset does.
        _set.StartAnimation("Drawn", _frames.Transition(Channel.X, width, ms, easing, 0));
        batch.End();
        batch.Completed += (_, _) =>
        {
            if (change == _changes)
            {
                done();
            }
        };
    }

    /// <summary><paramref name="target"/>'s Size (a visual's or a geometry's) is the drawn width and <paramref name="plus"/> across, <paramref name="height"/> down.</summary>
    public void Size(CompositionObject target, double plus, double height) =>
        Bind(target, "Size", $"Vector2({Drawn}{Plus(plus)}, {Number(height)})");

    /// <summary><paramref name="visual"/> sits at the drawn width and <paramref name="plus"/> across, <paramref name="y"/> down: a right-hand part.</summary>
    public void Right(Visual visual, double plus, double y) =>
        Bind(visual, "Offset", $"Vector3({Drawn}{Plus(plus)}, {Number(y)}, 0)");

    /// <summary><paramref name="visual"/>, on the board and not the chrome, sits at the drawn <paramref name="left"/> or right side and <paramref name="plus"/> across, <paramref name="y"/> down.</summary>
    public void Corner(Visual visual, bool left, double plus, double y) =>
        Bind(visual, "Offset", $"Vector3((chrome.Width {(left ? '-' : '+')} {Drawn}) / 2{Plus(plus)}, {Number(y)}, 0)");

    /// <summary><paramref name="clip"/>'s sides are the drawn width's, about the board's middle, in the board's own space.</summary>
    public void Sides(RectangleClip clip)
    {
        Bind(clip, nameof(RectangleClip.Left), $"(chrome.Width - {Drawn}) / 2");
        Bind(clip, nameof(RectangleClip.Right), $"(chrome.Width + {Drawn}) / 2");
    }

    void Bind(CompositionObject target, string property, string expression)
    {
        var animation = _compositor.CreateExpressionAnimation(expression);
        animation.SetReferenceParameter("chrome", _set);
        target.StartAnimation(property, animation);
    }

    /// <summary>Adding <paramref name="value"/>, as the expression language reads it.</summary>
    static string Plus(double value) => value < 0 ? $" - {Number(-value)}" : $" + {Number(value)}";

    /// <summary>A number as the expression language reads it: invariant, never in exponent form.</summary>
    static string Number(double value) => value.ToString("0.#########", CultureInfo.InvariantCulture);
}
