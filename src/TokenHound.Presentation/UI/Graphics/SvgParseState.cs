namespace TokenHound.App.UI.Graphics;

/// <summary>
/// Mutable accumulator used by <see cref="SvgPathParser"/> while building an <see cref="SvgPathGeometry"/>.
/// </summary>
internal sealed class SvgParseState
{
    private readonly List<SvgPathCommand> _commands = [];
    private double _startX;
    private double _startY;
    private double _lastControlX;
    private double _lastControlY;
    private bool _hasLastCubic;
    private double _minX = double.PositiveInfinity;
    private double _minY = double.PositiveInfinity;
    private double _maxX = double.NegativeInfinity;
    private double _maxY = double.NegativeInfinity;

    public double CurrentX { get; private set; }

    public double CurrentY { get; private set; }

    public (double X, double Y) ReflectedCubicControl()
        => _hasLastCubic
            ? ((2.0 * CurrentX) - _lastControlX, (2.0 * CurrentY) - _lastControlY)
            : (CurrentX, CurrentY);

    public void MoveTo(double x, double y)
    {

        _commands.Add(new SvgPathCommand(SvgCommandKind.MoveTo, 0, 0, 0, 0, x, y));
        CurrentX = x;
        CurrentY = y;
        _startX = x;
        _startY = y;
        _hasLastCubic = false;
        Track(x, y);
    }

    public void LineTo(double x, double y)
    {

        _commands.Add(new SvgPathCommand(SvgCommandKind.LineTo, 0, 0, 0, 0, x, y));
        CurrentX = x;
        CurrentY = y;
        _hasLastCubic = false;
        Track(x, y);
    }

    public void CubicTo(
        double x1,
        double y1,
        double x2,
        double y2,
        double x3,
        double y3)
    {

        _commands.Add(new SvgPathCommand(SvgCommandKind.CubicTo, x1, y1, x2, y2, x3, y3));
        _lastControlX = x2;
        _lastControlY = y2;
        CurrentX = x3;
        CurrentY = y3;
        _hasLastCubic = true;
        Track(x1, y1);
        Track(x2, y2);
        Track(x3, y3);
    }

    public void ArcTo(
        double rx,
        double ry,
        double angleDegrees,
        bool largeArc,
        bool sweep,
        double x2,
        double y2)
    {

        SvgArcConverter.AppendArc(
            _commands,
            CurrentX,
            CurrentY,
            rx,
            ry,
            angleDegrees,
            largeArc,
            sweep,
            x2,
            y2,
            Track
        );
        CurrentX = x2;
        CurrentY = y2;
        _hasLastCubic = false;
    }

    public void ClosePath()
    {

        _commands.Add(new SvgPathCommand(SvgCommandKind.Close, 0, 0, 0, 0, 0, 0));
        CurrentX = _startX;
        CurrentY = _startY;
        _hasLastCubic = false;
    }

    public SvgPathGeometry Build(SvgFillRule fillRule)
        => double.IsFinite(_minX)
            ? new SvgPathGeometry(fillRule, _commands, _minX, _minY, _maxX, _maxY)
            : new SvgPathGeometry(fillRule, _commands, 0, 0, 0, 0);

    private void Track(double x, double y)
    {

        if (x < _minX)
            _minX = x;

        if (x > _maxX)
            _maxX = x;

        if (y < _minY)
            _minY = y;

        if (y > _maxY)
            _maxY = y;
    }
}
