using AwesomeAssertions;
using Bunit;
using Soenneker.Bradix;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

namespace Soenneker.Quark.Suite.Tests;

public sealed class ChartRenderTests : BunitContext
{
    private static readonly string[] Labels = ["Jan", "Feb", "Mar"];

    [Test]
    public void Violin_density_matches_direct_gaussian_evaluation()
    {
        double[] samples = [0, .005, .123, .425, .5, .913, .995, 1];
        foreach (double bandwidth in new[] { .015, .05, .25 })
        {
            var density = new double[101];
            AnalyticalChart.AccumulateDensity(samples, bandwidth, density);
            for (int j = 0; j <= 100; j++)
            {
                double expected = samples.Sum(sample => Math.Exp(-.5 * Math.Pow((j / 100d - sample) / bandwidth, 2)));
                density[j].Should().BeApproximately(expected, 1e-12);
            }
        }
    }

    [Test]
    public void Stable_specialized_charts_skip_samples_until_data_version_changes()
    {
        foreach (var type in new[] { ChartType.Histogram, ChartType.Ecdf, ChartType.Heatmap })
        {
            double?[] data = [1, 2, 4];
            var samples = new CountingReadOnlyList<double?>(data);
            ChartSeries[] series = [new("Observations", samples)];
            var chart = Render<Chart>(p => p.Add(c => c.Type, type).Add(c => c.Series, series));
            int reads = samples.ReadCount;
            var initial = chart.Markup;
            chart.Render(p => p.Add(c => c.Series, series));
            samples.ReadCount.Should().Be(reads);
            data[2] = 12;
            chart.Render(p => p.Add(c => c.Series, series).Add(c => c.DataVersion, 1L));
            samples.ReadCount.Should().BeGreaterThan(reads);
            chart.Markup.Should().NotBe(initial);
        }
    }

    [Test]
    public void Bar_hit_targets_reflow_when_the_width_or_horizontal_scale_changes()
    {
        ChartSeries[] series = [new("Runs", new double[] { 2, 3, 4 })];
        var chart = Render<Chart>(p => p.Add(c => c.Type, ChartType.Bar).Add(c => c.Series, series));
        string? Width() => chart.Find("[data-slot=chart-bar]").GetAttribute("width");
        string? Hit() => chart.Find(".quark-chart-hit-area").GetAttribute("width");
        string? initialWidth = Width(), initialHit = Hit();
        chart.Render(p => p.Add(c => c.Options, new ChartOptions { Width = 400 }));
        Width().Should().NotBe(initialWidth);
        Hit().Should().NotBe(initialHit);
        string? resizedWidth = Width();
        chart.Render(p => p.Add(c => c.XValues, new double[] { 1, 2, 10 }));
        Width().Should().NotBe(resizedWidth);
    }

    [Test]
    public void Histogram_includes_upper_endpoint_and_skips_missing_samples()
    {
        ChartSeries[] samples = [new("Runs", new double?[] { 0, null, 1, 2, 2, double.NaN })];
        var chart = Render<Chart>(p => p.Add(c => c.Type, ChartType.Histogram).Add(c => c.Series, samples)
            .Add(c => c.Options, new ChartOptions { HistogramBins = 2 }));
        var bins = chart.FindAll("[data-slot=chart-analysis-mark]");
        bins.Should().HaveCount(2);
        bins[0].GetAttribute("aria-label").Should().EndWith("count 1");
        bins[1].GetAttribute("aria-label").Should().EndWith("count 3");
    }

    [Test]
    public void Logarithmic_axes_space_decades_equally()
    {
        double[] values = [1, 10, 100];
        ChartSeries[] series = [new("Scale", values)];
        var chart = Render<Chart>(p => p.Add(c => c.Series, series).Add(c => c.XValues, values)
            .Add(c => c.Options, new ChartOptions { LogarithmicX = true, LogarithmicY = true }));
        var middle = chart.FindAll(".quark-chart-point")[1];
        middle.GetAttribute("cx").Should().Be("418");
        middle.GetAttribute("cy").Should().Be("149");
    }

    [Test]
    public void Ecdf_groups_ties_into_single_steps()
    {
        ChartSeries[] samples = [new("Runs", new double[] { 3, 1, 1, 2 })];
        var chart = Render<Chart>(p => p.Add(c => c.Type, ChartType.Ecdf).Add(c => c.Series, samples));
        chart.Find("[data-slot=chart-analysis-mark]").GetAttribute("d").Should().Be("M54 282H54V154H406V90H758V26H758");
    }

    [Test]
    public void Mixed_chart_grows_bars_from_zero_and_traces_the_line_with_its_points()
    {
        ChartSeries[] series =
        [
            new("Change", new double[] { 3, -2, 4 }) { Type = ChartType.Bar },
            new("Trend", new double[] { 2, 2, 2 }) { Type = ChartType.Line }
        ];
        var chart = Render<Chart>(p => p.Add(c => c.Series, series).Add(c => c.Labels, Labels)
            .Add(c => c.Options, new ChartOptions { ShowPoints = true }));

        var bars = chart.FindAll("[data-chart-motion='bar']");
        bars.Should().HaveCount(3);
        var baseline = bars[1].GetAttribute("y");
        bars.Select(b => b.GetAttribute("style")).Should().OnlyContain(style => style == $"transform-origin:0 {baseline}px");
        chart.FindAll("[data-chart-motion='trace'] [data-slot='chart-line']").Should().ContainSingle();
        chart.FindAll("[data-chart-motion='trace'] .quark-chart-point").Should().HaveCount(3);
    }

    [Test]
    public void Animation_can_override_options_and_change_without_new_data()
    {
        ChartSeries[] series = [new("A", new double[] { 2, 4, 6 })];
        var options = new ChartOptions { Animate = false };
        foreach (var type in new[] { ChartType.Line, ChartType.Bar, ChartType.Area, ChartType.Pie, ChartType.Donut, ChartType.Heatmap, ChartType.Sankey })
        {
            var chart = Render<Chart>(p => p.Add(c => c.Type, type).Add(c => c.Series, series)
                .Add(c => c.Labels, Labels).Add(c => c.Options, options).Add(c => c.Flows, new ChartFlow[] { new("A", "B", 4) }));
            chart.FindAll("[data-chart-motion]").Should().BeEmpty();
            chart.Render(p => p.Add(c => c.Animate, true));
            var motion = type == ChartType.Bar ? "bar" : type == ChartType.Line || type == ChartType.Area ? "trace"
                : type == ChartType.Pie || type == ChartType.Donut ? "sweep" : type.Name.ToLowerInvariant();
            chart.Find($"[data-chart-motion='{motion}']").Should().NotBeNull();
            chart.Render(p => p.Add(c => c.Animate, false));
            chart.FindAll("[data-chart-motion]").Should().BeEmpty();
        }

        var grouped = Render<GroupedLogChart>(p => p.Add(c => c.Labels, Labels).Add(c => c.Series, series));
        grouped.FindAll("[data-chart-motion]").Should().HaveCount(3);
        grouped.Render(p => p.Add(c => c.Animate, false));
        grouped.FindAll("[data-chart-motion]").Should().BeEmpty();
    }

