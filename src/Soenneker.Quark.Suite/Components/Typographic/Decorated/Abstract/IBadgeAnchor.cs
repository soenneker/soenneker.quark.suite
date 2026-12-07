using Microsoft.AspNetCore.Components;

namespace Soenneker.Quark;

/// <summary>Wraps content and anchors an optional badge over one of its outside corners.</summary>
public interface IBadgeAnchor : IElement
{
    /// <summary>Content centered on the selected corner, typically a badge.</summary>
    RenderFragment? BadgeContent { get; set; }

    /// <summary>Corner of the wrapped content where the badge appears. Defaults to the top right.</summary>
    BadgeCorner Corner { get; set; }
}
