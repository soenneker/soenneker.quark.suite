using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
namespace Soenneker.Quark;
/// <summary>Evaluates filter state locally without reflection. Server applications can translate the same DTOs to their query language.</summary>
public static class FilterEvaluator
{
    private static readonly IReadOnlyList<FilterOperator> TextOperators = Array.AsReadOnly(new[] { FilterOperator.Equals, FilterOperator.NotEquals, FilterOperator.Contains, FilterOperator.StartsWith, FilterOperator.IsEmpty, FilterOperator.IsNotEmpty });
    private static readonly IReadOnlyList<FilterOperator> OrderedOperators = Array.AsReadOnly(new[] { FilterOperator.Equals, FilterOperator.NotEquals, FilterOperator.GreaterThan, FilterOperator.LessThan, FilterOperator.IsEmpty, FilterOperator.IsNotEmpty });
    private static readonly IReadOnlyList<FilterOperator> ValueOperators = Array.AsReadOnly(new[] { FilterOperator.Equals, FilterOperator.NotEquals, FilterOperator.IsEmpty, FilterOperator.IsNotEmpty });
    public static IReadOnlyList<FilterOperator> Operators(FilterFieldType type) => type switch
    {
        FilterFieldType.Text => TextOperators,
        FilterFieldType.Number or FilterFieldType.Date => OrderedOperators,
        _ => ValueOperators
    };
    internal static FilterField? FindField(IReadOnlyList<FilterField> fields, string key)
    {
        for (int i = 0; i < fields.Count; i++)
        {
            var field = fields[i];
            if (field.Key == key) return field;
        }
        return null;
    }

    internal static SelectOption? FindChoice(IReadOnlyList<SelectOption>? choices, string? value, bool enabledOnly)
    {
        if (choices is null) return null;
        for (int i = 0; i < choices.Count; i++)
        {
            var choice = choices[i];
            if (choice.Value == value && (!enabledOnly || !choice.Disabled)) return choice;
        }
        return null;
    }

    public static bool IsValid(FilterRule rule, FilterField field) => TryParseRule(rule, field, out _, out _);

    private static bool TryParseRule(FilterRule rule, FilterField field, out decimal number, out DateOnly date)
    {
        number = default;
        date = default;
        if (!Operators(field.Type).Contains(rule.Operator)) return false;
        if (rule.Operator is FilterOperator.IsEmpty or FilterOperator.IsNotEmpty) return true;
        return field.Type switch
        {
            FilterFieldType.Number => decimal.TryParse(rule.Value, NumberStyles.Number, CultureInfo.InvariantCulture, out number),
            FilterFieldType.Date => DateOnly.TryParseExact(rule.Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date),
            FilterFieldType.Boolean => bool.TryParse(rule.Value, out _),
            FilterFieldType.Choice => FindChoice(field.Choices, rule.Value, true) is not null,
            _ => rule.Value is not null
        };
    }
    public static bool Matches(FilterGroup group, IReadOnlyList<FilterField> fields, Func<string, object?> getValue)
    {
        bool all = group.Junction == FilterJunction.All;
        for (int i = 0; i < group.Rules.Count; i++)
        {
            var rule = group.Rules[i];
            var field = FindField(fields, rule.Field);
            bool result = field is not null && Match(rule, field, getValue(rule.Field));
            if (result != all) return result;
        }
        for (int i = 0; i < group.Groups.Count; i++)
        {
            bool result = Matches(group.Groups[i], fields, getValue);
            if (result != all) return result;
        }
        return all || (group.Rules.Count == 0 && group.Groups.Count == 0);
    }