    [Test]
    public void Specialized_charts_render_their_data_geometry()
    {
        ChartSeries[] series = [new("A", new double[] { 2, 4, 6 }) { Points = [new(1, 2, 4), new(5, 7, 16)] }];
        foreach (var (type, selector, count) in new[]
        {
            (ChartType.Scatter, "circle", 2), (ChartType.Bubble, "circle", 2),
            (ChartType.Radar, "circle", 3), (ChartType.Heatmap, "rect", 3),
            (ChartType.Treemap, "rect", 3), (ChartType.Funnel, "polygon", 3),
            (ChartType.Sankey, "path", 2), (ChartType.Candlestick, "rect", 1),
            (ChartType.BoxPlot, "rect", 1), (ChartType.Waterfall, "rect", 3)
        })
        {
            var chart = Render<Chart>(p => p.Add(c => c.Type, type).Add(c => c.Series, series)
                .Add(c => c.Labels, Labels).Add(c => c.Flows, new ChartFlow[] { new("A", "B", 4), new("B", "C", 4) })
                .Add(c => c.Candles, new ChartCandle[] { new("Day", 4, 8, 2, 6) })
                .Add(c => c.Boxes, new ChartBox[] { new("Group", 1, 2, 3, 4, 5) }));
            chart.Find("svg").GetAttribute("data-chart-motion").Should().Be(type.Name.ToLowerInvariant());
            chart.FindAll($"svg {selector}").Should().HaveCount(count);
            chart.FindAll("svg [tabindex='0'][aria-label]").Should().NotBeEmpty();
            if (type == ChartType.Bubble)
                chart.FindAll("circle").Select(c => c.GetAttribute("r")).Should().Equal("10", "20");
            if (type == ChartType.Waterfall)
                chart.FindAll("svg title").Last().TextContent.Should().Contain("total 12");
        }
    }

    [Test]
    public void Opposite_finite_extremes_produce_finite_chart_coordinates()
    {
        var series = new ChartSeries[] { new("Range", new[] { -double.MaxValue, double.MaxValue }) };
        var chart = Render<Chart>(p => p.Add(c => c.Series, series).Add(c => c.Type, ChartType.Line)
            .Add(c => c.XValues, new[] { -double.MaxValue, double.MaxValue }));
        chart.Markup.Should().NotContain("NaN").And.NotContain("Infinity");
        chart.Render(p => p.Add(c => c.Type, ChartType.Scatter));
        chart.FindAll("circle").Select(c => c.GetAttribute("cx")).Should().Equal("76", "746");
        chart.FindAll("circle").Select(c => c.GetAttribute("cy")).Should().Equal("256", "42");
    }

    [Test]
    public void Explicit_axis_bound_survives_data_outside_the_domain()
    {
        var chart = Render<Chart>(p => p.Add(c => c.Series, new ChartSeries[] { new("Data", new double[] { 1, 2 }) })
            .Add(c => c.Options, new ChartOptions { IncludeZero = false, Minimum = 5 }));
        chart.Find("[data-slot=chart]").GetAttribute("data-scroll-y-min").Should().Be("5");
        chart.Render(p => p.Add(c => c.Options, new ChartOptions { IncludeZero = false, Maximum = -5 }));
        chart.Find("[data-slot=chart]").GetAttribute("data-scroll-y-max").Should().Be("-5");
    }

    [Test]
    public void Unrepresentable_totals_show_a_status_and_recover_with_new_data()
    {
        ChartSeries[] series = [new("A", new[] { double.MaxValue, double.MaxValue }), new("B", new[] { double.MaxValue })];
        var chart = Render<Chart>(p => p.Add(c => c.Type, ChartType.Waterfall).Add(c => c.Series, series));
        chart.Find("[role=status]").TextContent.Should().Contain("numeric range");
        chart.Render(p => p.Add(c => c.Type, ChartType.Bar).Add(c => c.Options, new ChartOptions { Stacked = true }));
        chart.Find("[role=status]").TextContent.Should().Contain("numeric range");
        chart.Render(p => p.Add(c => c.Series, new ChartSeries[] { new("A", new double[] { 1, 2 }), new("B", new double[] { 2, 1 }) }));
        chart.FindAll("[data-slot=chart-bar]").Should().HaveCount(4);
    }

    [Test]
    public void Pie_slices_keep_their_proportions_when_the_raw_sum_overflows()
    {
        ChartSeries[] series = [new("Large", new[] { double.MaxValue, double.MaxValue })];
        var chart = Render<Chart>(p => p.Add(c => c.Type, ChartType.Pie).Add(c => c.Series, series));
        var slices = chart.FindAll("[data-slot=chart-slice]");
        slices.Select(slice => slice.GetAttribute("data-radial-geometry")!.Split(' ')[4]).Should().Equal("180", "180");
    }

    [Test]
    public void Treemap_preserves_column_labels_across_empty_rows_and_nonpositive_cells()
    {
        ChartSeries[] series = [new("First", new[] { 0d, 2, -1 }), new("Empty", new[] { -2d, 0 }),
            new("Last", new[] { 1d, -1, 3 })];
        var chart = Render<Chart>(p => p.Add(c => c.Series, series).Add(c => c.Type, ChartType.Treemap)
            .Add(c => c.Labels, new[] { "Alpha", "Bravo", "Charlie" }));
        chart.FindAll("svg rect").Should().HaveCount(3);
        chart.Markup.Should().Contain("First, Bravo: 2").And.Contain("Last, Alpha: 1").And.Contain("Last, Charlie: 3");
        chart.Find("svg rect").GetAttribute("width").Should().Be("260");
    }

    [Test]
    public void Treemap_sizes_stay_finite_across_extreme_weights()
    {
        ChartSeries[] series = [new("Large", new[] { double.MaxValue, double.MaxValue }),
            new("Mixed", new[] { double.MaxValue, 1, double.Epsilon })];
        var chart = Render<Chart>(p => p.Add(c => c.Series, series).Add(c => c.Type, ChartType.Treemap));
        chart.FindAll("svg rect").Should().HaveCount(5);
        chart.Markup.Should().NotContain("NaN").And.NotContain("Infinity");
        chart.Find("svg rect").GetAttribute("width").Should().Be("260");
    }

    [Test]
    public void Sankey_observes_mutable_inputs_and_keeps_parallel_links_in_order()
    {
        ChartFlow[] flows = [new("A", "B", 1), new("A", "B", 2), new("B", "C", 3), new("C", "A", -1)];
        string suffix = "first";
        string[] colors = ["red", "blue"];
        var options = new ChartOptions { Palette = colors, ValueFormatter = _ => suffix };
        var chart = Render<ChartSankeyPlot>(p => p.Add(c => c.Flows, flows).Add(c => c.Options, options));
        var links = chart.FindAll("path");
        links.Should().HaveCount(3);
        links[0].GetAttribute("stroke-width").Should().Be("90");
        links[1].GetAttribute("stroke-width").Should().Be("180");
        links[2].GetAttribute("stroke").Should().Be("blue");

        colors[0] = "green";
        suffix = "second";
        chart.Render(p => p.Add(c => c.Flows, flows).Add(c => c.Options, options));
        chart.Find("path").GetAttribute("stroke").Should().Be("green");
        chart.Find("path").GetAttribute("aria-label").Should().Contain("second");

        flows[0] = new("A", "B", 4);
        chart.Render(p => p.Add(c => c.Flows, flows));
        chart.Find("path").GetAttribute("stroke-width").Should().Be("180");
        flows[3] = new("C", "A", 1);
        chart.Render(p => p.Add(c => c.Flows, flows));
        chart.Find("[role=status]").TextContent.Should().Contain("acyclic");
    }

