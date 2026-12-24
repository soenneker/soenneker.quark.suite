using System;
using System.Collections.Generic;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Soenneker.Quark;

public partial class Div : InteractiveElement, IDiv
{
    private Action<ElementReference>? _capture;

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, "div");
        // BuildAttributes already resolves duplicate keys. Enumerating the concrete
        // dictionary avoids boxing its enumerator and Blazor's duplicate scan.
        foreach (var pair in BuildAttributes())
            builder.AddAttribute(1, pair.Key, pair.Value);
        builder.AddElementReferenceCapture(2, _capture ??= element => ElementRef = element);
        builder.AddContent(3, ChildContent);
        builder.CloseElement();
    }

    protected override bool IndependentChildContent => GetType() == typeof(Div) && Preset is null && Presets is null;
    protected override void ApplyDefaultParameters()
    {
        base.ApplyDefaultParameters();
        DataSlot ??= "div";
    }

    protected override void BuildOwnedAttributes(Dictionary<string, object> attrs)
    {
        base.BuildOwnedAttributes(attrs);

        if (OnClick.HasDelegate)
            SetEventAttribute(attrs, "onclick", OnClick);
    }
}
