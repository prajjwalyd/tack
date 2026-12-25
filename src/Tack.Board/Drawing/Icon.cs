namespace Tack.Board.Drawing;

/// <summary>
/// One of the board's line icons on its own small grid, as figures of straight
/// lines and small arcs: the unpin cross and the Keep bookmark (18), the copied
/// check (28) and the drop label's arrow (12).
/// </summary>
/// <param name="Grid">The square the figures are drawn on, px.</param>
/// <param name="Stroke">The line's width, px.</param>
/// <param name="Figures">Each figure's points; a closed figure can be filled.</param>
sealed record Icon(float Grid, float Stroke, IconFigure[] Figures)
{
    /// <summary>The unpin button's cross.</summary>
    public static Icon Cross { get; } = new(18, 1.5f,
    [
        new((6.4f, 6.4f), false, [new(11.6f, 11.6f)]),
        new((11.6f, 6.4f), false, [new(6.4f, 11.6f)]),
    ]);

    /// <summary>The Keep button's bookmark; filled while kept.</summary>
    public static Icon Keep { get; } = new(18, 1.5f,
    [
        new((6.6f, 5.1f), true,
        [
            new(11.4f, 5.1f), new(12.2f, 5.9f, 0.8f), new(12.2f, 13.1f), new(9, 11),
            new(5.8f, 13.1f), new(5.8f, 5.9f), new(6.6f, 5.1f, 0.8f),
        ]),
    ]);

    /// <summary>A download arrow above a short line.</summary>
    public static Icon Update { get; } = new(18, 1.5f,
    [
        new((9, 4), false, [new(9, 10.5f)]),
        new((5.8f, 7.6f), false, [new(9, 10.8f), new(12.2f, 7.6f)]),
        new((5, 13.5f), false, [new(13, 13.5f)]),
    ]);

    /// <summary>The corner clear button's broom: a handle, a closed head and two bristles.</summary>
    public static Icon Broom { get; } = new(18, 1.5f,
    [
        new((12.5f, 4.5f), false, [new(8.5f, 9)]),
        new((7, 7.8f), true, [new(11, 11.1f), new(8.2f, 14), new(4, 10.4f)]),
        new((6.8f, 9.8f), false, [new(5.7f, 11.1f)]),
        new((8.5f, 11.3f), false, [new(7.4f, 12.5f)]),
    ]);

    /// <summary>The copied badge's check.</summary>
    public static Icon Check { get; } = new(28, 1.9f, [new((9.6f, 14.4f), false, [new(12.6f, 17.4f), new(18.5f, 10.8f)])]);

    /// <summary>The drop label's down arrow onto a line.</summary>
    public static Icon Arrow { get; } = new(12, 1.5f,
    [
        new((6, 2.2f), false, [new(6, 7.8f)]),
        new((3.6f, 5.6f), false, [new(6, 8), new(8.4f, 5.6f)]),
        new((2.6f, 9.8f), false, [new(9.4f, 9.8f)]),
    ]);
}