    [Test]
    public void Sankey_rejects_cycles_and_recovers_when_links_change()
    {
        var chart = Render<Chart>(p => p.Add(c => c.Type, ChartType.Sankey)
            .Add(c => c.Flows, new ChartFlow[] { new("A", "B", 2), new("B", "A", 2) }));
        chart.Find("[role=status]").TextContent.Should().Contain("acyclic");
        chart.Render(p => p.Add(c => c.Flows, new ChartFlow[] { new("A", "B", 2) }));
        chart.Find("svg path").GetAttribute("aria-label").Should().Contain("A to B");
    }

    public ChartRenderTests()
    {
        Services.AddBradixSuiteAsScoped();
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddDefaultQuarkOptionsAsScoped();
        Services.AddLogging();
        Services.AddQuarkChartScrollAsScoped();
        var module = JSInterop.SetupModule("./_content/Soenneker.Quark.Suite/js/chartscrollinterop.js");
        module.SetupVoid("initialize", _ => true).SetVoidResult();
        module.SetupVoid("destroy", _ => true).SetVoidResult();
    }

    [Test]
    public void Large_charts_bound_marks_and_keep_all_data_accessible_by_page()
    {
        var cut = Render<Chart>(p => p.Add(c => c.Labels, Enumerable.Range(0, 3000).Select(i => i.ToString()).ToArray())
            .Add(c => c.Series, new ChartSeries[] { new("Values", Enumerable.Range(0, 3000).Select(i => (double)i).ToArray()) })
            .Add(c => c.Options, new ChartOptions { MaximumVisiblePoints = 200, AccessiblePageSize = 50, ShowPoints = true }));
        cut.FindAll("table tbody tr").Should().HaveCount(50);
        cut.Find("nav[aria-label='Chart range']").TextContent.Should().Contain("2801").And.Contain("3000");
        cut.Find("nav[aria-label='Chart range'] button").Click();
        cut.Find("nav[aria-label='Chart range']").TextContent.Should().Contain("2601");
        cut.FindAll("nav[aria-label='Chart data pages'] button")[1].Click();
        cut.Find("table tbody tr th").TextContent.Should().Be("50");
        cut.FindAll("table tbody tr").Should().HaveCount(50);
    }

    [Test]
    public void Large_radial_charts_aggregate_overflow_and_bound_keyboard_navigation()
    {
        var cut = Render<Chart>(p => p.Add(c => c.Type, ChartType.Pie)
            .Add(c => c.Labels, Enumerable.Range(0, 1000).Select(i => $"Value {i}").ToArray())
            .Add(c => c.Series, new ChartSeries[] { new("Values", Enumerable.Repeat(1d, 1000).ToArray()) })
            .Add(c => c.Options, new ChartOptions { MaximumVisibleSlices = 8, AccessiblePageSize = 25 }));
        cut.FindAll("[data-slot=chart-slice]").Should().HaveCount(7);
        cut.Find("[data-slot=chart-other-slice]").GetAttribute("aria-label").Should().Contain("993 values");
        cut.FindAll("table tbody tr").Should().HaveCount(25);
        cut.Find("[data-slot=chart-slice]").KeyDown(Key.End);
        cut.Find(".quark-chart-tooltip-label").TextContent.Should().Contain("Value 6");
        cut.FindAll("[data-slot=chart-slice]")[6].KeyDown(new KeyboardEventArgs { Key = "ArrowRight" });
        cut.Find(".quark-chart-tooltip-label").TextContent.Should().Contain("Value 6");
    }

    [Test]
    public void Legend_filters_multiple_series_and_can_restore_all_results()
    {
        var cut = Render<Chart>(p => p.Add(c => c.Labels, Labels)
            .Add(c => c.Series, new ChartSeries[]
            {
                new("API", new double[] { 1, 2, 3 }),
                new("Worker", new double[] { 4, 5, 6 }),
                new("Queue", new double[] { 7, 8, 9 })
            }));

        cut.FindAll(".quark-chart-legend-item")[0].Click();
        cut.FindAll("[data-slot=chart-line]").Should().ContainSingle();
        cut.Find(".quark-chart-legend-item[data-selected=true]").TextContent.Should().Be("API");
        cut.FindAll(".quark-chart-legend-item[aria-pressed=false]").Should().HaveCount(2);
        cut.Find("table").TextContent.Should().NotContain("Worker").And.NotContain("Queue");

        cut.FindAll(".quark-chart-legend-item")[1].Click();
        cut.FindAll("[data-slot=chart-line]").Should().HaveCount(2);
        cut.FindAll(".quark-chart-legend-item[aria-pressed=true]").Should().HaveCount(2);
        cut.Find("table").TextContent.Should().Contain("API").And.Contain("Worker").And.NotContain("Queue");

        cut.FindAll(".quark-chart-legend-item")[0].Click();
        cut.FindAll("[data-slot=chart-line]").Should().ContainSingle();
        cut.Find(".quark-chart-legend-item[data-selected=true]").TextContent.Should().Be("Worker");
        cut.FindAll(".quark-chart-legend-item")[1].Click();
        cut.FindAll("[data-slot=chart-line]").Should().BeEmpty();

        for (var index = 0; index < 3; index++)
            cut.FindAll(".quark-chart-legend-item")[index].Click();
        cut.FindAll("[data-slot=chart-line]").Should().HaveCount(3);
        cut.FindAll(".quark-chart-legend-reset, .quark-chart-legend-item[data-hidden=true]").Should().BeEmpty();
        cut.FindAll(".quark-chart-legend-item")[2].Click();
        cut.FindAll("[data-slot=chart-line]").Should().HaveCount(2);
        cut.FindAll(".quark-chart-legend-item")[2].ClassList.Should().Contain("line-through");
        cut.FindAll(".quark-chart-legend-item").Should().AllSatisfy(item =>
            item.ClassList.Should().NotContain("bg-accent").And.NotContain("font-semibold"));
    }

    [Test]
    public void Loading_replaces_results_and_restores_the_chart_without_stale_tooltips()
    {
        ComponentFactories.AddStub<Spinner>();
        var cut = Render<Chart>(p => p.Add(c => c.Labels, Labels)
            .Add(c => c.Series, new ChartSeries[] { new("Revenue", new double[] { 10, 20, 30 }) }));
        var stageStyle = cut.Find(".quark-chart-stage").GetAttribute("style");
        cut.FindAll(".quark-chart-hit-area")[1].PointerEnter();
        cut.FindAll(".quark-chart-tooltip").Should().ContainSingle();

        cut.Render(p => p.Add(c => c.IsLoading, true));

        cut.Find("[data-slot=chart]").GetAttribute("aria-busy").Should().Be("true");
        cut.Find("[data-slot=chart-loading]").GetAttribute("style").Should().Be(stageStyle);
        cut.FindComponent<Bunit.TestDoubles.Stub<Spinner>>().Should().NotBeNull();
        cut.FindAll(".quark-chart-stage, .quark-chart-empty, .quark-chart-tooltip, table, .quark-chart-legend").Should().BeEmpty();

        cut.Render(p => p.Add(c => c.IsLoading, false));

        cut.Find("[data-slot=chart]").GetAttribute("aria-busy").Should().Be("false");
        cut.FindAll("[data-slot=chart-loading], .quark-chart-tooltip").Should().BeEmpty();
        cut.FindAll(".quark-chart-stage").Should().ContainSingle();
        cut.FindAll("table").Should().ContainSingle();

        cut.Render(p => p.Add(c => c.Series, Array.Empty<ChartSeries>()).Add(c => c.IsLoading, true));
        cut.FindAll("[data-slot=chart-loading]").Should().ContainSingle();
        cut.FindAll(".quark-chart-empty").Should().BeEmpty();
        cut.Render(p => p.Add(c => c.IsLoading, false));
        cut.FindAll(".quark-chart-empty").Should().ContainSingle();
    }