    /// <summary>Snapshots a filter into a reusable, short-circuiting predicate. Recompile when filter rules or field definitions change.</summary>
    public static Func<T, bool> Compile<T>(FilterGroup group, IReadOnlyList<FilterField> fields, Func<T, string, object?> getValue)
    {
        int count = group.Rules.Count + group.Groups.Count;
        if (count == 0) return static _ => true;
        if (count == 1)
            return group.Rules.Count == 1 ? CompileRule(group.Rules[0], fields, getValue) : Compile(group.Groups[0], fields, getValue);

        var predicates = new Func<T, bool>[count];
        for (int i = 0; i < group.Rules.Count; i++)
            predicates[i] = CompileRule(group.Rules[i], fields, getValue);
        for (int i = 0; i < group.Groups.Count; i++)
            predicates[group.Rules.Count + i] = Compile(group.Groups[i], fields, getValue);
        return Combine(predicates, group.Junction);
    }

    private static Func<T, bool> CompileRule<T>(FilterRule rule, IReadOnlyList<FilterField> fields, Func<T, string, object?> getValue)
    {
        var field = FindField(fields, rule.Field);
        if (field is null || !TryParseRule(rule, field, out var number, out var date)) return static _ => false;
        return item => MatchValidated(rule, field, getValue(item, rule.Field), number, date);
    }

    private static Func<T, bool> Combine<T>(Func<T, bool>[] predicates, FilterJunction junction)
    {
        bool all = junction == FilterJunction.All;
        return item =>
        {
            foreach (var predicate in predicates)
            {
                bool result = predicate(item);
                if (result != all) return result;
            }
            return all;
        };
    }
    private static bool Match(FilterRule rule, FilterField field, object? raw)
    {
        if (!TryParseRule(rule, field, out var number, out var date)) return false;
        return MatchValidated(rule, field, raw, number, date);
    }
    private static bool MatchValidated(FilterRule rule, FilterField field, object? raw, decimal expectedNumber, DateOnly expectedDate)
    {
        if (rule.Operator is FilterOperator.IsEmpty or FilterOperator.IsNotEmpty)
        {
            bool empty = string.IsNullOrEmpty(Convert.ToString(raw, CultureInfo.InvariantCulture));
            return rule.Operator == FilterOperator.IsEmpty ? empty : !empty;
        }
        int comparison;
        if (field.Type == FilterFieldType.Number)
        {
            decimal number;
            switch (raw)
            {
                case decimal d: number = d; break;
                case int i: number = i; break;
                case long l: number = l; break;
                case uint i: number = i; break;
                case ulong l: number = l; break;
                case short i: number = i; break;
                case ushort i: number = i; break;
                case byte i: number = i; break;
                case sbyte i: number = i; break;
                default:
                    if (!decimal.TryParse(Convert.ToString(raw, CultureInfo.InvariantCulture), NumberStyles.Number, CultureInfo.InvariantCulture, out number)) return false;
                    break;
            }
            comparison = number.CompareTo(expectedNumber);
        }
        else if (field.Type == FilterFieldType.Date)
        {
            DateOnly date;
            if (raw is DateOnly dateOnly) date = dateOnly;
            else if (raw is DateTime dateTime) date = DateOnly.FromDateTime(dateTime);
            else if (raw is DateTimeOffset offset) date = DateOnly.FromDateTime(offset.DateTime);
            else if (!DateOnly.TryParse(Convert.ToString(raw, CultureInfo.InvariantCulture), CultureInfo.InvariantCulture, DateTimeStyles.None, out date)) return false;
            comparison = date.CompareTo(expectedDate);
        }
        else
        {
            string? value = Convert.ToString(raw, CultureInfo.InvariantCulture);
            if (value is null) return false;
            if (rule.Operator == FilterOperator.Contains) return value.Contains(rule.Value!, StringComparison.OrdinalIgnoreCase);
            if (rule.Operator == FilterOperator.StartsWith) return value.StartsWith(rule.Value!, StringComparison.OrdinalIgnoreCase);
            comparison = string.Compare(value, rule.Value, StringComparison.OrdinalIgnoreCase);
        }
        return rule.Operator switch
        {
            FilterOperator.Equals => comparison == 0, FilterOperator.NotEquals => comparison != 0,
            FilterOperator.GreaterThan => comparison > 0, FilterOperator.LessThan => comparison < 0,
            _ => false
        };
    }
}
