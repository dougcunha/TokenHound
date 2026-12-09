namespace TokenHound.App.UI.Graphics;

/// <summary>
/// Parses WPF StreamGeometry and SVG path data strings into normalized drawing commands.
/// </summary>
public static class SvgPathParser
{
    /// <summary>
    /// Parses a WPF or SVG path string (supporting optional leading <c>F0</c>/<c>F1</c> fill rules).
    /// </summary>
    /// <param name="pathData">The path data string.</param>
    /// <returns>Normalized vector geometry with bounding box.</returns>
    public static SvgPathGeometry Parse(string pathData)
    {

        ArgumentException.ThrowIfNullOrWhiteSpace(pathData);

        var span = pathData.AsSpan();
        var index = 0;
        var fillRule = ParseFillRule(span, ref index);
        var state = new SvgParseState();

        ParseCommands(span, ref index, state);

        return state.Build(fillRule);
    }

    private static SvgFillRule ParseFillRule(ReadOnlySpan<char> span, ref int index)
    {

        SvgTokenReader.SkipSeparators(span, ref index);

        if (index + 1 < span.Length && (span[index] == 'F' || span[index] == 'f'))
        {

            if (span[index + 1] == '0')
            {

                index += 2;

                return SvgFillRule.EvenOdd;
            }

            if (span[index + 1] == '1')
            {

                index += 2;

                return SvgFillRule.NonZero;
            }
        }

        return SvgFillRule.NonZero;
    }

    private static void ParseCommands(
        ReadOnlySpan<char> span,
        ref int index,
        SvgParseState state)
    {

        var command = '\0';

        while (true)
        {

            SvgTokenReader.SkipSeparators(span, ref index);

            if (index >= span.Length)
                break;

            if (char.IsLetter(span[index]))
            {

                command = span[index++];

                if (command is 'Z' or 'z')
                {

                    state.ClosePath();
                    command = '\0';

                    continue;
                }
            }
            else if (command == '\0')
            {

                throw new FormatException($"Unexpected character '{span[index]}' at position {index}.");
            }

            command = ExecuteCommand(span, ref index, command, state);
        }
    }

    private static char ExecuteCommand(
        ReadOnlySpan<char> span,
        ref int index,
        char command,
        SvgParseState state)
    {

        var isRelative = char.IsLower(command);
        var upper = char.ToUpperInvariant(command);

        switch (upper)
        {
            case 'M':
                var mx = SvgTokenReader.ReadNumber(span, ref index) + (isRelative ? state.CurrentX : 0.0);
                var my = SvgTokenReader.ReadNumber(span, ref index) + (isRelative ? state.CurrentY : 0.0);
                state.MoveTo(mx, my);

                return isRelative ? 'l' : 'L';

            case 'L':
                var lx = SvgTokenReader.ReadNumber(span, ref index) + (isRelative ? state.CurrentX : 0.0);
                var ly = SvgTokenReader.ReadNumber(span, ref index) + (isRelative ? state.CurrentY : 0.0);
                state.LineTo(lx, ly);

                return command;

            case 'H':
                var hx = SvgTokenReader.ReadNumber(span, ref index) + (isRelative ? state.CurrentX : 0.0);
                state.LineTo(hx, state.CurrentY);

                return command;

            case 'V':
                var vy = SvgTokenReader.ReadNumber(span, ref index) + (isRelative ? state.CurrentY : 0.0);
                state.LineTo(state.CurrentX, vy);

                return command;

            case 'C':
                ParseCubic(span, ref index, isRelative, state);

                return command;

            case 'S':
                ParseSmoothCubic(span, ref index, isRelative, state);

                return command;

            case 'Q':
                ParseQuadratic(span, ref index, isRelative, state);

                return command;

            case 'A':
                ParseArc(span, ref index, isRelative, state);

                return command;

            default:
                throw new FormatException($"Unsupported SVG path command '{command}'.");
        }
    }

    private static void ParseCubic(
        ReadOnlySpan<char> span,
        ref int index,
        bool isRelative,
        SvgParseState state)
    {

        var ox = isRelative ? state.CurrentX : 0.0;
        var oy = isRelative ? state.CurrentY : 0.0;
        var x1 = SvgTokenReader.ReadNumber(span, ref index) + ox;
        var y1 = SvgTokenReader.ReadNumber(span, ref index) + oy;
        var x2 = SvgTokenReader.ReadNumber(span, ref index) + ox;
        var y2 = SvgTokenReader.ReadNumber(span, ref index) + oy;
        var x3 = SvgTokenReader.ReadNumber(span, ref index) + ox;
        var y3 = SvgTokenReader.ReadNumber(span, ref index) + oy;

        state.CubicTo(x1, y1, x2, y2, x3, y3);
    }

    private static void ParseSmoothCubic(
        ReadOnlySpan<char> span,
        ref int index,
        bool isRelative,
        SvgParseState state)
    {

        var ox = isRelative ? state.CurrentX : 0.0;
        var oy = isRelative ? state.CurrentY : 0.0;
        var (x1, y1) = state.ReflectedCubicControl();
        var x2 = SvgTokenReader.ReadNumber(span, ref index) + ox;
        var y2 = SvgTokenReader.ReadNumber(span, ref index) + oy;
        var x3 = SvgTokenReader.ReadNumber(span, ref index) + ox;
        var y3 = SvgTokenReader.ReadNumber(span, ref index) + oy;

        state.CubicTo(x1, y1, x2, y2, x3, y3);
    }

    private static void ParseQuadratic(
        ReadOnlySpan<char> span,
        ref int index,
        bool isRelative,
        SvgParseState state)
    {

        var ox = isRelative ? state.CurrentX : 0.0;
        var oy = isRelative ? state.CurrentY : 0.0;
        var qx = SvgTokenReader.ReadNumber(span, ref index) + ox;
        var qy = SvgTokenReader.ReadNumber(span, ref index) + oy;
        var ex = SvgTokenReader.ReadNumber(span, ref index) + ox;
        var ey = SvgTokenReader.ReadNumber(span, ref index) + oy;

        var c1x = state.CurrentX + ((2.0 / 3.0) * (qx - state.CurrentX));
        var c1y = state.CurrentY + ((2.0 / 3.0) * (qy - state.CurrentY));
        var c2x = ex + ((2.0 / 3.0) * (qx - ex));
        var c2y = ey + ((2.0 / 3.0) * (qy - ey));

        state.CubicTo(c1x, c1y, c2x, c2y, ex, ey);
    }

    private static void ParseArc(
        ReadOnlySpan<char> span,
        ref int index,
        bool isRelative,
        SvgParseState state)
    {

        var rx = SvgTokenReader.ReadNumber(span, ref index);
        var ry = SvgTokenReader.ReadNumber(span, ref index);
        var angle = SvgTokenReader.ReadNumber(span, ref index);
        var largeArc = SvgTokenReader.ReadFlag(span, ref index);
        var sweep = SvgTokenReader.ReadFlag(span, ref index);
        var ex = SvgTokenReader.ReadNumber(span, ref index) + (isRelative ? state.CurrentX : 0.0);
        var ey = SvgTokenReader.ReadNumber(span, ref index) + (isRelative ? state.CurrentY : 0.0);

        state.ArcTo(rx, ry, angle, largeArc, sweep, ex, ey);
    }
}
