using Microsoft.AspNetCore.Components;
using System;
using System.Buffers;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using static Soenneker.Quark.ChartNumberFormatting;

namespace Soenneker.Quark;

public partial class AnalyticalChart
{
    [Parameter] public ChartType Type { get; set; } = ChartType.Histogram;
    [Parameter] public ChartOptions Options { get; set; } = new();
    [Parameter] public IReadOnlyList<ChartSeries> Series { get; set; } = [];
    [Parameter] public IReadOnlyList<string> Labels { get; set; } = [];
    [Parameter] public string? AriaLabel { get; set; }

    private readonly List<(string Path, string Color, string Label, bool Fill)> _marks = [];
    private readonly List<(double X, double Y, string Text, string Anchor)> _labels = [];
    private readonly List<(string Label, string Color)> _legend = [];
    private readonly List<string> _grid = [];
    private double Left => Math.Max(Options.PaddingLeft, Type == ChartType.RangeBar || Type == ChartType.Tornado ? 132 : 54);
    private double Right => Options.Width - Math.Max(Options.PaddingRight, 42);
    private double Top => Math.Max(Options.PaddingTop, 26);
    private double Bottom => Options.Height - Math.Max(Options.PaddingBottom, 36);
    private double Width => Right - Left;
    private double Height => Bottom - Top;
    private static string F(double v) => Format(v);
    private string Color(int i) => Options.Palette.Count == 0 ? "var(--series-1)" : Options.Palette[i % Options.Palette.Count];
    private string Name(int i) => i < Labels.Count ? Options.FormatLabel(Labels[i]) : (i + 1).ToString();
    private string XText(double v) => Options.XValueFormatter?.Invoke(v) ?? Options.FormatValue(v);
    private static string Point(double x, double y) => $"{F(x)} {F(y)}";
    private static string Rect(double x, double y, double right, double bottom) => $"M{Point(x,y)}H{F(right)}V{F(bottom)}H{F(x)}Z";

    protected override void OnParametersSet()
    {
        _legend.Clear();
        _grid.Clear();
        _marks.Clear();
        _labels.Clear();
        var rows = Series.Where(s => !s.Hidden).ToArray();
        if (rows.Length == 0 || Width <= 0 || Height <= 0) return;
        if (Type == ChartType.Contour) Contours(rows);
        else if (Type == ChartType.ParallelCoordinates) ParallelAxes(rows);
        else if (Type == ChartType.RangeBar || Type == ChartType.Tornado) Ranges(rows);
        else Distributions(rows);
    }

    private void Axis(double low, double high, bool horizontal, Func<double, string> format)
    {
        if (horizontal ? !Options.ShowXAxis : !Options.ShowYAxis) return;
        for (int i = 0; i <= 4; i++)
        {
            double t = i / 4d;
            double x = Left + Width * t, y = Bottom - Height * t;
            string text = format(double.Lerp(low, high, t));
            _labels.Add(horizontal ? (x, Bottom + 20, text, "middle") : (Left - 8, y, text, "end"));
            if (Options.ShowGrid)
                _grid.Add(horizontal ? $"M{Point(x,Top)}V{F(Bottom)}" : $"M{Point(Left,y)}H{F(Right)}");
        }
    }

    private readonly StringBuilder _path = new();

    private static int Scan(ChartSeries row, ref double low, ref double high)
    {
        int count = 0;
        var values = row.Values;
        for (int i = 0; i < values.Count; i++)
        {
            if (values[i] is not double sample || !double.IsFinite(sample)) continue;
            low = Math.Min(low, sample);
            high = Math.Max(high, sample);
            count++;
        }
        return count;
    }

