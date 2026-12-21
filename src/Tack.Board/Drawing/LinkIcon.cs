using Tack.Board.Interop;
using Tack.Core.Pinboard.Look;
using Windows.Win32.Graphics.Direct2D;
using Windows.Win32.Graphics.Direct2D.Common;

namespace Tack.Board.Drawing;

/// <summary>
/// A link note's chain link, the XAML board's line icon on a 10 px grid: two
/// rounded links and the bar between them, stroked 1.1 px with round ends.
/// </summary>
static unsafe class LinkIcon
{
    public const float Size = 10;
    const float Stroke = 1.1f;
    const float Bend = 1.6f;

    /// <summary>Draws the icon with its grid's top left at (<paramref name="x"/>, <paramref name="y"/>).</summary>
    public static void Draw(Painter painter, float x, float y, Rgba colour)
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
            Figures(sink, x, y);
            sink->Close();
            var round = new D2D1_STROKE_STYLE_PROPERTIES
            {
                startCap = D2D1_CAP_STYLE.D2D1_CAP_STYLE_ROUND,
                endCap = D2D1_CAP_STYLE.D2D1_CAP_STYLE_ROUND,
                lineJoin = D2D1_LINE_JOIN.D2D1_LINE_JOIN_ROUND,
                miterLimit = 10,
            };
            factory->CreateStrokeStyle(&round, null, 0, &style);
            painter.Stroke((ID2D1Geometry*)path, style, Stroke, colour);
        }
        finally
        {
            Native.Clear(ref style);
            Native.Clear(ref sink);
            Native.Clear(ref path);
            Native.Release(factory);
        }
    }

    static void Figures(ID2D1GeometrySink* sink, float x, float y)
    {
        Begin(sink, x, y, 4.3f, 5.7f);
        Line(sink, x, y, 5.7f, 4.3f);
        sink->EndFigure(D2D1_FIGURE_END.D2D1_FIGURE_END_OPEN);
        Begin(sink, x, y, 3.6f, 4.2f);
        Line(sink, x, y, 2.5f, 5.3f);
        Arc(sink, x, y, 4.7f, 7.5f);
        Line(sink, x, y, 5.8f, 6.4f);
        sink->EndFigure(D2D1_FIGURE_END.D2D1_FIGURE_END_OPEN);
        Begin(sink, x, y, 6.4f, 5.8f);
        Line(sink, x, y, 7.5f, 4.7f);
        Arc(sink, x, y, 5.3f, 2.5f);
        Line(sink, x, y, 4.2f, 3.6f);
        sink->EndFigure(D2D1_FIGURE_END.D2D1_FIGURE_END_OPEN);
    }

    static D2D_POINT_2F Point(float x, float y, float px, float py) => new() { x = x + px, y = y + py };

    static void Begin(ID2D1GeometrySink* sink, float x, float y, float px, float py) =>
        sink->BeginFigure(Point(x, y, px, py), D2D1_FIGURE_BEGIN.D2D1_FIGURE_BEGIN_HOLLOW);

    static void Line(ID2D1GeometrySink* sink, float x, float y, float px, float py) => sink->AddLine(Point(x, y, px, py));

    static void Arc(ID2D1GeometrySink* sink, float x, float y, float px, float py)
    {
        var arc = new D2D1_ARC_SEGMENT
        {
            point = Point(x, y, px, py),
            size = new D2D_SIZE_F { width = Bend, height = Bend },
            sweepDirection = D2D1_SWEEP_DIRECTION.D2D1_SWEEP_DIRECTION_COUNTER_CLOCKWISE,
            arcSize = D2D1_ARC_SIZE.D2D1_ARC_SIZE_SMALL,
        };
        sink->AddArc(&arc);
    }
}