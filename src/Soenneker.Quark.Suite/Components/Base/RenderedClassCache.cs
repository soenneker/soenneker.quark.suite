using System;

namespace Soenneker.Quark;

internal static class RenderedClassCache
{
    // Siblings often emit the same long utility classes. Keep only weak references
    // per rendering thread and verify the full output on every length collision.
    [ThreadStatic]
    private static WeakReference<string>?[]? _entries;

    internal static string GetOrCreate(ReadOnlySpan<char> value)
    {
        var entries = _entries ??= new WeakReference<string>?[128];
        ref var entry = ref entries[value.Length % entries.Length];
        if (entry is not null && entry.TryGetTarget(out string? candidate) && value.SequenceEqual(candidate))
            return candidate;

        string result = value.ToString();
        if (entry is null)
            entry = new WeakReference<string>(result);
        else
            entry.SetTarget(result);
        return result;
    }
}
