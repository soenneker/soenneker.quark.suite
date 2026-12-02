using Soenneker.Gen.EnumValues;

namespace Soenneker.Quark;

/// <summary>Describes the progress of a trace step.</summary>
[EnumValue<string>]
public sealed partial class TraceState
{
    public static readonly TraceState Completed = new("completed");
    public static readonly TraceState Running = new("running");
    public static readonly TraceState Pending = new("pending");
    public static readonly TraceState Error = new("error");
}
