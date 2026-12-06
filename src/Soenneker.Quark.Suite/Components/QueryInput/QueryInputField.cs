using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Soenneker.Quark;

/// <summary>A query qualifier and its optional suggested values. Use colon-separated keys for nested qualifiers (e.g. content:contains). Declare leaves only. The label names the final segment. Segments must contain no whitespace, quotes, or leading minus.</summary>
public sealed record QueryInputField(string Key, string Label, IReadOnlyList<SelectOption>? Values = null)
{
    /// <summary>Keep suggesting this qualifier after it has been used in the current conjunction.</summary>
    public bool Repeatable { get; init; }

    /// <summary>Optional server-backed value lookup for this field. Overrides the component provider; receives cancellation when superseded.</summary>
    public Func<QueryInputRequest, CancellationToken, ValueTask<IReadOnlyList<SelectOption>>>? SuggestValues { get; init; }
}
