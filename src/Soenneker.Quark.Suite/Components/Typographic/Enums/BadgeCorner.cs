using Soenneker.Gen.EnumValues;

namespace Soenneker.Quark;

/// <summary>A physical corner of a badge anchor.</summary>
[EnumValue]
public sealed partial class BadgeCorner
{
    public static readonly BadgeCorner TopRight = new(0);
    public static readonly BadgeCorner TopLeft = new(1);
    public static readonly BadgeCorner BottomRight = new(2);
    public static readonly BadgeCorner BottomLeft = new(3);
}
