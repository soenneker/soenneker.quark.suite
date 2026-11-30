using System;
using System.Collections.Generic;

namespace Soenneker.Quark;

internal static class SelectionMembership
{
    internal static IEnumerable<string> ForRepeatedLookup(IReadOnlyList<string> values, int expectedLookups = int.MaxValue)
    {
        // Custom collections can implement Contains with their own comparer.
        if (expectedLookups > 8 && values.Count > 8 && (values is string[] || values.GetType() == typeof(List<string>)))
            return new HashSet<string>(values, StringComparer.Ordinal);
        return values;
    }
}
