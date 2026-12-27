using Tack.Board.Devices;
using Tack.Board.Theme;
using Tack.Core.Pinboard.Look;
using Windows.UI.Composition;

namespace Tack.Board.Drawing;

/// <summary>
/// The small pictures hover and feedback show, drawn on the CPU and uploaded
/// (as the faces are): a print button's disc and icon in each of its looks,
/// and the copied check, each drawn once per theme and scale and shared by
/// every print; and one-off pictures (a caption, the drop label) that their
/// owner releases. Lives as long as the devices. UI thread only.
/// </summary>
sealed class SmallPictures(CompositionGraphicsDevice graphics, GraphicsDevices devices) : IDisposable
{
    /// <summary>A print button's disc, px.</summary>
    public const double ButtonSize = 18;

    /// <summary>The copied badge's disc, px.</summary>
    public const double BadgeSize = 28;

    readonly Dictionary<string, CompositionDrawingSurface> _shared = [];

    /// <summary>
    /// A button's disc and icon: pale, brighter under the pointer, its ink
    /// dark, red under the pointer for unpin, brass and filled for a kept
    /// print's Keep. High contrast draws it as a system button.
    /// </summary>
    public CompositionDrawingSurface Button(bool unpin, bool over, bool kept, BoardTheme theme, double scale) =>
        Disc(unpin ? Icon.Cross : Icon.Keep, danger: unpin, over, kept, theme, scale);

    /// <summary>The tip slip's close button: a print button's disc with a cross that never turns red.</summary>
    public CompositionDrawingSurface Close(bool over, BoardTheme theme, double scale) =>
        Disc(Icon.Cross, danger: false, over, kept: false, theme, scale);

    /// <summary>A corner button (<see cref="CornerGlass"/>): the broom at the right or, at the <paramref name="left"/>, Update; lit and ringed, or not.</summary>
    public CompositionDrawingSurface Corner(bool left, bool lit, bool ringed, BoardTheme theme, double scale) =>
        Shared($"corner {left} {lit} {ringed} {Look(theme)} {scale}", CornerGlass.PictureSize, CornerGlass.PictureSize, scale,
            painter => CornerGlass.Draw(painter, left, lit, ringed, theme));

    CompositionDrawingSurface Disc(Icon icon, bool danger, bool over, bool kept, BoardTheme theme, double scale)
    {
        var name = icon == Icon.Cross ? "cross" : "keep";
        var key = $"button {name} {danger} {over} {kept} {Look(theme)} {scale}";
        return Shared(key, ButtonSize, ButtonSize, scale, painter =>
        {
            var disc = new RectF(0, 0, ButtonSize, ButtonSize);
            const float round = (float)ButtonSize / 2;
            Rgba ink;
            if (theme.IsHighContrast)
            {
                painter.Fill(disc, round, over ? theme.Highlight : theme.ButtonFace);
                painter.Outline(disc, round, 1, theme.ButtonText);
                ink = over ? theme.HighlightText : theme.ButtonText;
            }
            else
            {
                var fill = over ? ButtonTones.Lit : theme.IsDark ? new Rgba(250, 248, 244, 0.58) : new Rgba(255, 255, 255, 0.66);
                painter.Fill(disc, round, fill);
                ink = kept ? new Rgba(0x8a, 0x64, 0x20, 1) : danger && over ? ButtonTones.Danger : ButtonTones.Ink;
            }
            IconDrawer.Draw(painter, icon, 0, 0, ink, fill: kept && !danger);
        });
    }

    /// <summary>The copied check over the badge's baked disc; high contrast draws the disc too, in the highlight colours.</summary>
    public CompositionDrawingSurface Check(BoardTheme theme, double scale)
    {
        var key = $"check {Look(theme)} {scale}";
        return Shared(key, BadgeSize, BadgeSize, scale, painter =>
        {
            if (theme.IsHighContrast)
            {
                var disc = new RectF(0, 0, BadgeSize, BadgeSize);
                painter.Fill(disc, (float)BadgeSize / 2, theme.Highlight);
                painter.Outline(disc, (float)BadgeSize / 2, 1, theme.HighlightText);
            }
            IconDrawer.Draw(painter, Icon.Check, 0, 0, theme.IsHighContrast ? theme.HighlightText : new Rgba(255, 255, 255, 1));
        });
    }

    /// <summary>A new picture <paramref name="w"/> by <paramref name="h"/> logical px at <paramref name="scale"/>; the caller releases it.</summary>
    public unsafe CompositionDrawingSurface Draw(double w, double h, double scale, Action<Painter> draw)
    {
        var pixels = (W: Math.Max(1, (int)Math.Ceiling(w * scale)), H: Math.Max(1, (int)Math.Ceiling(h * scale)));
        var painter = Painter.OnCpu(devices.Imaging, devices.Factory, pixels.W, pixels.H, scale);
        try
        {
            draw(painter);
        }
        finally
        {
            painter.Dispose();
        }
        using var picture = painter.Result!;
        return Upload.Surface(graphics, devices, picture);
    }

    /// <summary>The DirectWrite factory, for laying out words to draw.</summary>
    public unsafe global::Windows.Win32.Graphics.DirectWrite.IDWriteFactory* Write => devices.Write;

    public void Dispose()
    {
        foreach (var surface in _shared.Values)
        {
            surface.Dispose();
        }
        _shared.Clear();
    }

    CompositionDrawingSurface Shared(string key, double w, double h, double scale, Action<Painter> draw)
    {
        if (!_shared.TryGetValue(key, out var surface))
        {
            surface = Draw(w, h, scale, draw);
            _shared[key] = surface;
        }
        return surface;
    }

    /// <summary>What a shared picture's colours depend on.</summary>
    static string Look(BoardTheme theme) =>
        theme.IsHighContrast ? $"hc {theme.Highlight} {theme.HighlightText} {theme.ButtonFace} {theme.ButtonText}" : theme.IsDark ? "dark" : "light";
}
