using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Soenneker.Blazor.Extensions.EventCallback;

namespace Soenneker.Quark;

/// <summary>
/// Focused interaction base for keyboard, mouse, and focus concerns beyond universal click handling.
/// </summary>
public abstract class InteractiveElement : Element
{
    /// <summary>
    /// Gets or sets whether the interactive element is unavailable.
    /// </summary>
    [Parameter]
    public bool? AriaDisabled { get; set; }

    /// <summary>
    /// Gets or sets whether the controlled content is expanded.
    /// </summary>
    [Parameter]
    public bool? AriaExpanded { get; set; }

    /// <summary>
    /// Gets or sets the popup type: false, true, menu, listbox, tree, grid, or dialog.
    /// </summary>
    [Parameter]
    public string? AriaHasPopup { get; set; }


    /// <summary>
    /// Gets or sets on click.
    /// </summary>
    [Parameter]
    public EventCallback<MouseEventArgs> OnClick { get; set; }

    private InteractionCallbacks? _callbacks;

#pragma warning disable BL0007 // Keep uncommon callbacks off the default instance.
    [Parameter]
    public EventCallback<MouseEventArgs> OnDoubleClick
    {
        get => _callbacks?.OnDoubleClick ?? default;
        set
        {
            if (_callbacks is not null || !value.Equals(default(EventCallback<MouseEventArgs>)))
                (_callbacks ??= new()).OnDoubleClick = value;
        }
    }

    [Parameter]
    public EventCallback<MouseEventArgs> OnMouseOver
    {
        get => _callbacks?.OnMouseOver ?? default;
        set
        {
            if (_callbacks is not null || !value.Equals(default(EventCallback<MouseEventArgs>)))
                (_callbacks ??= new()).OnMouseOver = value;
        }
    }

    [Parameter]
    public EventCallback<MouseEventArgs> OnMouseOut
    {
        get => _callbacks?.OnMouseOut ?? default;
        set
        {
            if (_callbacks is not null || !value.Equals(default(EventCallback<MouseEventArgs>)))
                (_callbacks ??= new()).OnMouseOut = value;
        }
    }

    [Parameter]
    public EventCallback<KeyboardEventArgs> OnKeyDown
    {
        get => _callbacks?.OnKeyDown ?? default;
        set
        {
            if (_callbacks is not null || !value.Equals(default(EventCallback<KeyboardEventArgs>)))
                (_callbacks ??= new()).OnKeyDown = value;
        }
    }

    [Parameter]
    public EventCallback<FocusEventArgs> OnFocus
    {
        get => _callbacks?.OnFocus ?? default;
        set
        {
            if (_callbacks is not null || !value.Equals(default(EventCallback<FocusEventArgs>)))
                (_callbacks ??= new()).OnFocus = value;
        }
    }

    [Parameter]
    public EventCallback<FocusEventArgs> OnBlur
    {
        get => _callbacks?.OnBlur ?? default;
        set
        {
            if (_callbacks is not null || !value.Equals(default(EventCallback<FocusEventArgs>)))
                (_callbacks ??= new()).OnBlur = value;
        }
    }

#pragma warning restore BL0007

    protected override void BuildOwnedAttributes(Dictionary<string, object> attrs)
    {
        base.BuildOwnedAttributes(attrs);
        if (AriaDisabled.HasValue)
            attrs["aria-disabled"] = AriaDisabled.Value ? "true" : "false";

        if (AriaExpanded.HasValue)
            attrs["aria-expanded"] = AriaExpanded.Value ? "true" : "false";

        if (AriaHasPopup is not null)
            attrs["aria-haspopup"] = AriaHasPopup;


        if (_callbacks is null) return;
        if (_callbacks.OnDoubleClick.HasDelegate)
            SetEventAttribute(attrs, "ondblclick", _callbacks.OnDoubleClick);

        if (_callbacks.OnMouseOver.HasDelegate)
            SetEventAttribute(attrs, "onmouseover", _callbacks.OnMouseOver);

        if (_callbacks.OnMouseOut.HasDelegate)
            SetEventAttribute(attrs, "onmouseout", _callbacks.OnMouseOut);

        if (_callbacks.OnKeyDown.HasDelegate)
            SetEventAttribute(attrs, "onkeydown", _callbacks.OnKeyDown);

        if (_callbacks.OnFocus.HasDelegate)
            SetEventAttribute(attrs, "onfocus", _callbacks.OnFocus);

        if (_callbacks.OnBlur.HasDelegate)
            SetEventAttribute(attrs, "onblur", _callbacks.OnBlur);
    }

    protected virtual Task HandleClick(MouseEventArgs e) => OnClick.InvokeIfHasDelegate(e);
    protected virtual Task HandleDoubleClick(MouseEventArgs e) => OnDoubleClick.InvokeIfHasDelegate(e);
    protected virtual Task HandleMouseOver(MouseEventArgs e) => OnMouseOver.InvokeIfHasDelegate(e);
    protected virtual Task HandleMouseOut(MouseEventArgs e) => OnMouseOut.InvokeIfHasDelegate(e);
    protected virtual Task HandleKeyDown(KeyboardEventArgs e) => OnKeyDown.InvokeIfHasDelegate(e);
    protected virtual Task HandleFocus(FocusEventArgs e) => OnFocus.InvokeIfHasDelegate(e);
    protected virtual Task HandleBlur(FocusEventArgs e) => OnBlur.InvokeIfHasDelegate(e);

    protected override void ComputeRenderKeyCore(ref HashCode hc)
    {
        base.ComputeRenderKeyCore(ref hc);
        hc.Add(AriaDisabled);
        hc.Add(AriaExpanded);
        hc.Add(AriaHasPopup);


        hc.Add(OnClick.HasDelegate);
        hc.Add(OnDoubleClick.HasDelegate);
        hc.Add(OnMouseOver.HasDelegate);
        hc.Add(OnMouseOut.HasDelegate);
        hc.Add(OnKeyDown.HasDelegate);
        hc.Add(OnFocus.HasDelegate);
        hc.Add(OnBlur.HasDelegate);
    }
}
