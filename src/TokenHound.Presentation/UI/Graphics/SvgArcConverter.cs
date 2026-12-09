namespace TokenHound.App.UI.Graphics;

/// <summary>
/// Converts SVG elliptical arc segments into cubic Bézier curves per W3C SVG F.6.5–F.6.6.
/// </summary>
internal static class SvgArcConverter
{
    public static void AppendArc(
        List<SvgPathCommand> commands,
        double x1,
        double y1,
        double rx,
        double ry,
        double angleDegrees,
        bool largeArc,
        bool sweep,
        double x2,
        double y2,
        Action<double, double> trackPoint)
    {

        if (x1 == x2 && y1 == y2)
            return;

        if (rx == 0.0 || ry == 0.0)
        {

            commands.Add(new SvgPathCommand(SvgCommandKind.LineTo, 0, 0, 0, 0, x2, y2));
            trackPoint(x2, y2);

            return;
        }

        rx = Math.Abs(rx);
        ry = Math.Abs(ry);

        var phi = angleDegrees * Math.PI / 180.0;
        var cosPhi = Math.Cos(phi);
        var sinPhi = Math.Sin(phi);
        var dx2 = (x1 - x2) * 0.5;
        var dy2 = (y1 - y2) * 0.5;
        var x1p = (cosPhi * dx2) + (sinPhi * dy2);
        var y1p = (-sinPhi * dx2) + (cosPhi * dy2);

        ScaleRadii(ref rx, ref ry, x1p, y1p);

        var (cx, cy, cxp, cyp) = ComputeCenter(
            x1,
            y1,
            x2,
            y2,
            x1p,
            y1p,
            rx,
            ry,
            cosPhi,
            sinPhi,
            largeArc,
            sweep
        );

        var theta1 = VectorAngle(1.0, 0.0, (x1p - cxp) / rx, (y1p - cyp) / ry);
        var deltaTheta = VectorAngle(
            (x1p - cxp) / rx,
            (y1p - cyp) / ry,
            (-x1p - cxp) / rx,
            (-y1p - cyp) / ry
        );

        if (!sweep && deltaTheta > 0.0)
            deltaTheta -= Math.PI * 2.0;
        else if (sweep && deltaTheta < 0.0)
            deltaTheta += Math.PI * 2.0;

        EmitCubicSegments(
            commands,
            cx,
            cy,
            rx,
            ry,
            cosPhi,
            sinPhi,
            theta1,
            deltaTheta,
            trackPoint
        );
    }

    private static void ScaleRadii(
        ref double rx,
        ref double ry,
        double x1p,
        double y1p)
    {

        var lambda = ((x1p * x1p) / (rx * rx)) + ((y1p * y1p) / (ry * ry));

        if (lambda > 1.0)
        {

            var scale = Math.Sqrt(lambda);
            rx *= scale;
            ry *= scale;
        }
    }

    private static (double Cx, double Cy, double Cxp, double Cyp) ComputeCenter(
        double x1,
        double y1,
        double x2,
        double y2,
        double x1p,
        double y1p,
        double rx,
        double ry,
        double cosPhi,
        double sinPhi,
        bool largeArc,
        bool sweep)
    {

        var rx2 = rx * rx;
        var ry2 = ry * ry;
        var x1p2 = x1p * x1p;
        var y1p2 = y1p * y1p;
        var numerator = Math.Max(0.0, (rx2 * ry2) - (rx2 * y1p2) - (ry2 * x1p2));
        var denominator = (rx2 * y1p2) + (ry2 * x1p2);
        var sign = largeArc == sweep ? -1.0 : 1.0;
        var factor = denominator == 0.0 ? 0.0 : sign * Math.Sqrt(numerator / denominator);
        var cxp = factor * rx * y1p / ry;
        var cyp = -factor * ry * x1p / rx;
        var cx = (cosPhi * cxp) - (sinPhi * cyp) + ((x1 + x2) * 0.5);
        var cy = (sinPhi * cxp) + (cosPhi * cyp) + ((y1 + y2) * 0.5);

        return (cx, cy, cxp, cyp);
    }

    private static void EmitCubicSegments(
        List<SvgPathCommand> commands,
        double cx,
        double cy,
        double rx,
        double ry,
        double cosPhi,
        double sinPhi,
        double theta1,
        double deltaTheta,
        Action<double, double> trackPoint)
    {

        var segments = Math.Max(1, (int)Math.Ceiling(Math.Abs(deltaTheta) / (Math.PI * 0.5)));
        var step = deltaTheta / segments;
        var alpha = (4.0 / 3.0) * Math.Tan(step * 0.25);

        for (var i = 0; i < segments; i++)
        {

            var t1 = theta1 + (i * step);
            var t2 = t1 + step;
            var cos1 = Math.Cos(t1);
            var sin1 = Math.Sin(t1);
            var cos2 = Math.Cos(t2);
            var sin2 = Math.Sin(t2);

            var (c1x, c1y) = Map(
                cx,
                cy,
                rx,
                ry,
                cosPhi,
                sinPhi,
                cos1 - (alpha * sin1),
                sin1 + (alpha * cos1)
            );
            var (c2x, c2y) = Map(
                cx,
                cy,
                rx,
                ry,
                cosPhi,
                sinPhi,
                cos2 + (alpha * sin2),
                sin2 - (alpha * cos2)
            );
            var (ex, ey) = Map(
                cx,
                cy,
                rx,
                ry,
                cosPhi,
                sinPhi,
                cos2,
                sin2
            );

            commands.Add(new SvgPathCommand(SvgCommandKind.CubicTo, c1x, c1y, c2x, c2y, ex, ey));
            trackPoint(c1x, c1y);
            trackPoint(c2x, c2y);
            trackPoint(ex, ey);
        }
    }

    private static (double X, double Y) Map(
        double cx,
        double cy,
        double rx,
        double ry,
        double cosPhi,
        double sinPhi,
        double ux,
        double uy)
        => (cx + (cosPhi * rx * ux) - (sinPhi * ry * uy), cy + (sinPhi * rx * ux) + (cosPhi * ry * uy));

    private static double VectorAngle(
        double ux,
        double uy,
        double vx,
        double vy)
        => Math.Atan2((ux * vy) - (uy * vx), (ux * vx) + (uy * vy));
}
