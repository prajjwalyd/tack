namespace Tack.Board.Drawing;

/// <summary>
/// The corner buttons' icons, from Microsoft's Fluent UI System Icons (MIT,
/// Assets/Icons/LICENSE.txt): the numbers of their SVG files, on the same
/// grid of 16. They are outlines to fill; a stroke only makes them bolder.
/// </summary>
static class FluentIcons
{
    /// <summary>Clear board: broom_16_regular, a little bolder, as its lines are thin at this size.</summary>
    public static Icon Broom { get; } = new(16, 0.4f,
    [
        new((14.85f, 1.15f), true,
        [
            new(14.15f, 1.15f, 0.5f, Back: true), new(9.48f, 5.82f), new(4.65f, 6.19f, 3.7f, Back: true),
            new(3.97f, 6.83f), new(1.29f, 8.04f), new(1.15f, 8.85f, 0.5f, Back: true), new(7.15f, 14.85f),
            new(7.95f, 14.71f, 0.5f, Back: true), new(9.17f, 12.04f), new(9.85f, 11.35f),
            new(10.18f, 6.52f, 3.7f, Back: true), new(14.85f, 1.85f), new(14.85f, 1.15f, 0.5f, Back: true),
        ]),
        new((4.15f, 7.85f), true, [new(8.15f, 11.85f), new(7.35f, 13.64f), new(2.36f, 8.66f)]),
        new((8.75f, 11.05f), true, [new(4.97f, 7.25f), new(5.34f, 6.91f), new(5.35f, 6.89f), new(9.15f, 10.64f, 2.67f, Large: true)]),
    ]);

    /// <summary>A new version: arrow_sync_16_filled, the two circling arrows Settings has at Updates.</summary>
    public static Icon Update { get; } = new(16, 0,
    [
        new((6.97f, 0.47f), true,
        [
            new(8.03f, 0.47f, 0.75f), new(9.78f, 2.22f), new(9.78f, 3.28f, 0.75f), new(8.03f, 5.03f),
            new(6.97f, 3.97f, 0.75f), new(7.4f, 3.54f), new(5.12f, 11.46f, 4.5f, Back: true),
            new(4.16f, 12.61f, 0.75f), new(7.46f, 2.02f, 5.99f), new(6.97f, 1.53f), new(6.97f, 0.47f, 0.75f),
        ]),
        new((10.78f, 3.49f), true,
        [
            new(11.84f, 3.39f, 0.75f), new(8.54f, 13.98f, 5.99f), new(9.03f, 14.47f),
            new(7.97f, 15.53f, 0.75f, Large: true), new(6.22f, 13.78f), new(6.22f, 12.72f, 0.75f), new(7.97f, 10.97f),
            new(9.03f, 12.03f, 0.75f), new(8.6f, 12.46f), new(10.88f, 4.54f, 4.5f, Back: true),
            new(10.78f, 3.49f, 0.75f),
        ]),
    ]);
}