    private void Distributions(ChartSeries[] rows)
    {
        double low = double.PositiveInfinity, high = double.NegativeInfinity;
        int groupCount = 0, maxCount = 0;
        foreach (var row in rows)
        {
            int count = Scan(row, ref low, ref high);
            if (count == 0) continue;
            rows[groupCount++] = row;
            maxCount = Math.Max(maxCount, count);
        }
        if (groupCount == 0) return;
        if (low == high)
        {
            double pad = Math.Max(.5, Math.Abs(low) * .05);
            low = Math.Max(double.MinValue, low - pad);
            high = Math.Min(double.MaxValue, high + pad);
        }
        if (Type == ChartType.Violin)
            Axis(low, high, false, Options.FormatValue);
        else
        {
            for (int i = 0; i < groupCount; i++)
                _legend.Add((rows[i].Name, rows[i].Color ?? Color(i)));
            Axis(low, high, true, XText);
            if (Type == ChartType.Histogram)
            {
                Histogram(rows.AsSpan(0, groupCount), low, high, maxCount);
                return;
            }
            Axis(0, 1, false, v => v.ToString("P0"));
        }

        var buffer = ArrayPool<double>.Shared.Rent(maxCount);
        try
        {
            for (int i = 0; i < groupCount; i++)
            {
                var row = rows[i];
                int count = 0;
                for (int j = 0; j < row.Values.Count; j++)
                    if (row.Values[j] is double v && double.IsFinite(v)) buffer[count++] = v;
                var data = buffer.AsSpan(0, count);
                data.Sort();
                if (Type == ChartType.Violin)
                {
                    Violin(row, data, i, groupCount, low, high);
                    continue;
                }
                var path = _path.Clear().Append('M').AppendChartNumber(Left).Append(' ').AppendChartNumber(Bottom);
                for (int j = 0; j < data.Length; j++)
                {
                    if (j + 1 < data.Length && data[j] == data[j + 1]) continue;
                    path.Append('H').AppendChartNumber(Left + Width * Fraction(data[j], low, high))
                        .Append('V').AppendChartNumber(Bottom - Height * ((j + 1d) / data.Length));
                }
                path.Append('H').AppendChartNumber(Right);
                _marks.Add((path.ToString(), row.Color ?? Color(i), $"{row.Name}, {data.Length} observations", false));
            }
        }
        finally
        {
            ArrayPool<double>.Shared.Return(buffer);
        }
    }

    private void Histogram(ReadOnlySpan<ChartSeries> rows, double low, double high, int maxCount)
    {
        int bins = Options.HistogramBins == 0 ? Math.Clamp((int)Math.Ceiling(Math.Sqrt(maxCount)), 1, 100)
            : Math.Clamp(Options.HistogramBins, 1, 1000);
        var counts = new int[checked(rows.Length * bins)];
        int peak = 0;
        for (int i = 0; i < rows.Length; i++)
        {
            var values = rows[i].Values;
            for (int j = 0; j < values.Count; j++)
            {
                if (values[j] is not double sample || !double.IsFinite(sample)) continue;
                int bin = Math.Clamp((int)(Fraction(sample, low, high) * bins), 0, bins - 1);
                peak = Math.Max(peak, ++counts[i * bins + bin]);
            }
        }
        Axis(0, peak, false, v => v.ToString("0.##"));
        double slot = Width / bins / rows.Length;
        for (int i = 0; i < rows.Length; i++)
        for (int j = 0; j < bins; j++)
        {
            int count = counts[i * bins + j];
            if (count == 0) continue;
            double x = Left + (j * rows.Length + i) * slot;
            string bounds = $"{XText(double.Lerp(low, high, (double)j / bins))} – {XText(double.Lerp(low, high, (j + 1d) / bins))}";
            _marks.Add((Rect(x, Bottom - Height * count / peak, x + slot * .96, Bottom),
                rows[i].Color ?? Color(i), $"{rows[i].Name}, {bounds}, count {count}", true));
        }
    }

    private void Violin(ChartSeries row, Span<double> data, int index, int total, double low, double high)
    {
        double slot = Width / total, center = Left + (index + .5) * slot;
        double median = double.Lerp(data[(data.Length - 1) / 2], data[data.Length / 2], .5);
        double mean = 0;
        for (int j = 0; j < data.Length; j++)
        {
            data[j] = Fraction(data[j], low, high);
            mean += data[j];
        }
        mean /= data.Length;
        double variance = 0;
        foreach (double v in data) variance += (v - mean) * (v - mean);
        double sigma = Math.Sqrt(variance / data.Length);
        double bandwidth = Math.Max(.015, 1.06 * sigma * Math.Pow(data.Length, -.2));
        // Gaussian kernel density on a common normalized vertical scale.
        Span<double> density = stackalloc double[101];
        density.Clear();
        AccumulateDensity(data, bandwidth, density);
        double peak = 0;
        foreach (double v in density) peak = Math.Max(peak, v);
        double scale = slot * .4 / peak;
        var path = _path.Clear().Append('M');
        for (int side = 0; side < 2; side++)
        for (int j = 0; j <= 100; j++)
        {
            int k = side == 0 ? j : 100 - j;
            path.AppendChartNumber(center + (side == 0 ? -1 : 1) * density[k] * scale).Append(' ')
                .AppendChartNumber(Bottom - Height * k / 100).Append(' ');
        }
        _marks.Add((path.Append('Z').ToString(), row.Color ?? Color(index), $"{row.Name}, median {Options.FormatValue(median)}", true));
        double y = Bottom - Height * Fraction(median, low, high);
        _marks.Add(($"M{Point(center - 9,y)}h18", "currentColor", Options.FormatValue(median), false));
        if (Options.ShowXAxis) _labels.Add((center, Bottom + 20, row.Name, "middle"));
    }

