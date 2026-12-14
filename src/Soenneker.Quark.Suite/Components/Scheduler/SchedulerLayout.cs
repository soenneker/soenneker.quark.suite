using System;
using System.Buffers;
using System.Collections.Generic;
using System.Linq;
using Entry = (Soenneker.Quark.SchedulerEvent Event, double StartMinute, double EndMinute, int Order, int Column);

namespace Soenneker.Quark;
/// <summary>Assigns overlapping events to columns without changing their absolute instants.</summary>
public static class SchedulerLayout
{
    public static IReadOnlyList<SchedulerEventPlacement> Arrange(IEnumerable<SchedulerEvent> events, DateOnly day, TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(events);
        var midnight = day.ToDateTime(TimeOnly.MinValue);
        var pool = ArrayPool<Entry>.Shared;
        Entry[] buffer = [];
        int count = 0;
        try
        {
            foreach (var item in events)
            {
                DateTime start = TimeZoneInfo.ConvertTime(item.Start, zone).DateTime;
                if (item.End is null ? DateOnly.FromDateTime(start) != day : item.End <= item.Start) continue;
                DateTime end = item.End is { } finish ? TimeZoneInfo.ConvertTime(finish, zone).DateTime : start;

                if (count == buffer.Length)
                {
                    int capacity = count == 0 && events.TryGetNonEnumeratedCount(out int size)
                        ? Math.Clamp(size, 1, 65536) : Math.Max(16, checked(count * 2));
                    Entry[] larger = pool.Rent(capacity);
                    if (count > 0)
                    {
                        buffer.CopyTo(larger, 0);
                        pool.Return(buffer, clearArray: true);
                    }
                    buffer = larger;
                }
                buffer[count] = (item, Math.Clamp((start - midnight).TotalMinutes, 0, 1440),
                    Math.Clamp((end - midnight).TotalMinutes, 0, 1440), count, 0);
                count++;
            }

            return count == 0 ? Array.Empty<SchedulerEventPlacement>() : Arrange(buffer.AsSpan(0, count));
        }
        finally
        {
            if (buffer.Length > 0) pool.Return(buffer, clearArray: true);
        }
    }

    private static SchedulerEventPlacement[] Arrange(Span<Entry> entries)
    {
        // Preserve stable input order for ties and construct each immutable placement only once.
        entries.Sort(static (left, right) =>
        {
            int result = left.StartMinute.CompareTo(right.StartMinute);
            if (result == 0) result = right.EndMinute.CompareTo(left.EndMinute);
            return result != 0 ? result : left.Order.CompareTo(right.Order);
        });
        var placements = new SchedulerEventPlacement[entries.Length];
        int groupStart = 0;
        var active = new PriorityQueue<int, double>();
        var available = new PriorityQueue<int, int>();
        int columns = 0;
        double groupEnd = -1;
        for (int i = 0; i < placements.Length; i++)
        {
            ref Entry placement = ref entries[i];
            if (placement.StartMinute >= groupEnd)
            {
                WriteGroup(entries[groupStart..i], placements, groupStart, columns);
                active.Clear();
                available.Clear();
                groupStart = i;
                columns = 0;
            }
            // Preserve a visible hit target across DST folds and for very short events.
            var end = Math.Max(placement.StartMinute + 30, placement.EndMinute);
            while (active.TryPeek(out var released, out var finish) && finish <= placement.StartMinute)
            {
                active.Dequeue();
                available.Enqueue(released, released);
            }
            var column = available.Count == 0 ? columns++ : available.Dequeue();
            active.Enqueue(column, end);
            placement.Column = column;
            placement.EndMinute = end;
            groupEnd = Math.Max(groupEnd, end);
        }
        WriteGroup(entries[groupStart..], placements, groupStart, columns);
        return placements;
    }

    private static void WriteGroup(ReadOnlySpan<Entry> group, SchedulerEventPlacement[] placements, int index, int columns)
    {
        foreach (ref readonly Entry entry in group)
            placements[index++] = new SchedulerEventPlacement(entry.Event, entry.StartMinute, entry.EndMinute, entry.Column, columns);
    }
}
