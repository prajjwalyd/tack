using Tack.Board.Interop;
using Tack.Core.Pinboard.Look;
using Windows.Win32.Graphics.Direct2D;
using Windows.Win32.Graphics.Direct2D.Common;

namespace Tack.Board.Drawing;

/// <summary>
/// Draws an <see cref="Icon"/> as the XAML board's paths are drawn: stroked
/// with round ends and joins, and its closed figures filled when asked.
/// </summary>
static unsafe class IconDrawer
{
    /// <summary>Draws <paramref name="icon"/> with its grid's top left at (<paramref name="x"/>, <paramref name="y"/>).</summary>
    public static void Draw(Painter painter, Icon icon, float x, float y, Rgba colour, bool fill = false)
    {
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
                sink->BeginFigure(Point(x, y, figure.Start.X, figure.Start.Y), begin);
                foreach (var segment in figure.Segments)
                {
                    Add(sink, x, y, segment);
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
            painter.Stroke((ID2D1Geometry*)path, style, icon.Stroke, colour);
        }
        finally
        {
            Native.Clear(ref style);
            Native.Clear(ref sink);
            Native.Clear(ref path);
            Native.Release(factory);
        }
    }

    static void Add(ID2D1GeometrySink* sink, float x, float y, IconSegment segment)
    {
        if (segment.Radius <= 0)
        {
            sink->AddLine(Point(x, y, segment.X, segment.Y));
            return;
        }
        var arc = new D2D1_ARC_SEGMENT
        {
            point = Point(x, y, segment.X, segment.Y),
            size = new D2D_SIZE_F { width = segment.Radius, height = segment.Radius },
            sweepDirection = D2D1_SWEEP_DIRECTION.D2D1_SWEEP_DIRECTION_CLOCKWISE,
            arcSize = D2D1_ARC_SIZE.D2D1_ARC_SIZE_SMALL,
        };
        sink->AddArc(&arc);
    }

    static D2D_POINT_2F Point(float x, float y, float px, float py) => new() { x = x + px, y = y + py };
}