    internal static void AccumulateDensity(ReadOnlySpan<double> samples, double bandwidth, Span<double> density)
    {
        // On an evenly spaced grid the ratio of consecutive Gaussian weights
        // decreases by a constant factor. Start at the peak and walk outwards
        // so a narrow kernel never has to recover from an underflowed tail.
        int last = density.Length - 1;
        double step = 1 / (last * bandwidth);
        double decay = Math.Exp(-step * step);
        foreach (double sample in samples)
        {
            double position = sample * last;
            int nearest = (int)Math.Round(position);
            double z = (nearest - position) * step;
            double weight = Math.Exp(-.5 * z * z);
            density[nearest] += weight;

            double ratio = Math.Exp(-step * (z + .5 * step));
            double current = weight;
            for (int j = nearest + 1; j <= last; j++)
            {
                current *= ratio;
                density[j] += current;
                ratio *= decay;
            }
            ratio = Math.Exp(step * (z - .5 * step));
            current = weight;
            for (int j = nearest - 1; j >= 0; j--)
            {
                current *= ratio;
                density[j] += current;
                ratio *= decay;
            }
        }
    }

    private void Ranges(ChartSeries[] rows)
    {
        bool tornado = Type == ChartType.Tornado;
        var ranges = rows.Where(r => r.Values.Count >= 2 && r.Values[0] is double a && double.IsFinite(a)
            && r.Values[1] is double b && double.IsFinite(b))
            .Select(r => (Row: r, A: r.Values[0]!.Value, B: r.Values[1]!.Value));
        if (tornado) ranges = ranges.OrderByDescending(r => Math.Abs(r.B - r.A));
        var items = ranges.ToArray();
        if (items.Length == 0) return;
        double low = items.Min(r => Math.Min(r.A, r.B)), high = items.Max(r => Math.Max(r.A, r.B));
        if (tornado)
        {
            _legend.Add(("Low input", Color(0)));
            _legend.Add(("High input", Color(1)));
            if (!double.IsFinite(Options.TornadoBaseline)) throw new ArgumentOutOfRangeException(nameof(Options.TornadoBaseline));
            low = Math.Min(low, Options.TornadoBaseline);
            high = Math.Max(high, Options.TornadoBaseline);
        }
        double X(double v) => Left + Width * Fraction(v, low, high);
        Axis(low, high, true, XText);
        double slot = Height / items.Length;
        for (int i = 0; i < items.Length; i++)
        {
            var (row, a, b) = items[i];
            double y = Top + (i + .5) * slot;
            if (Options.ShowYAxis) _labels.Add((Left - 10, y, row.Name, "end"));
            void Bar(double from, double to, string color, double offset)
            {
                double half = offset == 0 ? .32 : .16;
                _marks.Add((Rect(X(from), y + slot * (offset - half), X(to), y + slot * (offset + half)),
                    color, $"{row.Name}, {XText(from)} to {XText(to)}", true));
            }
            if (tornado)
            {
                bool overlap = (a < Options.TornadoBaseline) == (b < Options.TornadoBaseline);
                Bar(Options.TornadoBaseline, a, row.Color ?? Color(0), overlap ? -.16 : 0);
                Bar(Options.TornadoBaseline, b, Color(1), overlap ? .16 : 0);
            }
            else Bar(a, b, row.Color ?? Color(i), 0);
        }
        if (tornado) _marks.Add(($"M{Point(X(Options.TornadoBaseline),Top)}V{F(Bottom)}", "currentColor", XText(Options.TornadoBaseline), false));
    }

