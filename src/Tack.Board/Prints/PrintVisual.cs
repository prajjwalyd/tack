using System.Numerics;
using Tack.Board.Drawing;
using Tack.Board.Row;
using Tack.Board.Theme;
using Tack.Core.Pinboard;
using Tack.Core.Pinboard.Input;
using Tack.Core.Pinboard.Layout;
using Tack.Core.Pinboard.Motion;
using Tack.Core.Prints;
using Windows.UI.Composition;

namespace Tack.Board.Prints;

/// <summary>
/// One print's visuals, as the XAML board's print view, outermost first:
/// <list type="bullet">
/// <item>Slot: placed in the row (gliding there on its translation); holds the hang, the pin and the caption.</item>
/// <item>The hang (<see cref="HangLayers"/>): Drop, Swing and the gusts, for the print motions.</item>
/// <item>Card: the resting tilt, hover lift and lean, press and peel, about the pin's centre (50%, 7 px).</item>
/// <item>Peel: everything on the card, turned in depth as a drag peels it up: the lift shade, the rest shadow, the paper, the sheen, the curl, the copied badge and the Keep and unpin buttons.</item>
/// <item>Pin: centred at (50%, 7 px), with the brass head and its glint; it never swings.</item>
/// <item>Caption: the age under the print.</item>
/// </list>
/// Until the devices are ready the paper is a blank card in the paper's
/// colour; then it is the print's face, drawn once into a surface of its own.
/// The state looks are <see cref="PrintLooks"/>'.
/// </summary>
sealed unsafe class PrintVisual : IDisposable
{
    readonly NineGridShadow _shadow;
    readonly NineGridShadow _lift;
    readonly CompositionColorBrush _blank;
    readonly CompositionSurfaceBrush _face;
    readonly PrintLooks _looks;
    readonly MotionKit _kit;
    readonly TrackStack _stack;
    CompositionDrawingSurface? _surface;
    Painting? _painting;
    Kind _kind;
    double _w;
    double _h;
    bool _arriving;
    bool _moving;
    bool _leaving;

    public PrintVisual(Compositor compositor, MotionKit kit, TrackStack stack)
    {
        (_kit, _stack) = (kit, stack);
        Slot = compositor.CreateContainerVisual();
        Motion.Keyframer.EnableTranslation(Slot);
        Card = compositor.CreateContainerVisual();
        Motion.Keyframer.EnableTranslation(Card);
        Hang = new HangLayers(compositor, Slot, Card);
        Peel = new PeelLayer(compositor);
        Shade = compositor.CreateContainerVisual();
        Motion.Keyframer.EnableTranslation(Shade);
        _lift = new NineGridShadow(compositor);
        Shade.Children.InsertAtTop(_lift.Visual);
        _shadow = new NineGridShadow(compositor);
        _blank = compositor.CreateColorBrush();
        _face = compositor.CreateSurfaceBrush();
        _face.Stretch = CompositionStretch.Fill;
        Paper = compositor.CreateSpriteVisual();
        Paper.Brush = _blank;
        Sheen = new SheenLayer(compositor);
        Badge = new BadgeSprite(compositor);
        Keep = new ButtonSprite(compositor, unpin: false);
        Unpin = new ButtonSprite(compositor, unpin: true);
        Pin = new PinVisual(compositor);
        Caption = new CaptionSprite(compositor);
        foreach (var piece in new Visual[] { Shade, _shadow.Visual, Paper, Sheen.Box, Peel.Curl, Badge.Visual, Keep.Visual, Unpin.Visual })
        {
            Peel.Visual.Children.InsertAtTop(piece);
        }
        Ring = new KeyboardRing(Peel.Visual, KeyboardRing.CardOutset, KeyboardRing.CardRadius);
        Card.Children.InsertAtTop(Peel.Visual);
        Slot.Children.InsertAtTop(Pin.Visual);
        Slot.Children.InsertAtTop(Caption.Visual);
        _looks = new PrintLooks(this, kit);
        _looks.Apply(animate: false);
    }

    /// <summary>The print's place in the row; it goes on the row's track.</summary>
    public ContainerVisual Slot { get; }

    /// <summary>The layers the print motions move: drop, swing and the breeze.</summary>
    public HangLayers Hang { get; }

    public ContainerVisual Card { get; }

    public PeelLayer Peel { get; }