    [Test]
    public void Plot_clip_preserves_strokes_and_hover_markers_at_both_y_bounds()
    {
        var options = new ChartOptions { ClipPlot = true, Minimum = 0, Maximum = 12, ActivePointRadius = 7 };
        var cut = Render<Chart>(p => p.Add(c => c.Labels, Labels)
            .Add(c => c.Series, new ChartSeries[] { new("Scheduled", new double[] { 12, 12, 0 }) { StrokeWidth = 20 } })
            .Add(c => c.Options, options));
        var clip = cut.Find("clipPath rect");
        double Attribute(string name) => double.Parse(clip.GetAttribute(name)!, CultureInfo.InvariantCulture);
        Attribute("x").Should().Be(options.PaddingLeft);
        Attribute("width").Should().Be(options.Width - options.PaddingLeft - options.PaddingRight);
        Attribute("y").Should().BeLessThanOrEqualTo(options.PaddingTop - 10);
        (Attribute("y") + Attribute("height")).Should().BeGreaterThanOrEqualTo(options.Height - options.PaddingBottom + 10);
        cut.FindAll(".quark-chart-hit-area")[1].TriggerEvent("onpointerenter", new PointerEventArgs());
        var marker = cut.Find(".quark-chart-point-active");
        double center = double.Parse(marker.GetAttribute("cy")!, CultureInfo.InvariantCulture);
        (center - options.ActivePointRadius - 1).Should().BeGreaterThanOrEqualTo(Attribute("y"));
        cut.FindAll(".quark-chart-hit-area")[2].TriggerEvent("onpointerenter", new PointerEventArgs());
        marker = cut.Find(".quark-chart-point-active");
        center = double.Parse(marker.GetAttribute("cy")!, CultureInfo.InvariantCulture);
        (center + options.ActivePointRadius + 1).Should().BeLessThanOrEqualTo(Attribute("y") + Attribute("height"));
    }

    [Test]
    public void Repeated_hover_and_clear_skip_noop_renders()
    {
        var cut = Render<Chart>(p => p.Add(c => c.Labels, Labels)
            .Add(c => c.Series, new ChartSeries[] { new("Revenue", new double[] { 10, 20, 30 }) }));
        var hit = cut.FindAll(".quark-chart-hit-area")[1];
        hit.TriggerEvent("onpointerenter", new PointerEventArgs());
        int renders = cut.RenderCount;
        hit.TriggerEvent("onpointerdown", new PointerEventArgs());
        cut.RenderCount.Should().Be(renders);
        cut.Find(".quark-chart-tooltip-label").TextContent.Should().Be("Feb");
        cut.Find("[data-slot=chart]").TriggerEvent("onpointerleave", new PointerEventArgs());
        cut.FindAll(".quark-chart-tooltip").Should().BeEmpty();
        renders = cut.RenderCount;
        cut.Find("[data-slot=chart]").TriggerEvent("onpointerleave", new PointerEventArgs());
        cut.RenderCount.Should().Be(renders);
    }

    [Test]
    public void Range_selection_preserves_point_tooltips_and_drags_between_marks_and_background()
    {
        ChartRangeSelection? range = null;
        ChartSelection? pointSelection = null;
        var cut = Render<Chart>(p => p.Add(c => c.Labels, Labels)
            .Add(c => c.Series, new ChartSeries[]
            {
                new("API", new double[] { 10, 20, 30 }),
                new("Worker", new double[] { 5, 15, 25 })
            })
            .Add(c => c.Options, new ChartOptions { EnableRangeSelection = true, SharedTooltip = false })
            .Add(c => c.OnRangeSelect, value => range = value)
            .Add(c => c.OnSelect, value => pointSelection = value));

        var points = cut.FindAll(".quark-chart-point");
        points[1].PointerEnter();
        cut.Find(".quark-chart-tooltip-label").TextContent.Should().Be("Feb");
        cut.FindAll(".quark-chart-tooltip-name").Should().ContainSingle().Which.TextContent.Should().Be("API");
        points[4].PointerEnter();
        cut.FindAll(".quark-chart-tooltip-name").Should().ContainSingle().Which.TextContent.Should().Be("Worker");
        points[0].PointerDown();
        cut.FindAll("[data-slot=chart-range-hit-area]")[2].PointerEnter();
        cut.FindAll("[data-slot=chart-range-hit-area]")[2].PointerUp();
        range.Should().Be(new ChartRangeSelection("Jan", "Mar", 0, 2));

        cut.FindAll("[data-slot=chart-range-hit-area]")[2].PointerDown();
        points[1].PointerEnter();
        points[1].PointerUp();
        points[1].Click();
        range.Should().Be(new ChartRangeSelection("Feb", "Mar", 1, 2));
        pointSelection.Should().BeNull();
        cut.FindAll(".quark-chart-point").Should().HaveCount(6);
    }

    [Test]
    public void Chart_rerenders_when_series_parameters_change()
    {
        var cut = Render<Chart>(parameters => parameters
            .Add(component => component.Labels, new[] { "Jan", "Feb" })
            .Add(component => component.Series, new ChartSeries[] { new("Revenue", new[] { 10d, 20d }) }));

        cut.Markup.Should().Contain("20");

        cut.Render(parameters => parameters
            .Add(component => component.Labels, new[] { "Mar", "Apr" })
            .Add(component => component.Series, new ChartSeries[] { new("Revenue", new[] { 30d, 40d }) }));

        cut.Markup.Should().Contain("Apr");
        cut.Markup.Should().Contain("40");
        cut.Markup.Should().NotContain("Feb");
    }

    [Test]
    public void Stable_chart_inputs_do_not_recalculate_geometry()
    {
        var values = new CountingReadOnlyList<double?>([10, 20, 30]);
        ChartSeries[] series = [new("Revenue", values)];
        var cut = Render<Chart>(parameters => parameters
            .Add(component => component.Labels, Labels)
            .Add(component => component.Series, series));
        var readsAfterFirstRender = values.ReadCount;

        cut.Render(parameters => parameters
            .Add(component => component.Labels, Labels)
            .Add(component => component.Series, series));

        values.ReadCount.Should().Be(readsAfterFirstRender);
    }

