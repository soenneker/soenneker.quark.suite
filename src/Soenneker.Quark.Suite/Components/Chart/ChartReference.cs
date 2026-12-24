namespace Soenneker.Quark;

/// <summary>A horizontal threshold or, when End is supplied, a shaded Y interval.</summary>
public sealed record ChartReference(double Start, string Label, double? End = null, string Color = "currentColor");
