using TokenHound.App.UI.Graphics;

namespace TokenHound.App.Linux.UI.Graphics;

/// <summary>
/// Renders parsed <see cref="SvgPathGeometry"/> marks centered and uniformly scaled onto a Cairo surface.
/// </summary>
internal static class CairoGlyphRenderer
{
    public static void Draw(
        Cairo.Context context,
        SvgPathGeometry geometry,
        double centerX,
        double centerY,
        double targetSize,
        double r,
        double g,
        double b,
        double alpha)
    {

        if (geometry.Width <= 0 || geometry.Height <= 0 || targetSize <= 0)
            return;

        var scale = Math.Min(targetSize / geometry.Width, targetSize / geometry.Height);
        var offsetX = centerX - ((geometry.MinX + (geometry.Width * 0.5)) * scale);
        var offsetY = centerY - ((geometry.MinY + (geometry.Height * 0.5)) * scale);

        context.Save();
        context.Translate(offsetX, offsetY);
        context.Scale(scale, scale);
        context.FillRule = geometry.FillRule == SvgFillRule.EvenOdd
            ? Cairo.FillRule.EvenOdd
            : Cairo.FillRule.Winding;
        context.SetSourceRgba(
            r,
            g,
            b,
            alpha
        );

        foreach (var command in geometry.Commands)
        {

            switch (command.Kind)
            {
                case SvgCommandKind.MoveTo:
                    context.MoveTo(command.X3, command.Y3);
                    break;

                case SvgCommandKind.LineTo:
                    context.LineTo(command.X3, command.Y3);
                    break;

                case SvgCommandKind.CubicTo:
                    context.CurveTo(
                        command.X1,
                        command.Y1,
                        command.X2,
                        command.Y2,
                        command.X3,
                        command.Y3
                    );
                    break;

                case SvgCommandKind.Close:
                    context.ClosePath();
                    break;
            }
        }

        context.Fill();
        context.Restore();
    }
}
