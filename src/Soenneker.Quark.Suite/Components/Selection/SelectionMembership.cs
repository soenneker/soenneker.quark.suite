using System;
using System.Collections.Generic;

namespace Soenneker.Quark;

internal static class SelectionMembership
{
    internal static IEnumerable<string> ForRender(IReadOnlyList<string> values, ref HashSet<string>? index, int expectedLookups = int.MaxValue)
    {
        if (!ShouldIndex(values, expectedLookups))
        {
            index = null;
            return values;
        }

        // The same array or list may have been edited since the previous render.
        if (index is null || index.EnsureCapacity(values.Count) > Math.Max(1024L, values.Count * 4L))
            return index = new HashSet<string>(values, StringComparer.Ordinal);

        index.Clear();
        for (int i = 0; i < values.Count; i++)
            index.Add(values[i]);
        return index;
    }

    internal static IEnumerable<string> ForRepeatedLookup(IReadOnlyList<string> values, int expectedLookups = int.MaxValue)
    {
        return ShouldIndex(values, expectedLookups) ? new HashSet<string>(values, StringComparer.Ordinal) : values;
    }

    // Custom collections can implement Contains with their own comparer.
    private static bool ShouldIndex(IReadOnlyList<string> values, int expectedLookups) =>
        expectedLookups > 8 && values.Count > 8 && (values is string[] || values.GetType() == typeof(List<string>));
}
