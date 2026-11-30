using System;
using System.Collections.Generic;
using System.Linq;
namespace Soenneker.Quark;
/// <summary>Assigns overlapping events to columns without changing their absolute instants.</summary>
public static class SchedulerLayout
{
    public static IReadOnlyList<SchedulerEventPlacement> Arrange(IEnumerable<SchedulerEvent> events, DateOnly day, TimeZoneInfo zone)
    {
        var midnight = day.ToDateTime(TimeOnly.MinValue);
        var placements = events.Select(e => new SchedulerEventPlacement(e,
            Math.Clamp((TimeZoneInfo.ConvertTime(e.Start, zone).DateTime - midnight).TotalMinutes, 0, 1440),
            Math.Clamp((TimeZoneInfo.ConvertTime(e.End ?? e.Start, zone).DateTime - midnight).TotalMinutes, 0, 1440), 0, 1))
            .Where(p => p.Event.End is null ? SchedulerDates.LocalDate(p.Event.Start, zone) == day : p.Event.End > p.Event.Start).OrderBy(p => p.StartMinute).ThenByDescending(p => p.EndMinute).ToArray();
        if (placements.Length == 0) return placements;
        int groupStart = 0;
        var active = new PriorityQueue<int, double>();
        var available = new PriorityQueue<int, int>();
        int columns = 0;
        double groupEnd = -1;
        for (int i = 0; i < placements.Length; i++)
        {
            var placement = placements[i];
            if (placement.StartMinute >= groupEnd)
            {
                SetColumnCounts(i);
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
            if (column != 0 || end != placement.EndMinute)
                placements[i] = placement with { Column = column, EndMinute = end };
            groupEnd = Math.Max(groupEnd, end);
        }
        SetColumnCounts(placements.Length);
        return placements;

        void SetColumnCounts(int endIndex)
        {
            if (columns <= 1) return;
            for (int i = groupStart; i < endIndex; i++)
                placements[i] = placements[i] with { ColumnCount = columns };
        }
    }
}
