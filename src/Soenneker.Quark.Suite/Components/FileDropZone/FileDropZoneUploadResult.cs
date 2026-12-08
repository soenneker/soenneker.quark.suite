using System.Collections.Generic;

namespace Soenneker.Quark;

/// <summary>The persisted upload, either ready now or accepted for background processing.</summary>
public sealed record FileDropZoneUploadResult
{
    /// <summary>The nonempty persisted file identifier used for deletion.</summary>
    public required string ServerId { get; init; }
    /// <summary>Complete when ready, or Processing while a background server job continues.</summary>
    public FileDropZoneState State { get; init; } = FileDropZoneState.Complete;
    /// <summary>Concurrent processing stages keyed by display name. Each percentage may be null for indeterminate progress.</summary>
    public IReadOnlyDictionary<string, int?>? ProcessingStages { get; init; }
    /// <summary>Optional background processing percentage; null means indeterminate.</summary>
    public int? Progress { get; init; }
    /// <summary>Optional background stage label, such as “Checking for viruses”.</summary>
    public string? StatusText { get; init; }
}
