using System;
using System.Collections.Generic;

namespace Soenneker.Quark;

internal sealed class SchedulerBookingIndex
{
    private readonly SchedulerEvent[] _source;
    private readonly (long Start, long End)[] _intervals;

    internal SchedulerBookingIndex(IReadOnlyList<SchedulerEvent> events)
    {
        _source = new SchedulerEvent[events.Count];
        _intervals = new (long, long)[events.Count];
        for (int i = 0; i < _intervals.Length; i++)
        {
            var item = _source[i] = events[i];
            long start = item.Start.UtcTicks;
            // A point event occupies its starting tick. Timed event ends are exclusive.
            _intervals[i] = (start, item.End?.UtcTicks ?? start + 1);
        }
        Array.Sort(_intervals, static (left, right) => left.Start.CompareTo(right.Start));
        for (int i = 1; i < _intervals.Length; i++)
            _intervals[i].End = Math.Max(_intervals[i].End, _intervals[i - 1].End);
    }

    internal bool Matches(IReadOnlyList<SchedulerEvent> events)
    {
        if (_source.Length != events.Count) return false;
        for (int i = 0; i < _source.Length; i++)
            if (!ReferenceEquals(_source[i], events[i])) return false;
        return true;
    }

    internal bool Intersects(DateTimeOffset start, DateTimeOffset end)
    {
        int low = 0;
        int high = _intervals.Length;
        while (low < high)
        {
            int mid = low + ((high - low) / 2);
            if (_intervals[mid].Start < end.UtcTicks) low = mid + 1;
            else high = mid;
        }
        // All events before low start before the slot ends. Any overlap among them
        // is determined by the furthest end reached by that prefix.
        return low > 0 && _intervals[low - 1].End > start.UtcTicks;
    }
}
