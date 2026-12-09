namespace TokenHound.App.UI.Graphics;

/// <summary>
/// Fill rule used to interior-fill closed subpaths of a vector glyph.
/// </summary>
public enum SvgFillRule
{
    /// <summary>Even-odd fill rule (WPF <c>F0</c>).</summary>
    EvenOdd,

    /// <summary>Non-zero winding fill rule (WPF <c>F1</c>).</summary>
    NonZero
}

/// <summary>
/// Primitive drawing instruction emitted by <see cref="SvgPathParser"/>.
/// </summary>
public enum SvgCommandKind
{
    /// <summary>Starts a new subpath at <c>(X3, Y3)</c>.</summary>
    MoveTo,

    /// <summary>Draws a straight line segment to <c>(X3, Y3)</c>.</summary>
    LineTo,

    /// <summary>Draws a cubic Bézier curve using control points <c>(X1, Y1)</c>, <c>(X2, Y2)</c> to <c>(X3, Y3)</c>.</summary>
    CubicTo,

    /// <summary>Closes the current subpath.</summary>
    Close
}

/// <summary>
/// Single normalized drawing command inside an <see cref="SvgPathGeometry"/>.
/// </summary>
public readonly record struct SvgPathCommand(
    SvgCommandKind Kind,
    double X1,
    double Y1,
    double X2,
    double Y2,
    double X3,
    double Y3
);

/// <summary>
/// Parsed vector geometry with bounding box and fill rule.
/// </summary>
public sealed record SvgPathGeometry(
    SvgFillRule FillRule,
    IReadOnlyList<SvgPathCommand> Commands,
    double MinX,
    double MinY,
    double MaxX,
    double MaxY
)
{
    /// <summary>Gets the bounding box width.</summary>
    public double Width
        => MaxX - MinX;

    /// <summary>Gets the bounding box height.</summary>
    public double Height
        => MaxY - MinY;
}
