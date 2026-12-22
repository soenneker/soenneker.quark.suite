using Soenneker.Utils.PooledStringBuilders;
using System;
using System.Buffers;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using System.Threading;

namespace Soenneker.Quark;

internal static class ConsoleJsonFormatter
{
    // Keep at most one small writer between log entries, even when panels render concurrently.
    private static Tuple<ArrayBufferWriter<byte>, Utf8JsonWriter>? _cachedWriter;

    internal static ConsoleJsonContent Format(string text)
    {
        int start = text.AsSpan().IndexOfAny('"', '{', '[');
        if (start < 0) return new ConsoleJsonContent(text, Array.Empty<string>());
        return FormatCandidates(text, start);
    }

    private static ConsoleJsonContent FormatCandidates(string text, int start)
    {
        var result = new PooledStringBuilder(stackalloc char[128]);
        string? firstPayload = null;
        var copied = 0;
        List<string>? payloads = null;
        Tuple<ArrayBufferWriter<byte>, Utf8JsonWriter>? buffers = null;
        (int End, int Next)[]? boundaries = null;
        int offset = 0;
        try
        {
            for (; start < text.Length; start++)
            {
                if (text[start] is not ('"' or '{' or '['))
                {
                    int next = text.AsSpan(start).IndexOfAny('"', '{', '[');
                    if (next < 0) break;
                    start += next;
                }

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
                        buffers ??= Interlocked.Exchange(ref _cachedWriter, null) ?? CreateWriter();
                        (ArrayBufferWriter<byte> output, Utf8JsonWriter writer) = buffers;
                        writer.Reset();
                        value.WriteTo(writer);
                        writer.Flush();
                        string marker = value.ValueKind == JsonValueKind.Object ? "{ \u2026 }" : "[ \u2026 ]";
                        string payload = Encoding.UTF8.GetString(output.WrittenSpan);
                        output.Clear();
                        result.Append(text.AsSpan(copied, start - copied));
                        result.Append(marker);
                        if (firstPayload is null) firstPayload = payload;
                        else (payloads ??= new List<string>(4) { firstPayload }).Add(payload);
                        copied = end + 1;
                    }
                }
                catch (JsonException)
                {
                    // Ordinary brackets, quoted messages and malformed payloads remain unchanged.
                }
                start = end;
            }

            if (firstPayload is null)
                return new ConsoleJsonContent(text, Array.Empty<string>());

            result.Append(text.AsSpan(copied));
            return new ConsoleJsonContent(result.ToString(), payloads is null ? new[] { firstPayload } : payloads);
        }
        finally
        {
            result.Dispose(clear: true);
            if (buffers is not null && (buffers.Item1.Capacity > 32768 || buffers.Item1.WrittenCount != 0 ||
                Interlocked.CompareExchange(ref _cachedWriter, buffers, null) is not null))
                buffers.Item2.Dispose();
            if (boundaries is not null)
                ArrayPool<(int End, int Next)>.Shared.Return(boundaries);
        }
    }

    private static Tuple<ArrayBufferWriter<byte>, Utf8JsonWriter> CreateWriter()
    {
        var output = new ArrayBufferWriter<byte>();
        // Each reset is followed by exactly one complete, already parsed JsonElement.
        return Tuple.Create(output, new Utf8JsonWriter(output, new JsonWriterOptions { Indented = true, SkipValidation = true }));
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
                int next = text.AsSpan(i).IndexOfAny('\\', '"');
                if (next < 0) return -1;
                i += next;
                if (text[i] == '\\') i++;
                else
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
