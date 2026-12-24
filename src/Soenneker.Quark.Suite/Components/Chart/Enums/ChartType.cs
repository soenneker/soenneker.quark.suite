using Soenneker.Gen.EnumValues;

namespace Soenneker.Quark;

/// <summary>Specifies how a chart series is rendered.</summary>
[EnumValue]
public sealed partial class ChartType
{
    public static readonly ChartType Line = new(0);
    public static readonly ChartType Area = new(1);
    public static readonly ChartType Bar = new(2);
    public static readonly ChartType Pie = new(3);
    public static readonly ChartType Donut = new(4);
    public static readonly ChartType Scatter = new(5);
    public static readonly ChartType Bubble = new(6);
    public static readonly ChartType Radar = new(7);
    public static readonly ChartType Heatmap = new(8);
    public static readonly ChartType Treemap = new(9);
    public static readonly ChartType Sankey = new(10);
    public static readonly ChartType Funnel = new(11);
    public static readonly ChartType Candlestick = new(12);
    public static readonly ChartType BoxPlot = new(13);
    public static readonly ChartType Waterfall = new(14);

    /// <summary>Groups each series of observations into equal-width bins using a shared domain.</summary>
    public static readonly ChartType Histogram = new(15);

    /// <summary>Draws the central values and fills the bounds supplied through ChartSeries.Intervals.</summary>
    public static readonly ChartType RangeArea = new(16);

    /// <summary>Plots the fraction of finite observations less than or equal to each sample.</summary>
    public static readonly ChartType Ecdf = new(17);

    /// <summary>Draws a task per series using its first two values as start and finish coordinates.</summary>
    public static readonly ChartType RangeBar = new(18);

    /// <summary>Compares Gaussian kernel density estimates and medians, one per series.</summary>
    public static readonly ChartType Violin = new(19);

    /// <summary>Draws isolines on an evenly spaced grid. Series are rows from bottom to top and labels identify columns.</summary>
    public static readonly ChartType Contour = new(20);

    /// <summary>Connects each complete series across independent axes named by Labels.</summary>
    public static readonly ChartType ParallelCoordinates = new(21);

    /// <summary>Compares the first two values of each series against TornadoBaseline, ordered by descending spread.</summary>
    public static readonly ChartType Tornado = new(22);
}
