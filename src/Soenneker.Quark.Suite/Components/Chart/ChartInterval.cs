namespace Soenneker.Quark;

/// <summary>Absolute lower and upper bounds for a sample, in data units.</summary>
public readonly record struct ChartInterval(double Low, double High);
