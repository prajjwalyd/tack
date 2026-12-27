using Tack.Board.Interop;
using Tack.Core.Pinboard.Look;
using Windows.Win32.Graphics.Direct2D;
using Windows.Win32.Graphics.Direct2D.Common;

namespace Tack.Board.Drawing;

/// <summary>
/// Draws an <see cref="Icon"/> at the size of its grid or another: stroked
/// with round ends and joins, and its closed figures filled when asked.
/// </summary>
static unsafe class IconDrawer
{
    /// <summary>
    /// Draws <paramref name="icon"/> with its grid's top left at (<paramref name="x"/>,
    /// <paramref name="y"/>), <paramref name="size"/> px across (0: its grid's own).
    /// </summary>
    public static void Draw(Painter painter, Icon icon, float x, float y, Rgba colour, bool fill = false, float size = 0)
    {
        var at = new Place(x, y, size > 0 ? size / icon.Grid : 1);
        ID2D1Factory* factory;
        painter.Context->GetFactory(&factory);
        ID2D1PathGeometry* path = null;
        ID2D1GeometrySink* sink = null;
        ID2D1StrokeStyle* style = null;
        try
        {
            factory->CreatePathGeometry(&path);
            path->Open(&sink);
            foreach (var figure in icon.Figures)
            {
                var begin = fill && figure.Closed ? D2D1_FIGURE_BEGIN.D2D1_FIGURE_BEGIN_FILLED : D2D1_FIGURE_BEGIN.D2D1_FIGURE_BEGIN_HOLLOW;
                sink->BeginFigure(at.Point(figure.Start.X, figure.Start.Y), begin);
                foreach (var segment in figure.Segments)
                {
                    Add(sink, at, segment);
                }
                sink->EndFigure(figure.Closed ? D2D1_FIGURE_END.D2D1_FIGURE_END_CLOSED : D2D1_FIGURE_END.D2D1_FIGURE_END_OPEN);
            }
            sink->Close();
            var round = new D2D1_STROKE_STYLE_PROPERTIES
            {
                startCap = D2D1_CAP_STYLE.D2D1_CAP_STYLE_ROUND,
                endCap = D2D1_CAP_STYLE.D2D1_CAP_STYLE_ROUND,
                lineJoin = D2D1_LINE_JOIN.D2D1_LINE_JOIN_ROUND,
                miterLimit = 10,
            };
            factory->CreateStrokeStyle(&round, null, 0, &style);
            if (fill)
            {
                painter.FillGeometry((ID2D1Geometry*)path, colour);
            }
            if (icon.Stroke > 0)
            {
                painter.Stroke((ID2D1Geometry*)path, style, icon.Stroke * at.Scale, colour);
            }
        }
        finally
        {
            Native.Clear(ref style);
            Native.Clear(ref sink);
            Native.Clear(ref path);
            Native.Release(factory);
        }
    }

    static void Add(ID2D1GeometrySink* sink, Place at, IconSegment segment)
    {
        if (segment.Radius <= 0)
        {
            sink->AddLine(at.Point(segment.X, segment.Y));
            return;
        }
        var arc = new D2D1_ARC_SEGMENT
        {
            point = at.Point(segment.X, segment.Y),
            size = new D2D_SIZE_F { width = segment.Radius * at.Scale, height = segment.Radius * at.Scale },
            sweepDirection = segment.Back ? D2D1_SWEEP_DIRECTION.D2D1_SWEEP_DIRECTION_COUNTER_CLOCKWISE : D2D1_SWEEP_DIRECTION.D2D1_SWEEP_DIRECTION_CLOCKWISE,
            arcSize = segment.Large ? D2D1_ARC_SIZE.D2D1_ARC_SIZE_LARGE : D2D1_ARC_SIZE.D2D1_ARC_SIZE_SMALL,
        };
        sink->AddArc(&arc);
    }

    /// <summary>Where the grid goes: its top left, and px per unit.</summary>
    readonly record struct Place(float X, float Y, float Scale)
    {
        public D2D_POINT_2F Point(float x, float y) => new() { x = X + x * Scale, y = Y + y * Scale };
    }
}
