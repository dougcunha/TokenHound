using TokenHound.App.Presentation;
using TokenHound.App.UI.Placement;
using TokenHound.Infrastructure.Configuration;

namespace TokenHound.App.Linux.UI.Graphics;

/// <summary>
/// Paints the Windows Bézier HUD notch contour and soft drop shadow via Cairo.
/// </summary>
internal sealed class HudContourCanvas
{
    private const double GUTTER = 14.0;
    private const double BOTTOM_GUTTER = 16.0;
    private const double STROKE_THICKNESS = 1.5;

    private HudContourFrame? _frame;
    private double _scale = 1.0;
    private double _gutterLeft;
    private double _gutterTop;

    public HudContourCanvas()
    {

        Area = Gtk.DrawingArea.New();
        Area.SetDrawFunc(Draw);
    }

    public Gtk.DrawingArea Area { get; }

    public (HudContourFrame? Frame, double OffsetX, double OffsetY) UpdateLayout(
        HudDockMode mode,
        double bodyWidth,
        double bodyHeight)
    {

        _scale = HudScale.Current.Factor;

        var request = new HudContourLayout.Request
        {
            Mode = mode,
            BodyWidth = Math.Max(44.0, bodyWidth),
            BodyHeight = Math.Max(44.0, bodyHeight),
            Width = 0,
            Height = 0,
            StrokeThickness = STROKE_THICKNESS
        };

        var measured = HudContourLayout.Measure(request);
        var sizedRequest = request with { Width = measured.X, Height = measured.Y };
        _frame = HudContourLayout.Create(sizedRequest);

        var (gLeft, gTop, gRight, gBottom) = ResolveGutters(mode);
        _gutterLeft = gLeft;
        _gutterTop = gTop;

        var totalWidth = (int)Math.Ceiling((measured.X * _scale) + gLeft + gRight);
        var totalHeight = (int)Math.Ceiling((measured.Y * _scale) + gTop + gBottom);

        Area.SetSizeRequest(totalWidth, totalHeight);
        Area.QueueDraw();

        if (_frame is null)
            return (null, gLeft, gTop);

        var originX = gLeft + (_frame.BodyOrigin.X * _scale);
        var originY = gTop + (_frame.BodyOrigin.Y * _scale);

        return (_frame, originX, originY);
    }

    private void Draw(
        Gtk.DrawingArea area,
        Cairo.Context context,
        int width,
        int height)
    {

        if (_frame is null)
            return;

        DrawDropShadow(context, _frame);

        context.Save();
        context.Translate(_gutterLeft, _gutterTop);
        context.Scale(_scale, _scale);

        TraceClosedContour(context, _frame);
        // Replace the shadow inside the contour so it does not darken the translucent fill.
        context.Operator = Cairo.Operator.Source;
        var backdrop = HudBackdropPreference.Current;
        context.SetSourceRgba(
            0.094,
            0.094,
            0.106,
            backdrop.IsEnabled ? HudBackdropPreference.TintAlpha(backdrop.Transparency) / 255.0 : 1.0
        );
        context.Fill();

        context.Operator = Cairo.Operator.Over;
        TraceStrokedEdges(context, _frame);
        context.SetSourceRgb(0.247, 0.247, 0.275);
        context.LineWidth = _frame.StrokeThickness;
        context.LineJoin = Cairo.LineJoin.Round;
        context.LineCap = Cairo.LineCap.Round;
        context.Stroke();

        context.Restore();
    }

    private void DrawDropShadow(Cairo.Context context, HudContourFrame frame)
    {

        ReadOnlySpan<(double OffsetY, double Expand, double Alpha)> passes =
        [
            (4.0, 5.0, 0.10),
            (3.0, 3.0, 0.15),
            (2.0, 1.5, 0.22)
        ];

        foreach (var (offsetY, expand, alpha) in passes)
        {

            context.Save();
            context.Translate(_gutterLeft, _gutterTop + offsetY);
            context.Scale(_scale, _scale);

            TraceClosedContour(context, frame);
            context.SetSourceRgba(0.0, 0.0, 0.0, alpha);
            context.FillPreserve();
            context.LineWidth = expand * 2.0;
            context.LineJoin = Cairo.LineJoin.Round;
            context.SetSourceRgba(0.0, 0.0, 0.0, alpha * 0.6);
            context.Stroke();

            context.Restore();
        }
    }

    private static void TraceClosedContour(Cairo.Context context, HudContourFrame frame)
    {

        context.NewPath();
        context.MoveTo(frame.Start.X, frame.Start.Y);

        foreach (var segment in frame.Segments)
            AppendSegment(context, segment);

        context.ClosePath();
    }

    private static void TraceStrokedEdges(Cairo.Context context, HudContourFrame frame)
    {

        context.NewPath();
        var current = frame.Start;
        var hasSubpath = false;

        foreach (var segment in frame.Segments)
        {

            if (segment.IsStroked)
            {

                if (!hasSubpath)
                {

                    context.MoveTo(current.X, current.Y);
                    hasSubpath = true;
                }

                AppendSegment(context, segment);
            }
            else
            {

                hasSubpath = false;
            }

            current = segment.End;
        }
    }

    private static void AppendSegment(Cairo.Context context, HudContourSegment segment)
    {

        if (segment.Control1 is { } c1 && segment.Control2 is { } c2)
        {

            context.CurveTo(
                c1.X,
                c1.Y,
                c2.X,
                c2.Y,
                segment.End.X,
                segment.End.Y
            );

            return;
        }

        context.LineTo(segment.End.X, segment.End.Y);
    }

    private static (double Left, double Top, double Right, double Bottom) ResolveGutters(HudDockMode mode)
        => mode switch
        {
            HudDockMode.TopLeft => (0.0, 0.0, GUTTER, BOTTOM_GUTTER),
            HudDockMode.TopRight => (GUTTER, 0.0, 0.0, BOTTOM_GUTTER),
            HudDockMode.LeftEdge => (0.0, GUTTER, BOTTOM_GUTTER, GUTTER),
            HudDockMode.RightEdge => (BOTTOM_GUTTER, GUTTER, 0.0, GUTTER),
            HudDockMode.Free => (GUTTER, GUTTER, GUTTER, BOTTOM_GUTTER),
            _ => (GUTTER, 0.0, GUTTER, BOTTOM_GUTTER)
        };
}
