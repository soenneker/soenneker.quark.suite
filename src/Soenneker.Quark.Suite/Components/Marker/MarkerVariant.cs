using Soenneker.Gen.EnumValues;

namespace Soenneker.Quark;

/// <summary>Selects the layout of a conversation marker.</summary>
[EnumValue<string>]
public sealed partial class MarkerVariant
{
    public static readonly MarkerVariant Default = new("default");
    public static readonly MarkerVariant Border = new("border");
    public static readonly MarkerVariant Separator = new("separator");
}
