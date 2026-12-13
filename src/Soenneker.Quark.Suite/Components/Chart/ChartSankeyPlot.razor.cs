using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Soenneker.Quark;

public partial class ChartSankeyPlot
{
    private ChartFlow[]? _snapshot;
    private readonly List<SankeyNode> _nodes = [];
    private readonly List<(ChartFlow Flow, int Depth, string Path, string Width)> _links = [];
    private int _maxDepth;
    private bool _acyclic;

    protected override void OnParametersSet()
    {
        // ChartFlow is immutable, but its containing list can change in place.
        // Palette, culture and formatting callbacks remain live on every render.
        if (_snapshot is not null && _snapshot.SequenceEqual(Flows)) return;
        var snapshot = Flows.ToArray();
        BuildLayout(snapshot);
        _snapshot = snapshot;
    }

    private void BuildLayout(ChartFlow[] flows)
    {
        _nodes.Clear();
        _links.Clear();
        _maxDepth = 0;
        _acyclic = false;
        if (flows.Length == 0) return;
        var byName = new Dictionary<string, SankeyNode>(StringComparer.Ordinal);
        SankeyNode GetNode(string name)
        {
            if (byName.TryGetValue(name, out var existing)) return existing;
            var node = new SankeyNode(name);
            byName.Add(name, node);
            _nodes.Add(node);
            return node;
        }

        foreach (var flow in flows)
        {
            if (!IsValid(flow)) continue;
            var source = GetNode(flow.Source);
            var target = GetNode(flow.Target);
            (source.Targets ??= []).Add(target);
            source.Outgoing += flow.Value;
            target.Weight += flow.Value;
            target.Remaining++;
        }
        if (_nodes.Count == 0) return;

        var queue = new Queue<SankeyNode>();
        foreach (var node in _nodes)
            if (node.Remaining == 0) queue.Enqueue(node);
        int visited = 0;
        while (queue.TryDequeue(out var node))
        {
            visited++;
            node.Weight = Math.Max(node.Weight, node.Outgoing);
            _maxDepth = Math.Max(_maxDepth, node.Depth);
            if (node.Targets is null) continue;
            foreach (var target in node.Targets)
            {
                target.Depth = Math.Max(target.Depth, node.Depth + 1);
                if (--target.Remaining == 0) queue.Enqueue(target);
            }
            node.Targets = null;
        }
        if (visited != _nodes.Count) return;
        _acyclic = true;

        // Preserve first-seen node order within each level and input order for parallel links.
        var levels = new (int Count, double Weight, double Y)[_maxDepth + 1];
        int widest = 0;
        foreach (var node in _nodes)
        {
            ref var level = ref levels[node.Depth];
            widest = Math.Max(widest, ++level.Count);
            level.Weight += node.Weight;
        }
        double gap = Math.Min(16, 120d / widest);
        double scale = double.PositiveInfinity;
        foreach (var level in levels)
            scale = Math.Min(scale, (270 - gap * (level.Count - 1)) / level.Weight);
        for (int i = 0; i < levels.Length; i++)
        {
            ref var level = ref levels[i];
            level.Y = 25 + (270 - level.Weight * scale - gap * (level.Count - 1)) / 2;
        }
        foreach (var node in _nodes)
        {
            ref var level = ref levels[node.Depth];
            double height = node.Weight * scale;
            node.X = 20 + 748d * node.Depth / _maxDepth;
            node.SourceY = node.TargetY = level.Y;
            node.LabelY = level.Y + height / 2;
            node.XText = ChartNumberFormatting.Format(node.X);
            node.YText = ChartNumberFormatting.Format(level.Y);
            node.Height = ChartNumberFormatting.Format(height);
            level.Y += height + gap;
        }

        foreach (var flow in flows)
        {
            if (!IsValid(flow)) continue;
            var source = byName[flow.Source];
            var target = byName[flow.Target];
            double width = flow.Value * scale;
            double x1 = source.X + 12, x2 = target.X, mid = (x1 + x2) / 2;
            double y1 = source.SourceY + width / 2, y2 = target.TargetY + width / 2;
            source.SourceY += width;
            target.TargetY += width;
            string path = string.Create(CultureInfo.InvariantCulture, $"M{x1} {y1} C{mid} {y1} {mid} {y2} {x2} {y2}");
            _links.Add((flow, source.Depth, path, ChartNumberFormatting.Format(width)));
        }
    }

    private static bool IsValid(ChartFlow flow) =>
        !string.IsNullOrWhiteSpace(flow.Source) && !string.IsNullOrWhiteSpace(flow.Target) && double.IsFinite(flow.Value) && flow.Value > 0;
}
