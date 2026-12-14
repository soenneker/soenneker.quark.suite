using System;
using System.Collections.Generic;
using System.Text.Json;
namespace Soenneker.Quark;
/// <summary>Validates persisted view state and adapts known field renames and removed fields to the current schema.</summary>
public static class QuarkViewValidation
{
    public static QuarkViewState Normalize(QuarkViewState state, IReadOnlyList<FilterField>? fields = null, IReadOnlyDictionary<string, string>? aliases = null)
    {
        if (state is null || state.Version is < 0 or > 1 || state.Filters is null || state.Columns is null || state.Sorts is null)
            throw new JsonException("Unsupported or incomplete saved view.");
        string Key(string key) => aliases is not null && aliases.TryGetValue(key, out var replacement) ? replacement : key;
        Dictionary<string, FilterField>? index = null;
        if (fields is { Count: > 16 } && state.Columns.Count + state.Sorts.Count + state.Filters.Rules?.Count > 4)
        {
            index = new(fields.Count, StringComparer.Ordinal);
            for (int i = 0; i < fields.Count; i++)
                if (fields[i].Key is { } key) index.TryAdd(key, fields[i]);
        }

        FilterField? Find(string key) => fields is null ? null : index is null || key is null
            ? FilterEvaluator.FindField(fields, key!) : index.GetValueOrDefault(key);

        FilterGroup Group(FilterGroup group, int depth)
        {
            if (depth > 32 || group is null || group.Rules is null || group.Groups is null || !Enum.IsDefined(group.Junction))
                throw new JsonException("Invalid filter group.");
            var rules = new List<FilterRule>(group.Rules.Count);
            for (int i = 0; i < group.Rules.Count; i++)
            {
                var rule = group.Rules[i];
                if (rule is null || string.IsNullOrWhiteSpace(rule.Field) || !Enum.IsDefined(rule.Operator)) throw new JsonException("Invalid filter rule.");
                string key = Key(rule.Field);
                var field = Find(key);
                if (fields is not null && field is null) continue;
                var updated = key == rule.Field ? rule : rule with { Field = key };
                if (field is not null && !FilterEvaluator.IsValid(updated, field)) throw new JsonException("Invalid saved filter value.");
                rules.Add(updated);
            }
            var groups = group.Groups.Count == 0 ? Array.Empty<FilterGroup>() : new FilterGroup[group.Groups.Count];
            int count = 0;
            for (int i = 0; i < group.Groups.Count; i++)
            {
                var child = Group(group.Groups[i], depth + 1);
                if (child.Rules.Count > 0 || child.Groups.Count > 0) groups[count++] = child;
            }
            if (count != groups.Length) Array.Resize(ref groups, count);
            return group with { Rules = rules, Groups = groups };
        }

        var columns = state.Columns.Count == 0 ? Array.Empty<DataTableColumnState>() : new DataTableColumnState[state.Columns.Count];
        var sorts = state.Sorts.Count == 0 ? Array.Empty<DataTableSort>() : new DataTableSort[state.Sorts.Count];
        HashSet<string>? seen = null;
        int columnCount = 0;
        for (int i = 0; i < state.Columns.Count; i++)
        {
            var column = state.Columns[i];
            if (column is null || string.IsNullOrWhiteSpace(column.Key) || !Enum.IsDefined(column.Pin))
                throw new JsonException("Invalid saved column state.");
            string key = Key(column.Key);
            if ((fields is not null && Find(key) is null) || !(seen ??= new(StringComparer.Ordinal)).Add(key)) continue;
            int width = Math.Clamp(column.Width, 64, 1200);
            columns[columnCount++] = key == column.Key && width == column.Width ? column : column with { Key = key, Width = width };
        }
        if (columnCount != columns.Length) Array.Resize(ref columns, columnCount);

        seen?.Clear();
        int sortCount = 0;
        for (int i = 0; i < state.Sorts.Count; i++)
        {
            var sort = state.Sorts[i];
            if (sort is null || string.IsNullOrWhiteSpace(sort.Key)) throw new JsonException("Invalid saved column state.");
            string key = Key(sort.Key);
            if ((fields is not null && Find(key) is null) || !(seen ??= new(StringComparer.Ordinal)).Add(key)) continue;
            sorts[sortCount++] = key == sort.Key ? sort : sort with { Key = key };
        }
        if (sortCount != sorts.Length) Array.Resize(ref sorts, sortCount);

        return state with
        {
            Version = 1, Search = state.Search ?? "", PageSize = Math.Clamp(state.PageSize, 1, 10000), Filters = Group(state.Filters, 0),
            Columns = columns, Sorts = sorts
        };
    }

    public static IReadOnlyList<QuarkSavedView> Validate(IReadOnlyList<QuarkSavedView> views)
    {
        ArgumentNullException.ThrowIfNull(views);
        if (views.Count == 0) return Array.Empty<QuarkSavedView>();
        var ids = new HashSet<string>(views.Count, StringComparer.Ordinal);
        for (int i = 0; i < views.Count; i++)
        {
            var view = views[i];
            if (view is null || string.IsNullOrWhiteSpace(view.Id) || string.IsNullOrWhiteSpace(view.Name) || !ids.Add(view.Id))
                throw new JsonException("Invalid saved views.");
        }

        var result = new QuarkSavedView[views.Count];
        for (int i = 0; i < result.Length; i++)
        {
            var view = views[i];
            result[i] = view with { State = Normalize(view.State) };
        }
        return result;
    }
}
