using System;
using System.Buffers;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;

namespace Soenneker.Quark;

internal static class ConsoleJsonFormatter
{
    internal static ConsoleJsonContent Format(string text)
    {
        StringBuilder? result = null;
        var copied = 0;
        List<string>? payloads = null;
        ArrayBufferWriter<byte>? output = null;
        Utf8JsonWriter? writer = null;
        (int End, int Next)[]? boundaries = null;
        int offset = 0;
        try
        {
            for (var start = 0; start < text.Length; start++)
            {
                char first = text[start];
                if (first is not ('"' or '{' or '[')) continue;

                int end = boundaries is null ? FindEnd(text, start) : boundaries[start - offset].End;
                if (boundaries is not null && end >= 0) end += offset;
                if (end < 0 && boundaries is null && start + 1 < text.Length)
                {
                    // An unterminated prefix can still contain complete JSON later in the line.
                    offset = start + 1;
                    boundaries = ArrayPool<(int End, int Next)>.Shared.Rent(text.Length - offset);
                    IndexSuffix(text.AsSpan(offset), boundaries);
                }
                if (end < 0) continue;
                try
                {
                    using JsonDocument candidate = JsonDocument.Parse(text.AsMemory(start, end - start + 1));
                    using JsonDocument? decoded = candidate.RootElement.ValueKind == JsonValueKind.String
                        ? ParseContainer(candidate.RootElement.GetString()!) : null;
                    JsonElement value = decoded?.RootElement ?? candidate.RootElement;
                    if (value.ValueKind is JsonValueKind.Object or JsonValueKind.Array)
                    {
                        output ??= new ArrayBufferWriter<byte>();
                        output.ResetWrittenCount();
                        if (writer is null)
                            writer = new Utf8JsonWriter(output, new JsonWriterOptions { Indented = true });
                        else
                            writer.Reset(output);
                        value.WriteTo(writer);
                        writer.Flush();
                        result ??= new StringBuilder(text.Length);
                        result.Append(text, copied, start - copied);
                        result.Append(value.ValueKind == JsonValueKind.Object ? "{ \u2026 }" : "[ \u2026 ]");
                        (payloads ??= []).Add(Encoding.UTF8.GetString(output.WrittenSpan));
                        copied = end + 1;
                    }
                }
                catch (JsonException)
                {
                    // Ordinary brackets, quoted messages and malformed payloads remain unchanged.
                }
                start = end;
            }
        }
        finally
        {
            writer?.Dispose();
            if (boundaries is not null)
                ArrayPool<(int End, int Next)>.Shared.Return(boundaries);
        }

        return new ConsoleJsonContent(result is null ? text : result.Append(text, copied, text.Length - copied).ToString(), payloads is null ? Array.Empty<string>() : payloads);
    }

    private static JsonDocument? ParseContainer(string text)
    {
        ReadOnlySpan<char> trimmed = text.AsSpan().TrimStart();
        return !trimmed.IsEmpty && trimmed[0] is '{' or '[' ? JsonDocument.Parse(text) : null;
    }

    // Work backwards so nested groups can skip to the next closer in constant time.
    // Quoted text has a separate scan state because a backslash consumes the following character.
    private static void IndexSuffix(ReadOnlySpan<char> text, Span<(int End, int Next)> index)
    {
        int closer = -1, quote = -1, quoteAfterNext = -1;
        for (int i = text.Length - 1; i >= 0; i--)
        {
            char c = text[i];
            int end = c == '"' ? quote : closer;
            index[i] = (end, closer);
            if (c is '}' or ']')
                closer = i;
            else if (c is '"' or '{' or '[')
                closer = end < 0 ? -1 : index[end].Next;

            int previous = quote;
            if (c == '"') quote = i;
            else if (c == '\\') quote = quoteAfterNext;
            quoteAfterNext = previous;
        }
    }

    private static int FindEnd(string text, int start)
    {
        bool quoted = text[start] == '"';
        var depth = quoted ? 0 : 1;
        for (var i = start + 1; i < text.Length; i++)
        {
            char c = text[i];
            if (quoted)
            {
                if (c == '\\') i++;
                else if (c == '"')
                {
                    quoted = false;
                    if (depth == 0) return i;
                }
            }
            else if (c == '"') quoted = true;
            else if (c is '{' or '[') depth++;
            else if (c is '}' or ']')
            {
                if (--depth == 0) return i;
            }
        }
        return -1;
    }
}
