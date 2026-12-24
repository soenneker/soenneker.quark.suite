using System;
using System.Globalization;
using System.Text;

namespace Soenneker.Quark;

internal static class ChartNumberFormatting
{
    internal const string TotalOutOfRange = "The chart total exceeds the supported numeric range.";

    internal static double Fraction(double value, double low, double high)
    {
        if (high == low) return .5;
        double range = high - low;
        return double.IsFinite(range) ? (value - low) / range
            : (value * .5 - low * .5) / (high * .5 - low * .5);
    }

    internal static string Format(double value)
    {
        Span<char> buffer = stackalloc char[32];
        return TryFormat(value, buffer, out int length)
            ? new string(buffer[..length])
            : value.ToString("0.###", CultureInfo.InvariantCulture);
    }

    internal static StringBuilder AppendChartNumber(this StringBuilder builder, double value)
    {
        Span<char> buffer = stackalloc char[32];
        return TryFormat(value, buffer, out int length)
            ? builder.Append(buffer[..length])
            : builder.Append(value.ToString("0.###", CultureInfo.InvariantCulture));
    }

    private static bool TryFormat(double value, Span<char> buffer, out int length)
    {
        // SVG coordinates normally fit in integer thousandths. Custom numeric
        // formatting rounds significant digits before applying the format, so
        // defer ambiguous half steps and unusually large values to the runtime.
        double scaled = Math.Abs(value) * 1000;
        if (scaled <= 1_000_000_000)
        {
            uint units = (uint)(scaled + .5);
            if (Math.Abs(scaled - units) < .49999)
            {
                int start = double.IsNegative(value) ? 1 : 0;
                if (start != 0) buffer[0] = '-';
                (units / 1000).TryFormat(buffer[start..], out int digits, provider: CultureInfo.InvariantCulture);
                length = start + digits;
                uint fraction = units % 1000;
                if (fraction == 0) return true;
                buffer[length++] = '.';
                buffer[length++] = (char)('0' + fraction / 100);
                if (fraction % 100 != 0)
                {
                    buffer[length++] = (char)('0' + fraction / 10 % 10);
                    if (fraction % 10 != 0) buffer[length++] = (char)('0' + fraction % 10);
                }
                return true;
            }
        }
        return value.TryFormat(buffer, out length, "0.###", CultureInfo.InvariantCulture);
    }
}
