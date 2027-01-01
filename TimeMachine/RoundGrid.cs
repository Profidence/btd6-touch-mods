using System;

namespace TimeMachine;

/// <summary>
/// Works out which buttons of a long list are in view. There are only as many real buttons as fit on the screen, and the
/// ones that scroll out at one end get used again at the other.
/// </summary>
internal readonly record struct RoundGrid(int Count, int Columns, float Size, float Gap, float Padding, float ViewHeight)
{
    private float Step => Size + Gap;

    public int Rows => (Count + Columns - 1) / Columns;

    public float Width => Columns * Step - Gap;

    public float Height => Math.Max(0, Rows * Step - Gap);

    /// <summary>
    /// How far the whole list can be scrolled
    /// </summary>
    private float Range => Math.Max(0, Height + 2 * Padding - ViewHeight);

    /// <summary>
    /// A row can be partly in view at both ends, which makes it one more than what fits
    /// </summary>
    public int RowsInView => (int) Math.Ceiling(ViewHeight / Step) + 1;

    public int Buttons => RowsInView * Columns;

    /// <param name="position">How far it's scrolled, from 1 at the top to 0 at the bottom</param>
    public int FirstRow(float position)
    {
        var scrolled = (1 - Math.Clamp(position, 0, 1)) * Range;
        return Math.Clamp((int) Math.Floor((scrolled - Padding) / Step), 0, Math.Max(0, Rows - RowsInView));
    }

    /// <summary>
    /// The scroll position that has an item in the middle of the view, or as close to it as possible
    /// </summary>
    public float PositionOf(int index) => Range <= 0
        ? 1
        : 1 - Math.Clamp((Padding + index / Columns * Step + Size / 2 - ViewHeight / 2) / Range, 0, 1);

    /// <summary>
    /// Where an item is, from the middle of the list
    /// </summary>
    public (float X, float Y) Place(int index) => (
        (Size - Width) / 2 + index % Columns * Step,
        (Height - Size) / 2 - index / Columns * Step);
}
