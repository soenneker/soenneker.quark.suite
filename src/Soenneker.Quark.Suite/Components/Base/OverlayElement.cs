using Soenneker.Atomics.ValueBools;
using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Soenneker.Blazor.Utils.Ids;

namespace Soenneker.Quark;

/// <summary>
/// Focused base for overlay visibility state and overlay lifecycle callbacks.
/// </summary>
public abstract class OverlayElement : InteractiveElement
{
    internal override int InitialAttributeCapacity => 7;

    [Inject]
    protected IOverlayInterop OverlayInterop { get; set; } = null!;

    /// <summary>
    /// Gets or sets a value indicating whether visible.
    /// </summary>
    [Parameter]
    public bool Visible { get; set; }

    /// <summary>
    /// Gets or sets visible changed.
    /// </summary>
    [Parameter]
    public EventCallback<bool> VisibleChanged { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether show backdrop.
    /// </summary>
    [Parameter]
    public bool ShowBackdrop { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether blur backdrop.
    /// </summary>
    [Parameter]
    public bool BlurBackdrop { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether close on backdrop click.
    /// </summary>
    [Parameter]
    public bool CloseOnBackdropClick { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether close on escape.
    /// </summary>
    [Parameter]
    public bool CloseOnEscape { get; set; } = true;

    /// <summary>
    /// Gets or sets on show.
    /// </summary>
    [Parameter]
    public EventCallback OnShow { get; set; }

    /// <summary>
    /// Gets or sets on hide.
    /// </summary>
    [Parameter]
    public EventCallback OnHide { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether trap focus.
    /// </summary>
    [Parameter]
    public bool TrapFocus { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether lock scroll.
    /// </summary>
    [Parameter]
    public bool LockScroll { get; set; } = true;

    /// <summary>
    /// Gets or sets initial focus selector.
    /// </summary>
    [Parameter]
    public string? InitialFocusSelector { get; set; }

    private readonly string _overlayId = BlazorIdGenerator.New("quark-overlay");
    private bool _renderedVisible;
    private ElementReference _restoreFocusTarget;
    private ValueAtomicBool _hasRestoreFocusTarget;
    private ElementReference _overlayContentElement;
    private ValueAtomicBool _hasOverlayContentElement;
    private ValueAtomicBool _overlayBehaviorActive;
    private ValueAtomicBool _overlayDisposed;
    private (bool TrapFocus, bool LockScroll, string? InitialFocusSelector) _renderedOptions;

    protected override bool ShouldRender()
    {
        if (Visible != _renderedVisible)
            return true;

        return base.ShouldRender();
    }

    protected override Task OnAfterRenderAsync(bool firstRender)
    {
        var wasVisible = _renderedVisible;
        _renderedVisible = Visible;
        var options = (TrapFocus, LockScroll, InitialFocusSelector);
        bool optionsChanged = _renderedOptions != options;
        _renderedOptions = options;

        if (wasVisible == Visible && (!Visible || !optionsChanged))
            return base.OnAfterRenderAsync(firstRender);

        return HandleAfterRender(firstRender, wasVisible);
    }

    private async Task HandleAfterRender(bool firstRender, bool wasVisible)
    {
        await base.OnAfterRenderAsync(firstRender);

        if (Visible)
        {
            await OnOverlayShown();
            return;
        }

        if (!Visible && wasVisible)
            await OnOverlayHidden();
    }

    internal void SetRestoreFocusTarget(ElementReference elementReference)
    {
        _restoreFocusTarget = elementReference;
        _hasRestoreFocusTarget.Value = true;
    }

    internal async Task SetOverlayContentElement(ElementReference elementReference)
    {
        _overlayContentElement = elementReference;
        _hasOverlayContentElement.Value = true;

        if (Visible)
            await OnOverlayShown();
    }

    protected virtual async Task OnOverlayShown()
    {
        if (_overlayDisposed.Read() || !Visible)
            return;

        try
        {
            if (!_hasOverlayContentElement.Value)
            {
                if (LockScroll)
                {
                    await OverlayInterop.ActivateScrollLock(_overlayId);
                    _overlayBehaviorActive.Value = true;
                }
                else
                    await DeactivateOverlayBehavior();
            }
            else
            {
                await OverlayInterop.Activate(_overlayId, _overlayContentElement, TrapFocus, LockScroll, InitialFocusSelector);
                _overlayBehaviorActive.Value = true;
            }

            if (_overlayDisposed.Read() || !Visible)
                await DeactivateOverlayBehavior();
        }
        catch (Exception ex) when (ex is JSDisconnectedException or InvalidOperationException or TaskCanceledException or ObjectDisposedException)
        {
        }
    }

    protected virtual async Task OnOverlayHidden()
    {
        await DeactivateOverlayBehavior();
        await RestoreFocus();
    }

    protected async Task RestoreFocus()
    {
        if (!_hasRestoreFocusTarget.Value)
            return;

        try
        {
            await _restoreFocusTarget.FocusAsync();
        }
        catch
        {
        }
    }

    private async Task DeactivateOverlayBehavior()
    {
        if (!_overlayBehaviorActive.Value)
            return;

        try
        {
            // JavaScript tracks the lock owned by this overlay. Current parameters may
            // have changed since activation, so always release that owned lock.
            await OverlayInterop.Deactivate(_overlayId);
        }
        catch (Exception ex) when (ex is JSDisconnectedException or InvalidOperationException or TaskCanceledException or ObjectDisposedException)
        {
        }
        finally
        {
            _overlayBehaviorActive.Value = false;
        }
    }

    /// <summary>
    /// Asynchronously releases resources used by the current instance.
    /// </summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    public override async ValueTask DisposeAsync()
    {
        if (!_overlayDisposed.TrySetTrue())
            return;
        await DeactivateOverlayBehavior();
        await base.DisposeAsync();
    }

    protected override void ComputeRenderKeyCore(ref HashCode hc)
    {
        base.ComputeRenderKeyCore(ref hc);

        hc.Add(Visible);
        hc.Add(ShowBackdrop);
        hc.Add(BlurBackdrop);
        hc.Add(CloseOnBackdropClick);
        hc.Add(CloseOnEscape);
        hc.Add(VisibleChanged.HasDelegate);
        hc.Add(OnShow.HasDelegate);
        hc.Add(OnHide.HasDelegate);
        hc.Add(TrapFocus);
        hc.Add(LockScroll);
        hc.Add(InitialFocusSelector);
    }
}