    /// <summary>The hover lift's shadow, faded in on hover; scales about its middle.</summary>
    public ContainerVisual Shade { get; }

    /// <summary>The paper with the print's face on it: a refreshed picture or note flashes in on it.</summary>
    public SpriteVisual Paper { get; }

    public SheenLayer Sheen { get; }

    public BadgeSprite Badge { get; }

    public ButtonSprite Keep { get; }

    public ButtonSprite Unpin { get; }

    public PinVisual Pin { get; }

    public CaptionSprite Caption { get; }

    /// <summary>The keyboard's ring around the card, over everything on it.</summary>
    public KeyboardRing Ring { get; }

    public bool Hovered { get; private set; }

    public bool Pressing { get; private set; }

    public bool Dragging { get; private set; }

    public bool Kept { get; private set; }

    /// <summary>Pinning on: over hovered prints, under leaving ones.</summary>
    public bool Arriving { get => _arriving; set => Restack(_arriving = value); }

    /// <summary>Lifted while the row reorders: under a hovered print.</summary>
    public bool Moving { get => _moving; set => Restack(_moving = value); }

    /// <summary>On its way off the board: over everything.</summary>
    public bool Leaving { get => _leaving; set => Restack(_leaving = value); }

    /// <summary>Out of sight, still in its place, until its pin-on or flight shows it.</summary>
    public bool Hidden { get => !Slot.IsVisible; set => Slot.IsVisible = !value; }

    /// <summary>The Keep and unpin buttons show, and take the pointer.</summary>
    public bool ButtonsShown => _looks.ButtonsShown;

    /// <summary>Where the card is headed, for hitting its buttons.</summary>
    public CardPose Pose => _looks.Pose;

    /// <summary>Sizes it for a print <paramref name="w"/> by <paramref name="h"/>, the paper border included.</summary>
    public void Resize(double w, double h)
    {
        (_w, _h) = (w, h);
        var size = new Vector2((float)w, (float)h);
        Slot.Size = Card.Size = Shade.Size = Paper.Size = size;
        Hang.Resize(w, h);
        Card.CenterPoint = new Vector3((float)(w / 2), (float)BoardMetrics.PinY, 0);
        Shade.CenterPoint = new Vector3((float)(w / 2), (float)(h / 2), 0);
        Peel.Resize(w, h);
        _shadow.Resize(w, h);
        _lift.Resize(w, h);
        Badge.Place(w, h);
        Ring.Fit(w, h);
        var inset = (float)BoardHits.ButtonInset;
        Keep.Visual.Offset = new Vector3(inset, inset, 0);
        Unpin.Visual.Offset = new Vector3((float)(w - inset - BoardHits.ButtonSize), inset, 0);
        Caption.Place(w, h);
        Sheen.Place(_kind == Kind.Note ? null : PhotoFit.Box(_kind, w, h));
        var pin = BoardMetrics.PinSize;
        Pin.Visual.Offset = new Vector3((float)((w - pin) / 2), (float)(BoardMetrics.PinY - pin / 2), 0);
    }

    /// <summary>The slot's top left in the row's track, logical px.</summary>
    public void PlaceAt(double x, double y) => Slot.Offset = new Vector3((float)x, (float)y, 0);

    /// <summary>The resting tilt, degrees; put in place at once.</summary>
    public void SetTilt(double degrees)
    {
        _looks.Tilt = degrees;
        _looks.Apply(animate: false);
    }

    /// <summary>Kept: the brass pin and a filled Keep button. <paramref name="animate"/>: fades, only while revealed; a new keep glints.</summary>
    public void SetKept(bool kept, bool animate = false)
    {
        if (kept == Kept)
        {
            return;
        }
        Kept = kept;
        _looks.Keep(kept, animate);
        if (kept && animate)
        {
            Glint();
        }
    }

    /// <summary>The pin in a new colour (a clash with a neighbour moved it).</summary>
    public void SetPinColor(PinColor color) => Pin.Show(color, _painting);

    /// <summary>The hover look: lifted, buttons and caption shown; un-hovering lets go of the lean.</summary>
    public void SetHover(bool on)
    {
        Set(() => Hovered = on);
        Restack(on);
    }

    /// <summary>A press is held on it: it sinks as the hold builds.</summary>
    public void SetPressing(bool on) => Set(() => Pressing = on);

