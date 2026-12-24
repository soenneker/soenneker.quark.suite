namespace Soenneker.Quark.Suite.Benchmarks;

// BatchCountingRenderer attaches a root instance directly, bypassing property injection.
internal sealed class ChartPipelineProbe : Chart
{
    public ChartPipelineProbe() => QuarkOptions = new QuarkOptions();
}
