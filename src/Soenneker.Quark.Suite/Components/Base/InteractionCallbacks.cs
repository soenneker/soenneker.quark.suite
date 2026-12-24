using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace Soenneker.Quark;

internal sealed class InteractionCallbacks
{
    internal EventCallback<MouseEventArgs> OnDoubleClick;
    internal EventCallback<MouseEventArgs> OnMouseOver;
    internal EventCallback<MouseEventArgs> OnMouseOut;
    internal EventCallback<KeyboardEventArgs> OnKeyDown;
    internal EventCallback<FocusEventArgs> OnFocus;
    internal EventCallback<FocusEventArgs> OnBlur;
}