    /// <summary>Its file is being dragged out: it peels off the board, half see-through.</summary>
    public void SetDragging(bool on) => Set(() => Dragging = on);

    /// <summary>The pointer over the hovered print, each -1 to 1 across its slot.</summary>
    public void Lean(double nx, double ny) => _looks.Lean(nx, ny);

    /// <summary>A held button shrinks a little, and springs back when let go.</summary>
    public void PressButton(ButtonSprite button, bool down) => _looks.ButtonPressed(button, down);

    /// <summary>A band of light crosses a kept pin's brass, while the board is down and full motion is wanted.</summary>
    public void Glint()
    {
        if (Kept && _kit.Revealed && !_kit.Reduced)
        {
            _kit.Keyframer.Play(BoardMotions.Glint(_kit.Clock, PinVisual.GlintTravel).Sample(), Pin.Glint);
        }
    }

    /// <summary>The copied check stamps on, holds a moment and goes; a copy again meanwhile stamps it afresh.</summary>
    public void StampCopied()
    {
        var (keyframer, clock, badge) = (_kit.Keyframer, _kit.Clock, Badge.Visual);
        keyframer.Play(BoardMotions.BadgeIn(clock, _kit.Reduced).Sample(), badge, () =>
            keyframer.Play(BoardMotions.BadgeOut(clock).Sample(), badge, extraDelayMs: BoardMotions.BadgeHold(clock)));
    }

    /// <summary>A blank card in the paper's colour, with no shadow, pin or buttons: the board came down before its devices.</summary>
    public void Blank(Print print, BoardTheme theme)
    {
        _kind = print.Kind;
        _painting = null;
        _blank.Color = (theme.IsHighContrast ? theme.Canvas : (print.IsNote ? theme.Note.Paper : theme.Paper).At(1)).ToColor();
        Paper.Brush = _blank;
        Paper.Size = new Vector2((float)_w, (float)_h);
        _shadow.Show(null, null, 1);
        _lift.Show(null, null, 1);
        Pin.Show(PinColor.Terracotta, null);
        foreach (var button in new[] { Keep, Unpin })
        {
            button.Show(null);
        }
        Badge.Show(null);
        ReleaseSurface();
    }

    /// <summary>Draws the print's face, its shadows, its buttons and badge, and its pin in <paramref name="color"/>.</summary>
    public void Draw(Print print, PinColor color, Painting painting)
    {
        _painting = painting;
        if (print.Kind != _kind)
        {
            _kind = print.Kind;
            Resize(_w, _h);
        }
        var scale = painting.Scale;
        var pixels = (W: Math.Max(1, (int)Math.Ceiling(_w * scale)), H: Math.Max(1, (int)Math.Ceiling(_h * scale)));
        using var face = FaceArt.Draw(print, painting, _w, _h, pixels);
        var surface = Upload.Surface(painting.Graphics, painting.Devices, face);
        ReleaseSurface();
        _surface = surface;
        _face.Surface = surface;
        Paper.Brush = _face;
        // The surface's whole pixels, so the face is never stretched by a fraction.
        Paper.Size = new Vector2((float)(pixels.W / scale), (float)(pixels.H / scale));
        var contrast = painting.Theme.IsHighContrast;
        var art = contrast ? null : print.IsNote ? ShadowArt.Note : ShadowArt.Rest;
        _shadow.Show(art, art is null ? null : painting.Themed(art.Name), painting.ArtScale);
        _lift.Show(contrast ? null : ShadowArt.Lift, contrast ? null : painting.Themed(ShadowArt.Lift.Name), painting.ArtScale);
        Sheen.Paint(FaceDrawer.Empty(FaceInk.Of(painting.Theme), print.Kind == Kind.File));
        Pin.Show(color, painting);
        Keep.Show(painting);
        Unpin.Show(painting);
        Badge.Show(painting);
    }

    public void Dispose()
    {
        ReleaseSurface();
        Caption.Dispose();
        _stack.Remove(Slot);
        Slot.Dispose();
    }

    void Set(Action change)
    {
        change();
        _looks.Apply();
    }

    void Restack(bool _) => _stack.Set(Slot, SlotRank.Of(_leaving, _arriving, Hovered, _moving));

    void ReleaseSurface()
    {
        _face.Surface = null;
        _surface?.Dispose();
        _surface = null;
    }
}
