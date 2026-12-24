using BenchmarkDotNet.Attributes;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Soenneker.Quark.Suite.Benchmarks;

/// <summary>Measures chart rendering and diffing without building a bUnit DOM.</summary>
[MemoryDiagnoser]
public class ChartPipelineBenchmarks
{
    private ServiceProvider _services = null!;
    private BatchCountingRenderer _renderer = null!;
    private readonly Dictionary<string, object?> _parameters = new();
    private Func<Task> _render = null!;
    private long _version;

    [ParamsSource(nameof(Types))]
    public ChartType Type { get; set; } = ChartType.Line;

    public static ChartType[] Types => [ChartType.Line, ChartType.Area, ChartType.RangeArea, ChartType.Bar,
        ChartType.Histogram, ChartType.Ecdf, ChartType.Violin, ChartType.Contour, ChartType.ParallelCoordinates, ChartType.Heatmap];

    [GlobalSetup]
    public void Setup()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDefaultQuarkOptionsAsScoped();
        _services = services.BuildServiceProvider();
        _renderer = new BatchCountingRenderer(_services, _services.GetRequiredService<ILoggerFactory>());
        int root = _renderer.Attach(new ChartPipelineProbe());

        int rows = Type == ChartType.Contour ? 40 : Type == ChartType.ParallelCoordinates ? 100 : Type == ChartType.Heatmap ? 10 : 1;
        int count = rows == 1 ? 1000 : Type == ChartType.Contour ? 40 : 10;
        _parameters[nameof(Chart.Type)] = Type;
        _parameters[nameof(Chart.Options)] = new ChartOptions { ShowPoints = false, Animate = false };
        _parameters[nameof(Chart.Series)] = Enumerable.Range(0, rows).Select(row =>
            new ChartSeries($"Run {row}", Enumerable.Range(0, count).Select(i => 10 + Math.Sin((i + row) * .12)).ToArray())
            {
                Intervals = Type == ChartType.RangeArea ? Enumerable.Repeat<ChartInterval?>(new(8, 12), count).ToArray() : []
            }).ToArray();
        _render = () => _renderer.Render(root, ParameterView.FromDictionary(_parameters));
        Stable().GetAwaiter().GetResult();
    }

    [Benchmark]
    public Task Stable() => _renderer.Dispatcher.InvokeAsync(_render);

    [Benchmark]
    public Task Rebuild()
    {
        _parameters[nameof(Chart.DataVersion)] = ++_version;
        return Stable();
    }

    [GlobalCleanup]
    public void Cleanup()
    {
        ((IDisposable)_renderer).Dispose();
        _services.Dispose();
    }
}