    [Test]
    public void Hover_renders_interaction_content_without_rebuilding_static_geometry()
    {
        var formattedLabels = 0;
        var labels = Enumerable.Range(1, 100).Select(index => $"Point {index}").ToArray();
        ChartSeries[] series = [new("Revenue", Enumerable.Range(1, 100).Select(static value => (double)value).ToArray())];
        var cut = Render<Chart>(parameters => parameters
            .Add(component => component.Labels, labels)
            .Add(component => component.Series, series)
            .Add(component => component.Options, new ChartOptions
            {
                LabelFormatter = value =>
                {
                    formattedLabels++;
                    return value;
                }
            }));
        var formatsAfterFirstRender = formattedLabels;

        cut.FindAll(".quark-chart-hit-area")[50].TriggerEvent("onpointerenter", new PointerEventArgs());

        (formattedLabels - formatsAfterFirstRender).Should().BeLessThanOrEqualTo(2);
        cut.Find(".quark-chart-tooltip-label").TextContent.Should().Be("Point 51");
        cut.FindAll(".quark-chart-point-active").Should().ContainSingle();
    }

    [Test]
    public void Line_chart_renders_responsive_svg_axes_legend_and_accessible_data()
    {
        ChartSeries[] series =
        [
            new("Revenue", new double[] { 12, 18, 15 }) { Color = "#7c5cff" },
            new("Cost", new double[] { 8, 11, 10 }) { Color = "#00bfa6" }
        ];

        var cut = Render<Chart>(parameters => parameters
            .Add(component => component.Labels, Labels)
            .Add(component => component.Series, series)
            .Add(component => component.AriaLabel, "Monthly performance"));

        cut.Find("[data-slot='chart']").GetAttribute("class").Should().Contain("quark-chart");
        cut.Find("svg").GetAttribute("viewBox").Should().Be("0 0 800 320");
        cut.Find("svg").GetAttribute("aria-label").Should().Be("Monthly performance");
        cut.Find("svg").GetAttribute("role").Should().Be("group");
        cut.FindAll("[data-slot='chart-line']").Should().HaveCount(2);
        cut.FindAll(".quark-chart-point").Should().HaveCount(6);
        cut.FindAll(".quark-chart-legend-item").Should().HaveCount(2);
        cut.FindAll(".quark-chart-sr-only tbody tr").Should().HaveCount(3);
    }

    [Test]
    public void Area_chart_emits_gradient_and_handles_null_gaps()
    {
        ChartSeries[] series =
        [
            new("Traffic", new double?[] { 12, null, 24 })
            {
                Color = "#8b5cf6",
                Gradient = new ChartGradient("#8b5cf6", "transparent")
            }
        ];

        var cut = Render<Chart>(parameters => parameters
            .Add(component => component.Type, ChartType.Area)
            .Add(component => component.Labels, Labels)
            .Add(component => component.Series, series));

        cut.FindAll("linearGradient").Should().ContainSingle();
        cut.Find("[data-slot='chart-area']").GetAttribute("fill").Should().StartWith("url(#quark-chart-");
        var path = cut.Find("[data-slot='chart-line']").GetAttribute("d")!;
        Enumerable.Count(path, static character => character == 'M').Should().Be(2);
    }

    [Test]
    public void Bar_chart_supports_grouped_and_stacked_series()
    {
        ChartSeries[] series =
        [
            new("Desktop", new double[] { 10, 14, 18 }),
            new("Mobile", new double[] { 8, 12, 15 })
        ];

        var grouped = Render<Chart>(parameters => parameters
            .Add(component => component.Type, ChartType.Bar)
            .Add(component => component.Labels, Labels)
            .Add(component => component.Series, series));
        var stacked = Render<Chart>(parameters => parameters
            .Add(component => component.Type, ChartType.Bar)
            .Add(component => component.Labels, Labels)
            .Add(component => component.Series, series)
            .Add(component => component.Options, new ChartOptions { Stacked = true }));

        grouped.FindAll("[data-slot='chart-bar']").Should().HaveCount(6);
        stacked.FindAll("[data-slot='chart-bar']").Should().HaveCount(6);
        grouped.FindAll("[data-slot='chart-bar']")[0].GetAttribute("width")
            .Should().NotBe(stacked.FindAll("[data-slot='chart-bar']")[0].GetAttribute("width"));

        ChartSeries[] mixed = [new("First", new double[] { 3, -3 }), new("Second", new double[] { -2, 2 }),
            new("Third", new double[] { 4, -4 })];
        stacked.Render(p => p.Add(c => c.Series, mixed));
        var bars = stacked.FindAll("[data-slot='chart-bar']");
        double Coordinate(int index, string attribute) => double.Parse(bars[index].GetAttribute(attribute)!, CultureInfo.InvariantCulture);
        (Coordinate(4, "y") + Coordinate(4, "height")).Should().BeApproximately(Coordinate(0, "y"), 0.002);
        (Coordinate(1, "y") + Coordinate(1, "height")).Should().BeApproximately(Coordinate(5, "y"), 0.002);
    }

    [Test]
    public void Pie_and_donut_render_slices_and_center_content()
    {
        ChartSeries[] series = [new("Visitors", new double[] { 40, 35, 25 })];

        var pie = Render<Chart>(parameters => parameters
            .Add(component => component.Type, ChartType.Pie)
            .Add(component => component.Labels, Labels)
            .Add(component => component.Series, series));
        var donut = Render<Chart>(parameters => parameters
            .Add(component => component.Type, ChartType.Donut)
            .Add(component => component.Labels, Labels)
            .Add(component => component.Series, series)
            .Add(component => component.DonutContent, "100 visitors"));

        pie.FindAll("[data-slot='chart-slice']").Should().HaveCount(3);
        donut.FindAll("[data-slot='chart-slice']").Should().HaveCount(3);
        donut.Find(".quark-chart-donut-content").TextContent.Should().Contain("100 visitors");
        donut.Find(".quark-chart-donut-content > div").GetAttribute("style").Should().Contain("align-items:center").And.Contain("justify-content:center");
    }

    [Test]
    public void Hovering_a_category_shows_the_shared_tooltip()
    {
        ChartSeries[] series = [new("Revenue", new double[] { 12, 18, 15 })];
        var cut = Render<Chart>(parameters => parameters
            .Add(component => component.Labels, Labels)
            .Add(component => component.Series, series));

        cut.FindAll(".quark-chart-hit-area")[1].TriggerEvent("onpointerenter", new PointerEventArgs());

        cut.Find(".quark-chart-tooltip-label").TextContent.Should().Be("Feb");
        cut.Find(".quark-chart-tooltip-row").TextContent.Should().Contain("Revenue").And.Contain("18");
        cut.Find(".quark-chart-tooltip").GetAttribute("class").Should().Contain("min-w-48").And.Contain("w-max");
        cut.FindComponent<BradixPortal>().Find(".quark-chart-tooltip").Should().NotBeNull();
        var tooltip = cut.FindComponent<BradixPopperContent>().Instance;
        tooltip.AvoidCollisions.Should().BeTrue();
        tooltip.CollisionPadding.Should().Be(8);
        tooltip.HideWhenDetached.Should().BeTrue();
        cut.Find(".quark-chart-tooltip-row").GetAttribute("class").Should().Contain("minmax(max-content,1fr)");
        cut.FindAll(".quark-chart-cursor").Should().ContainSingle().Which.GetAttribute("class").Should().Contain("opacity-70");
    }

