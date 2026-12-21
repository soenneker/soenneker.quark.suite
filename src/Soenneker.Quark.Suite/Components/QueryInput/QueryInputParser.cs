using System;
using System.Collections.Generic;
using Soenneker.Utils.PooledStringBuilders;

namespace Soenneker.Quark;

/// <summary>Parses whitespace-separated qualifiers, quoted values, escaped quotes/backslashes, free text, and case-insensitive AND/OR operators without executing queries.</summary>
public static class QueryInputParser
{
    private static readonly QueryInputResult Empty = new("", [], []);

    /// <summary>Parses a query. When fields are supplied, unknown qualifiers are reported as errors. Suggested values are not an allowlist.</summary>
    public static QueryInputResult Parse(string? query, IReadOnlyList<QueryInputField>? fields = null) => Parse(query, fields, true);

    /// <summary>Parses a query and reports an error for an OR operator when alternatives are disabled.</summary>
    public static QueryInputResult Parse(string? query, IReadOnlyList<QueryInputField>? fields, bool allowOr)
    {
        if (string.IsNullOrWhiteSpace(query)) return Empty;
        List<QueryInputFilter>? filters = null;
        string? firstText = null;
        List<string>? text = null;
        List<string>? errors = null;
        QueryInputExpression? conjunction = null, disjunction = null;
        QueryInputOperator? pending = null;
        int position = 0;
        while (ReadToken(query, fields, ref position) is { } token)
        {
            if (!token.Closed) (errors ??= []).Add($"Unclosed quote at position {token.Start}.");
            if (IsOperator(token.Text, token.Colon, token.HasQuotes))
            {
                if (!allowOr && string.Equals(token.Text, "OR", StringComparison.OrdinalIgnoreCase)) (errors ??= []).Add("OR is disabled for this search.");
                if (conjunction is null || pending is not null)
                    (errors ??= []).Add($"Unexpected operator '{token.Text}' at position {token.Start}.");
                else pending = string.Equals(token.Text, "OR", StringComparison.OrdinalIgnoreCase) ? QueryInputOperator.Or : QueryInputOperator.And;
                continue;
            }
            QueryInputExpression operand;
            if (token.Colon < 0)
            {
                if (firstText is null)
                    firstText = token.Text;
                else
                    (text ??= [firstText]).Add(token.Text);
                operand = new QueryInputTextExpression(token.Text);
            }
            else
            {
                bool excluded = token.Colon > 0 && token.Text[0] == '-';
                string key = token.Text[(excluded ? 1 : 0)..token.Colon];
                string value = token.Text[(token.Colon + 1)..];
                if (key.Length == 0) (errors ??= []).Add($"Missing field at position {token.Start}.");
                else if (fields is not null && IsBranch(fields, key))
                {
                    if (value.Length > 0) (errors ??= []).Add($"Choose a qualifier under '{key}'.");
                }
                else if (fields is not null && FindField(fields, key) is null)
                    (errors ??= []).Add($"Unknown field '{key}'.");
                if (value.Length == 0) (errors ??= []).Add($"Missing value for '{key}'.");
                var filter = new QueryInputFilter(key, value, excluded);
                (filters ??= []).Add(filter);
                operand = new QueryInputFilterExpression(filter);
            }
            if (pending == QueryInputOperator.Or && conjunction is not null)
            {
                disjunction = disjunction is null ? conjunction : new QueryInputBinaryExpression(disjunction, QueryInputOperator.Or, conjunction);
                conjunction = operand;
            }
            else conjunction = conjunction is null ? operand : new QueryInputBinaryExpression(conjunction, QueryInputOperator.And, operand);
            pending = null;
        }
        if (pending is not null) (errors ??= []).Add("Missing operand after logical operator.");
        QueryInputExpression? expression = disjunction is null ? conjunction : new QueryInputBinaryExpression(disjunction, QueryInputOperator.Or, conjunction!);
        return new QueryInputResult(text is null ? firstText ?? "" : string.Join(" ", text), filters?.ToArray() ?? [], errors?.ToArray() ?? []) { Expression = expression };
    }