    private void ParallelAxes(ChartSeries[] rows)
    {
        int n = rows.Max(r => r.Values.Count);
        var complete = rows.Where(r => r.Values.Count == n && r.Values.All(v => v is double d && double.IsFinite(d))).ToArray();
        if (n < 2 || complete.Length == 0) return;
        var axes = new (double X, double Low, double High, string Name)[n];
        for (int j = 0; j < n; j++)
        {
            double x = Left + Width * j / (n - 1);
            double low = complete.Min(r => r.Values[j]!.Value), high = complete.Max(r => r.Values[j]!.Value);
            _grid.Add($"M{Point(x,Top)}V{F(Bottom)}");
            _labels.Add((x, Top - 12, Options.FormatValue(high), "middle"));
            _labels.Add((x, Bottom + 10, Options.FormatValue(low), "middle"));
            string name = Name(j);
            _labels.Add((x, Bottom + 27, name, "middle"));
            axes[j] = (x, low, high, name);
        }
        var details = new StringBuilder();
        for (int i = 0; i < complete.Length; i++)
        {
            var row = complete[i];
            _legend.Add((row.Name, row.Color ?? Color(i)));
            details.Clear().Append(row.Name);
            _path.Clear().Append('M');
            for (int j = 0; j < n; j++)
            {
                var axis = axes[j];
                double value = row.Values[j]!.Value;
                _path.AppendChartNumber(axis.X).Append(' ')
                    .AppendChartNumber(Bottom - Height * Fraction(value, axis.Low, axis.High)).Append(' ');
                details.Append(", ").Append(axis.Name).Append(' ').Append(Options.FormatValue(value));
            }
            _marks.Add((_path.ToString(), row.Color ?? Color(i), details.ToString(), false));
        }
    }

    private void Contours(ChartSeries[] rows)
    {
        int n = rows.Max(r => r.Values.Count);
        if (n < 2 || rows.Length < 2) return;
        double low = double.PositiveInfinity, high = double.NegativeInfinity;
        foreach (var row in rows) Scan(row, ref low, ref high);
        if (low >= high) return;
        double dx = Width / (n - 1), dy = Height / (rows.Length - 1);
        for (int j = 0; j < n; j++)
            if (Options.ShowXAxis && j % Math.Max(1, (int)Math.Ceiling((double)n / Math.Max(1, Options.MaximumXAxisLabels))) == 0)
                _labels.Add((Left + dx * j, Bottom + 18, Name(j), "middle"));
        for (int i = 0; i < rows.Length; i++)
            if (Options.ShowYAxis && i % Math.Max(1, (int)Math.Ceiling(rows.Length * 20 / Height)) == 0)
                _labels.Add((Left - 8, Bottom - dy * i, rows[i].Name, "end"));

        // Split each cell about its center to disambiguate saddle points.
        int levels = Math.Clamp(Options.YAxisTicks, 2, 12);
        for (int k = 1; k <= levels; k++)
        {
            double level = (double)k / (levels + 1);
            var path = _path.Clear();
            double threshold = double.Lerp(low, high, level);
            for (int i = 0; i < rows.Length - 1; i++)
            for (int j = 0; j + 1 < Math.Min(rows[i].Values.Count, rows[i + 1].Values.Count); j++)
            {
                if (rows[i].Values[j] is not double a || rows[i].Values[j+1] is not double b ||
                    rows[i+1].Values[j+1] is not double c || rows[i+1].Values[j] is not double d ||
                    !double.IsFinite(a) || !double.IsFinite(b) || !double.IsFinite(c) || !double.IsFinite(d)) continue;
                if ((a < threshold) == (b < threshold) && (a < threshold) == (c < threshold) && (a < threshold) == (d < threshold)) continue;
                double x = Left + dx * j, y = Bottom - dy * i;
                a = Fraction(a, low, high);
                b = Fraction(b, low, high);
                c = Fraction(c, low, high);
                d = Fraction(d, low, high);
                double center = (a + b + c + d) / 4;
                Triangle(x,y,a,x+dx,y,b);
                Triangle(x+dx,y,b,x+dx,y-dy,c);
                Triangle(x+dx,y-dy,c,x,y-dy,d);
                Triangle(x,y-dy,d,x,y,a);

                void Triangle(double x1, double y1, double z1, double x2, double y2, double z2)
                {
                    bool first = true;
                    Edge(x1,y1,z1,x2,y2,z2);
                    Edge(x2,y2,z2,x+dx/2,y-dy/2,center);
                    Edge(x+dx/2,y-dy/2,center,x1,y1,z1);

                    void Edge(double u, double v, double z, double u2, double v2, double zNext)
                    {
                        if ((z < level) == (zNext < level)) return;
                        double t = (level - z) / (zNext - z);
                        path.Append(first ? 'M' : 'L').AppendChartNumber(double.Lerp(u,u2,t)).Append(' ').AppendChartNumber(double.Lerp(v,v2,t));
                        first = false;
                    }
                }
            }
            if (path.Length > 0)
            {
                string label = Options.FormatValue(double.Lerp(low, high, level));
                _legend.Add((label, Color(k - 1)));
                _marks.Add((path.ToString(), Color(k - 1), label, false));
            }
        }
    }
}