    [Test]
    public void Tooltip_portal_tracks_the_active_point_and_is_removed_on_pointer_leave()
    {
        var cut = Render<Chart>(p => p.Add(c => c.Labels, Labels)
            .Add(c => c.Series, new ChartSeries[] { new("Revenue", new double[] { 12, 18, 15 }) }));

        cut.FindAll(".quark-chart-hit-area")[0].PointerEnter();
        var firstAnchor = cut.FindComponent<BradixPopperAnchor>().Instance.Style;
        cut.FindComponent<BradixPortal>().Find(".quark-chart-tooltip-label").TextContent.Should().Be("Jan");

        cut.FindAll(".quark-chart-hit-area")[2].PointerEnter();
        cut.FindComponents<BradixPortal>().Should().ContainSingle();
        cut.FindComponent<BradixPopperAnchor>().Instance.Style.Should().NotBe(firstAnchor);
        cut.FindComponent<BradixPortal>().Find(".quark-chart-tooltip-label").TextContent.Should().Be("Mar");

        cut.Find("[data-slot=chart]").PointerLeave();
        cut.FindComponents<BradixPortal>().Should().BeEmpty();
        cut.FindComponents<BradixPopperAnchor>().Should().BeEmpty();
    }

    [Test]
    public void Line_chart_shows_its_terminal_marker_when_regular_points_are_hidden()
    {
        var cut = Render<Chart>(parameters => parameters
            .Add(component => component.Labels, Labels)
            .Add(component => component.Series, new ChartSeries[] { new("Execution time", new double[] { 5.2, 5.1, 5.0 }) })
            .Add(component => component.Options, new ChartOptions { ShowPoints = false }));

        var marker = cut.Find(".quark-chart-point");
        double.Parse(marker.GetAttribute("cx")!, CultureInfo.InvariantCulture).Should().BeGreaterThan(600);
        marker.GetAttribute("aria-label").Should().Contain("Mar").And.Contain("5");
    }

    [Test]
    public void Smooth_curve_does_not_overshoot_the_plot_bounds()
    {
        string[] labels = ["One", "Two", "Three", "Four", "Five"];
        var cut = Render<Chart>(parameters => parameters
            .Add(component => component.Labels, labels)
            .Add(component => component.Series, new ChartSeries[] { new("Calls", new double[] { 0, 100, 0, 0, 100 }) })
            .Add(component => component.Options, new ChartOptions { Curve = ChartCurve.Smooth }));

        var path = cut.Find("[data-slot='chart-line']").GetAttribute("d")!;
        var yCoordinates = Regex.Matches(path, @",(-?\d+(?:\.\d+)?)")
            .Select(match => double.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture));