    internal static bool IsOr(QueryInputToken token) => token.Colon < 0 && !token.HasQuotes &&
        string.Equals(token.Text, "OR", StringComparison.OrdinalIgnoreCase);

    internal static bool IsOperator(QueryInputToken token) => IsOperator(token.Text, token.Colon, token.HasQuotes);

    private static bool IsOperator(string text, int colon, bool hasQuotes) => colon < 0 && !hasQuotes &&
        (string.Equals(text, "AND", StringComparison.OrdinalIgnoreCase) || string.Equals(text, "OR", StringComparison.OrdinalIgnoreCase));

    /// <summary>Encodes a value for safe insertion as one query token.</summary>
    public static string Quote(string value)
    {
        bool quote = value.Length == 0 || string.Equals(value, "AND", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(value, "OR", StringComparison.OrdinalIgnoreCase);
        int escapes = 0;
        foreach (char c in value)
        {
            if (c is '"' or '\\')
                escapes++;
            else if (c == ':' || char.IsWhiteSpace(c))
                quote = true;
        }

        if (escapes == 0)
            return quote ? string.Concat("\"", value, "\"") : value;

        return string.Create(checked(value.Length + escapes + 2), value, static (destination, source) =>
        {
            int index = 0;
            destination[index++] = '"';
            foreach (char c in source)
            {
                if (c is '"' or '\\')
                    destination[index++] = '\\';
                destination[index++] = c;
            }
            destination[index] = '"';
        });
    }

    internal static QueryInputField? FindField(IReadOnlyList<QueryInputField> fields, string key)
    {
        for (int i = 0; i < fields.Count; i++)
        {
            QueryInputField field = fields[i];
            if (string.Equals(field.Key, key, StringComparison.OrdinalIgnoreCase))
                return field;
        }

        return null;
    }

    internal static bool IsBranch(IReadOnlyList<QueryInputField> fields, ReadOnlySpan<char> path)
    {
        for (int i = 0; i < fields.Count; i++)
        {
            string key = fields[i].Key;
            if (key.Length > path.Length && key[path.Length] == ':' && key.AsSpan().StartsWith(path, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    internal static IReadOnlyList<QueryInputToken> Tokenize(string query, IReadOnlyList<QueryInputField>? fields = null)
    {
        var tokens = new List<QueryInputToken>();
        int position = 0;
        while (ReadToken(query, fields, ref position) is { } token)
            tokens.Add(new QueryInputToken(token.Start, position, token.Text, token.Colon, token.Closed, token.HasQuotes));
        return tokens;
    }

    // Parsing consumes each token immediately. Only the editor needs a persistent token list.
    private static (int Start, string Text, int Colon, bool Closed, bool HasQuotes)? ReadToken(
        string query, IReadOnlyList<QueryInputField>? fields, ref int position)
    {
        while (position < query.Length && char.IsWhiteSpace(query[position]))
            position++;
        if (position == query.Length)
            return null;

        int start = position, colon = -1;
        bool quoted = false, hasQuotes = false, readingQualifier = true;
        int segment = start;
        using var value = new PooledStringBuilder(stackalloc char[128]);
        for (; position < query.Length; position++)
        {
            char c = query[position];
            if (c == '\\' && position + 1 < query.Length && query[position + 1] is '"' or '\\')
            {
                value.Append(query.AsSpan(segment, position - segment));
                segment = ++position;
                continue;
            }
            if (c == '"')
            {
                value.Append(query.AsSpan(segment, position - segment));
                segment = position + 1;
                quoted = !quoted;
                hasQuotes = true;
                continue;
            }
            if (!quoted && char.IsWhiteSpace(c))
                break;
            if (!quoted && c == ':' && readingQualifier)
            {
                colon = value.Length + position - segment;
                readingQualifier = fields is not null && IsBranch(fields, query.AsSpan(start, position - start).TrimStart('-'));
            }
        }

        if (segment == start)
            return (start, query[start..position], colon, !quoted, hasQuotes);

        value.Append(query.AsSpan(segment, position - segment));
        return (start, value.ToString(), colon, !quoted, hasQuotes);
    }
}
