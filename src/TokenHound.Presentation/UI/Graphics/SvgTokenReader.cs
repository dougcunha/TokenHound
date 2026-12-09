using System.Globalization;

namespace TokenHound.App.UI.Graphics;

/// <summary>
/// Reads separators, arc flags, and floating-point numbers from compact SVG path data spans.
/// </summary>
internal static class SvgTokenReader
{
    public static void SkipSeparators(ReadOnlySpan<char> span, ref int index)
    {

        while (index < span.Length && (char.IsWhiteSpace(span[index]) || span[index] == ','))
            index++;
    }

    public static bool ReadFlag(ReadOnlySpan<char> span, ref int index)
    {

        SkipSeparators(span, ref index);

        if (index >= span.Length || (span[index] != '0' && span[index] != '1'))
            throw new FormatException($"Expected arc flag at position {index}.");

        return span[index++] == '1';
    }

    public static double ReadNumber(ReadOnlySpan<char> span, ref int index)
    {

        SkipSeparators(span, ref index);

        var start = index;

        if (index < span.Length && (span[index] == '+' || span[index] == '-'))
            index++;

        var seenDot = false;
        var seenDigit = false;

        while (index < span.Length)
        {

            var ch = span[index];

            if (char.IsAsciiDigit(ch))
            {

                seenDigit = true;
                index++;

                continue;
            }

            if (ch == '.' && !seenDot)
            {

                seenDot = true;
                index++;

                continue;
            }

            if ((ch == 'e' || ch == 'E') && seenDigit)
            {

                index++;

                if (index < span.Length && (span[index] == '+' || span[index] == '-'))
                    index++;

                continue;
            }

            break;
        }

        if (!seenDigit)
            throw new FormatException($"Expected number at position {start}.");

        return double.Parse(span[start..index], NumberStyles.Float, CultureInfo.InvariantCulture);
    }
}
