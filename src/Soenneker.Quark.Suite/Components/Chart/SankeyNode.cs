using System.Collections.Generic;

namespace Soenneker.Quark;

internal sealed class SankeyNode(string name)
{
    internal string Name { get; } = name;
    internal List<SankeyNode>? Targets;
    internal int Remaining, Depth;
    internal double Weight, Outgoing, X, LabelY, SourceY, TargetY;
    internal string XText = "", YText = "", Height = "";
}
