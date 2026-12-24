using Microsoft.AspNetCore.Components;
using System;
using System.Text;

namespace Soenneker.Quark;

public partial class Chart
{
    private bool IsAnalytical => Type == ChartType.Histogram || Type == ChartType.Ecdf || Type == ChartType.RangeBar ||
        Type == ChartType.Violin || Type == ChartType.Contour || Type == ChartType.ParallelCoordinates || Type == ChartType.Tornado;

    private static ChartInterval? Bounds(ChartSeries series, int index) =>
        index < series.Intervals.Count && series.Intervals[index] is { } bounds &&
        double.IsFinite(bounds.Low) && double.IsFinite(bounds.High) && bounds.Low <= bounds.High ? bounds : null;

    private string IntervalPath(ChartSeries series, bool band, int barPosition = -1)
    {
        var path = (_pathBuilder ??= new StringBuilder()).Clear();
        for (int i = VisibleStart; i <= VisibleEnd; i++)
        {
            if (ValueAt(series, i) is null || Bounds(series, i) is not { } bounds) continue;
            if (!band)
            {
                double x = CategoryCenter(i);
                if (barPosition >= 0 && !Options.Stacked)
                {
                    var bar = GetBarRect(barPosition, i, 0);
                    x = bar.X + bar.Width / 2;
                }
                double y = ValueY(bounds.High);
                path.Append('M').AppendChartNumber(x - 5).Append(' ').AppendChartNumber(y)
                    .Append("h10m-5 0V").AppendChartNumber(ValueY(bounds.Low)).Append("m-5 0h10");
                continue;
            }

            int start = i;
            while (i < VisibleEnd && ValueAt(series, i + 1) != null && Bounds(series, i + 1) != null) i++;
            for (int j = start; j <= i; j++)
                path.Append(j == start ? 'M' : 'L').AppendChartNumber(CategoryCenter(j)).Append(' ').AppendChartNumber(ValueY(series.Intervals[j]!.Value.High));
            for (int j = i; j >= start; j--)
                path.Append('L').AppendChartNumber(CategoryCenter(j)).Append(' ').AppendChartNumber(ValueY(series.Intervals[j]!.Value.Low));
            path.Append('Z');
        }
        return path.ToString();
    }

    /// <summary>Optional shared cursor and brush state for charts using the same X units.</summary>
    [Parameter] public ChartLink? Link { get; set; }
    private ChartLink? _boundLink;

    private void BindLink(ChartLink? link)
    {
        if (ReferenceEquals(link, _boundLink)) return;
        if (_boundLink != null)
        {
            _boundLink.CursorChanged -= ReceiveCursor;
            _boundLink.RangeChanged -= ReceiveRange;
        }
        _boundLink = link;
        if (link == null) return;
        link.CursorChanged += ReceiveCursor;
        link.RangeChanged += ReceiveRange;
    }

    private double Coordinate(int index) => XValues?[index] ?? index;

    private int Nearest(double x)
    {
        int left = 0, right = PointCount - 1;
        while (left < right)
        {
            int mid = left + (right - left) / 2;
            if (Coordinate(mid) < x) left = mid + 1;
            else right = mid;
        }
        return left > 0 && x - Coordinate(left - 1) < Coordinate(left) - x ? left - 1 : left;
    }

    private void ReceiveCursor(Chart source, double? x)
    {
        if (source == this || IsLoading || PointCount == 0) return;
        _hoveredIndex = x is double value && value >= Coordinate(VisibleStart) && value <= Coordinate(VisibleEnd) ? Nearest(value) : null;
        _hoveredSeries = null;
        RebuildTooltipState();
        Refresh();
    }

    private void ReceiveRange(Chart source, double? low, double? high)
    {
        if (source == this || IsLoading || PointCount == 0) return;
        int? start = low.HasValue ? Nearest(low.Value) : null;
        int? end = high.HasValue ? Nearest(high.Value) : null;
        if (start.HasValue && start == end) return;
        _zoomStartIndex = start;
        _zoomEndIndex = end;
        _hoveredIndex = null;
        ClearRangeSelection();
        Recalculate();
        Refresh();
    }
}