        yCoordinates.Should().AllSatisfy(y => y.Should().BeInRange(16, 282));
    }

    [Test]
    public void Sparkline_can_render_only_terminal_markers_without_a_cursor()
    {
        ChartSeries[] series =
        [
            new("Revenue", new double?[] { 12, 18, null }),
            new("Cost", new double[] { 8, 11, 10 })
        ];
        var cut = Render<Chart>(parameters => parameters
            .Add(component => component.Labels, Labels)
            .Add(component => component.Series, series)
            .Add(component => component.Options, new ChartOptions
            {
                ShowPoints = false,
                ShowEndPoints = true,
                ShowCursor = false,
                PointRadius = 4,
                PointFill = "#202020"
            }));

        cut.FindAll(".quark-chart-point").Should().HaveCount(2);
        cut.FindAll(".quark-chart-point")[0].GetAttribute("r").Should().Be("4");
        cut.FindAll(".quark-chart-point")[0].GetAttribute("fill").Should().Be("#202020");

        cut.FindAll(".quark-chart-hit-area")[1].TriggerEvent("onpointerenter", new PointerEventArgs());
        cut.FindAll(".quark-chart-cursor").Should().BeEmpty();
        cut.FindAll(".quark-chart-tooltip").Should().ContainSingle();
        cut.FindAll(".quark-chart-point-active").Should().HaveCount(2);
        cut.FindAll(".quark-chart-point-active")[0].GetAttribute("cx").Should().Be(
            cut.FindAll(".quark-chart-point-active")[1].GetAttribute("cx"));
    }

    [Test]
    public void Arbitrary_header_overlay_and_footer_content_can_be_composed_around_the_plot()
    {
        ChartSeries[] series = [new("Revenue", new double[] { 12, 18, 15 })];
        RenderFragment header = builder =>
        {
            builder.OpenElement(0, "a");
            builder.AddAttribute(1, "href", "/usage");
            builder.AddContent(2, "Usage details");
            builder.CloseElement();
        };
        RenderFragment<ChartOverlayContext> overlay = context => builder =>
        {
            builder.OpenElement(0, "button");
            builder.AddAttribute(1, "class", "pointer-events-auto absolute right-0 top-0");
            builder.AddAttribute(2, "style", context.Style(1, 18));
            builder.AddContent(3, "Inspect");
            builder.CloseElement();
        };

        var cut = Render<Chart>(parameters => parameters
            .Add(component => component.Labels, Labels)
            .Add(component => component.Series, series)
            .Add(component => component.HeaderContent, header)
            .Add(component => component.OverlayContent, overlay)
            .Add(component => component.FooterContent, "Source: internal analytics"));

        cut.Find("[data-slot='chart-header'] a").GetAttribute("href").Should().Be("/usage");
        cut.Find("[data-slot='chart-overlay']").GetAttribute("class").Should().Contain("pointer-events-none");
        cut.Find("[data-slot='chart-overlay'] button").GetAttribute("class").Should().Contain("pointer-events-auto");
        cut.Find("[data-slot='chart-overlay'] button").GetAttribute("style").Should().Contain("left:").And.Contain("top:");
        cut.Find("[data-slot='chart-footer']").TextContent.Should().Contain("Source: internal analytics");
    }

    [Test]
    public void Custom_tooltip_receives_every_visible_series_row()
    {
        ChartTooltipContext? captured = null;
        RenderFragment<ChartTooltipContext> template = context => builder =>
        {
            captured = context;
            builder.AddContent(0, $"{context.Label}: {context.Rows.Count} rows");
        };
        ChartSeries[] series =
        [
            new("Revenue", new double[] { 12, 18, 15 }),
            new("Cost", new double[] { 8, 11, 10 })
        ];

        var cut = Render<Chart>(parameters => parameters
            .Add(component => component.Labels, Labels)
            .Add(component => component.Series, series)
            .Add(component => component.TooltipTemplate, template));

        cut.FindAll(".quark-chart-hit-area")[1].TriggerEvent("onpointerenter", new PointerEventArgs());

        captured.Should().NotBeNull();
        captured!.Label.Should().Be("Feb");
        captured.Rows.Select(row => row.Series).Should().Equal("Revenue", "Cost");
        cut.Find(".quark-chart-tooltip").TextContent.Should().Contain("2 rows");
    }

    [Test]
    public void Continuous_x_values_control_spacing_and_labels_are_thinned_and_rotated()
    {
        string[] labels = Enumerable.Range(1, 20).Select(index => $"Day {index}").ToArray();
        var values = Enumerable.Range(1, 20).Select(index => (double)index).ToArray();
        var xValues = Enumerable.Range(0, 20).Select(index => index == 0 ? 0d : Math.Pow(index, 2)).ToArray();
        var cut = Render<Chart>(parameters => parameters
            .Add(component => component.Labels, labels)
            .Add(component => component.XValues, xValues)
            .Add(component => component.Series, new ChartSeries[] { new("Traffic", values) })
            .Add(component => component.Options, new ChartOptions { MaximumXAxisLabels = 5, XAxisLabelRotation = -30 }));

        var points = cut.FindAll(".quark-chart-point");
        var x0 = double.Parse(points[0].GetAttribute("cx")!, CultureInfo.InvariantCulture);
        var x1 = double.Parse(points[1].GetAttribute("cx")!, CultureInfo.InvariantCulture);
        var x2 = double.Parse(points[2].GetAttribute("cx")!, CultureInfo.InvariantCulture);
        (x1 - x0).Should().BeLessThan(x2 - x1);
        cut.FindAll("g[transform*='rotate(-30)']").Count.Should().BeLessThanOrEqualTo(5);
        cut.FindAll("g[transform*='rotate(-30)']").Count.Should().BeGreaterThanOrEqualTo(2);
    }

    [Test]
    public void Monotone_curve_nice_ticks_and_invalid_values_are_supported()
    {
        var cut = Render<Chart>(parameters => parameters
            .Add(component => component.Labels, Labels)
            .Add(component => component.Series, new ChartSeries[] { new("Revenue", new[] { 12d, double.NaN, 18d }) })
            .Add(component => component.Options, new ChartOptions { Curve = ChartCurve.Monotone }));

        var path = cut.Find("[data-slot='chart-line']").GetAttribute("d")!;
        path.Should().NotContain("NaN");
        Enumerable.Count(path, static character => character == 'M').Should().Be(2);

        var smooth = Render<Chart>(parameters => parameters
            .Add(component => component.Labels, Labels)
            .Add(component => component.Series, new ChartSeries[] { new("Revenue", new[] { 12d, 18d, 15d }) })
            .Add(component => component.Options, new ChartOptions { Curve = ChartCurve.Monotone }));
        smooth.Find("[data-slot='chart-line']").GetAttribute("d").Should().Contain("C");
        smooth.FindAll(".quark-chart-axis-label").Select(element => element.TextContent).Should().Contain("20");
    }

    [Test]
    public void Radial_gradients_use_semantic_legend_items_and_non_positive_data_is_empty()
    {
        ChartSeries[] series =
        [
            new("Visitors", new double[] { 40, 35, 25 })
            {
                SliceGradients = [new ChartGradient("#8b5cf6", "#4f46e5") { EndOpacity = 1 }, null, null]
            }
        ];
        var pie = Render<Chart>(parameters => parameters
            .Add(component => component.Type, ChartType.Pie)
            .Add(component => component.Labels, Labels)
            .Add(component => component.Series, series));

        pie.FindAll("linearGradient").Should().ContainSingle();
        pie.FindAll("[data-slot='chart-slice']")[0].GetAttribute("fill").Should().StartWith("url(#quark-chart-");
        pie.FindAll(".quark-chart-legend-item").Should().AllSatisfy(item => item.TagName.Should().Be("SPAN"));

        var empty = Render<Chart>(parameters => parameters
            .Add(component => component.Type, ChartType.Donut)
            .Add(component => component.Labels, Labels)
            .Add(component => component.Series, new ChartSeries[] { new("Invalid", new double[] { 0, -1, double.NaN }) }));
        empty.FindAll(".quark-chart-empty").Should().ContainSingle();
        empty.FindAll("[data-slot='chart-slice']").Should().BeEmpty();
    }

    [Test]
    public void Keyboard_can_navigate_and_select_chart_marks()
    {
        ChartSelection? selection = null;
        ChartSeries[] series = [new("Revenue", new double[] { 12, 18, 15 })];
        var cut = Render<Chart>(parameters => parameters
            .Add(component => component.Labels, Labels)
            .Add(component => component.Series, series)
            .Add(component => component.OnSelect, selected => selection = selected));

        var first = cut.FindAll(".quark-chart-point")[0];
        first.KeyDown(new KeyboardEventArgs { Key = "ArrowRight" });
        cut.Find(".quark-chart-tooltip-label").TextContent.Should().Be("Feb");
        cut.FindAll(".quark-chart-point")[0].KeyDown(new KeyboardEventArgs { Key = "Enter" });

        selection.Should().NotBeNull();
        selection!.Index.Should().Be(1);
        selection.SeriesIndex.Should().Be(0);
        selection.Value.Should().Be(18);
    }

    [Test]
    public void Flat_monotone_runs_preserve_plateaus_curved_joins_and_null_gaps()
    {
        var cut = Render<Chart>(p => p.Add(c => c.Series, new ChartSeries[]
            { new("Activity", new double?[] { 0, 0, 0, 5, 5, 5, 0, null, 1 }) })
            .Add(c => c.XValues, new double[] { 0, 1, 2, 3, 4, 5, 6, 7, 8 })
            .Add(c => c.Options, new ChartOptions { Width = 120, Height = 120,
                PaddingLeft = 10, PaddingRight = 10, PaddingTop = 10, PaddingBottom = 10,
                Minimum = 0, Maximum = 10, Curve = ChartCurve.Monotone }));
        var path = cut.Find("[data-slot=chart-line]").GetAttribute("d")!;
        path.Should().Be("M10,110L35,110C39.167,110 43.333,60 47.5,60L72.5,60C76.667,60 80.833,93.333 85,110M110,100");
        cut.FindAll(".quark-chart-point").Count.Should().Be(8);
    }

    [Test]
    public void All_zero_series_keep_the_baseline_at_the_bottom_when_including_zero()
    {
        var cut = Render<Chart>(p => p
            .Add(c => c.Type, ChartType.Area)
            .Add(c => c.Labels, Labels)
            .Add(c => c.Series, new ChartSeries[] { new("Calls", new double[] { 0, 0, 0 }) })
            .Add(c => c.Options, new ChartOptions { IncludeZero = true }));

        cut.Find("[data-slot=chart]").GetAttribute("data-scroll-y-min").Should().Be("0");
        cut.Find("[data-slot=chart]").GetAttribute("data-scroll-y-max").Should().Be("1");

        cut.Render(p => p.Add(c => c.Options, new ChartOptions { IncludeZero = false }));

        cut.Find("[data-slot=chart]").GetAttribute("data-scroll-y-min").Should().Be("-1");
        cut.Find("[data-slot=chart]").GetAttribute("data-scroll-y-max").Should().Be("1");
    }

    [Test]
    public void Svg_numbers_keep_invariant_three_decimal_rounding_and_large_timestamps()
    {
        var cut = Render<Chart>(p => p.Add(c => c.Series, new ChartSeries[] { new("Activity", new double[] { 1, 2 }) }));
        foreach (var minimum in new[] { -0.0004, -1.2345, -9.87654, 0.001, 0.01, 0.1, 1.2345, 999999999.999, 1789841911000d })
        {
            cut.Render(p => p.Add(c => c.Options, new ChartOptions { IncludeZero = false, Minimum = minimum, Maximum = minimum + 100 }));
            cut.Find("[data-slot=chart]").GetAttribute("data-scroll-y-min").Should().Be(minimum.ToString("0.###", CultureInfo.InvariantCulture));
        }
    }

    [Test]
    public void Dragging_across_chart_categories_highlights_and_emits_a_normalized_range()
    {
        ChartRangeSelection? selection = null;
        var options = new ChartOptions { EnableRangeSelection = true };
        var cut = Render<Chart>(parameters => parameters
            .Add(component => component.Labels, Labels)
            .Add(component => component.XValues, new double[] { 10, 20, 30 })
            .Add(component => component.Series, new ChartSeries[] { new("Revenue", new double[] { 12, 18, 15 }) })
            .Add(component => component.Options, options)
            .Add(component => component.OnRangeSelect, selected => selection = selected));

        var hitAreas = cut.FindAll("[data-slot='chart-range-hit-area']");
        hitAreas.Should().HaveCount(3);

        hitAreas[2].PointerDown();
        cut.FindAll("[data-slot='chart-range-hit-area']")[0].PointerEnter();
        cut.FindAll("[data-slot='chart-range-selection']").Should().ContainSingle();
        cut.FindAll("[data-slot='chart-range-hit-area']")[0].PointerUp();

        selection.Should().Be(new ChartRangeSelection("Jan", "Mar", 0, 2, 10, 30));
        cut.FindAll("[data-slot='chart-range-selection']").Should().ContainSingle();
    }

    [Test]
    public async System.Threading.Tasks.ValueTask Range_selection_pauses_on_press_keeps_points_and_expands_selected_domain(CancellationToken cancellationToken)
    {
        bool paused = false;
        ChartRangeSelection? selected = null;
        var cut = Render<Chart>(p => p
            .Add(c => c.Labels, new[] { "A", "B", "C", "D", "E" })
            .Add(c => c.XValues, new double[] { 0, 10, 20, 30, 40 })
            .Add(c => c.Series, new ChartSeries[] { new("Latency", new double[] { 10, 20, 30, 20, 10 }) })
            .Add(c => c.Options, new ChartOptions
            {
                EnableRangeSelection = true, PauseOnRangeSelection = true,
                ZoomOnRangeSelection = true, ShowPoints = true
            })
            .Add(c => c.ScrollPausedChanged, value => paused = value)
            .Add(c => c.OnRangeSelect, value => selected = value));

        cut.FindAll("[data-slot=chart-range-hit-area]")[3].PointerDown();
        paused.Should().BeTrue();
        cut.Instance.ScrollPaused.Should().BeTrue();
        cut.FindAll(".quark-chart-point").Should().HaveCount(5);
        cut.FindAll("[data-slot=chart-range-hit-area]")[1].PointerEnter();
        cut.FindAll(".quark-chart-point").Should().HaveCount(5);
        cut.FindAll("[data-slot=chart-range-hit-area]")[1].PointerUp();

        selected.Should().Be(new ChartRangeSelection("B", "D", 1, 3, 10, 30));
        cut.Instance.IsZoomed.Should().BeTrue();
        var points = cut.FindAll(".quark-chart-point");
        points.Should().HaveCount(3);
        points[0].GetAttribute("cx").Should().Be("54");
        points[2].GetAttribute("cx").Should().Be("782");
        cut.FindAll("[data-slot=chart-range-hit-area]").Should().HaveCount(3);
        await cut.InvokeAsync(() => cut.Instance.ResetZoom());
        cut.Instance.IsZoomed.Should().BeFalse();
        cut.FindAll(".quark-chart-point").Should().HaveCount(5);
        cut.Instance.ScrollPaused.Should().BeTrue();
    }

    [Test]
    public void Single_category_does_not_zoom_and_new_data_restores_full_domain()
    {
        var cut = Render<Chart>(p => p.Add(c => c.Labels, Labels)
            .Add(c => c.XValues, new double[] { 10, 20, 30 })
            .Add(c => c.Series, new ChartSeries[] { new("Latency", new double[] { 10, 20, 30 }) })
            .Add(c => c.Options, new ChartOptions { EnableRangeSelection = true, ZoomOnRangeSelection = true }));
        cut.FindAll("[data-slot=chart-range-hit-area]")[1].PointerDown();
        cut.FindAll("[data-slot=chart-range-hit-area]")[1].PointerUp();
        cut.Instance.IsZoomed.Should().BeFalse();
        cut.FindAll("[data-slot=chart-range-hit-area]")[1].PointerDown();
        cut.FindAll("[data-slot=chart-range-hit-area]")[2].PointerUp();
        cut.Instance.IsZoomed.Should().BeTrue();
        cut.Render(p => p.Add(c => c.DataVersion, 1));
        cut.Instance.IsZoomed.Should().BeFalse();
        cut.FindAll(".quark-chart-point").Should().HaveCount(3);
    }

    [Test]
    public void Realtime_endpoints_hide_at_the_live_boundary_but_remain_inside_the_plot()
    {
        var cut = Render<Chart>(p => p.Add(c => c.Labels, Labels)
            .Add(c => c.XValues, new double[] { 10, 20, 30 })
            .Add(c => c.Series, new ChartSeries[]
            {
                new("Live", new double[] { 10, 20, 30 }),
                new("Earlier", new double?[] { 10, 20, null })
            })
            .Add(c => c.Options, new ChartOptions
            {
                EnableRealtimeScrolling = true, ShowPoints = false, ShowEndPoints = true
            }));
        cut.FindAll(".quark-chart-point").Should().HaveCount(1);
        cut.Find(".quark-chart-point").GetAttribute("aria-label").Should().Contain("Earlier");

        cut.Render(p => p.Add(c => c.Options, new ChartOptions { ShowPoints = false, ShowEndPoints = true }));
        cut.FindAll(".quark-chart-point").Should().HaveCount(2);
    }

    [Test]
    public void Category_zoom_spans_plot_width_and_keeps_the_visible_endpoint()
    {
        var cut = Render<Chart>(p => p.Add(c => c.Labels, Labels)
            .Add(c => c.Series, new ChartSeries[] { new("Latency", new double[] { 10, 20, 30 }) })
            .Add(c => c.Options, new ChartOptions
            {
                EnableRangeSelection = true, ZoomOnRangeSelection = true,
                ShowPoints = false, ShowEndPoints = true, Curve = ChartCurve.Linear
            }));
        cut.FindAll("[data-slot=chart-range-hit-area]")[0].PointerDown();
        cut.FindAll("[data-slot=chart-range-hit-area]")[1].PointerUp();
        cut.Find("[data-slot=chart-line]").GetAttribute("d").Should().StartWith("M54,");
        var point = cut.Find(".quark-chart-point");
        point.GetAttribute("cx").Should().Be("782");
        point.GetAttribute("aria-label").Should().Contain("Feb");
    }
}

public sealed class CountingReadOnlyList<T>(IReadOnlyList<T> values) : IReadOnlyList<T>
{
    public int ReadCount { get; private set; }

    public T this[int index]
    {
        get
        {
            ReadCount++;
            return values[index];
        }
    }

    public int Count => values.Count;

    public IEnumerator<T> GetEnumerator()
    {
        for (var index = 0; index < values.Count; index++)
            yield return this[index];
    }

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
}
