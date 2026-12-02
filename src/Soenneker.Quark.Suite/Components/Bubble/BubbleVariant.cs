using Soenneker.Gen.EnumValues;

namespace Soenneker.Quark;

/// <summary>Selects the surface and foreground colors of a conversation bubble.</summary>
[EnumValue<string>]
public sealed partial class BubbleVariant
{
    public static readonly BubbleVariant Primary = new("primary");
    public static readonly BubbleVariant Secondary = new("secondary");
    public static readonly BubbleVariant Muted = new("muted");
    public static readonly BubbleVariant Tinted = new("tinted");
    public static readonly BubbleVariant Outline = new("outline");
    public static readonly BubbleVariant Destructive = new("destructive");
    public static readonly BubbleVariant Ghost = new("ghost");
}
