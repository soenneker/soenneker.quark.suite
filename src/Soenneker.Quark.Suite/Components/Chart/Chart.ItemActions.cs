using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace Soenneker.Quark;

public partial class Chart
{
    // Actions use the component's normal event lifecycle, including async invalidation.
    private sealed class ItemActions(Chart owner, int index, int series) : IHandleEvent
    {
        private Func<Task>? _complete, _click;
        private Func<KeyboardEventArgs, Task>? _keyDown;

        internal EventCallback Complete => new(this, _complete ??= HandleComplete);
        internal EventCallback Click => new(this, _click ??= HandleClick);
        internal EventCallback<KeyboardEventArgs> KeyDown => new(this, _keyDown ??= HandleKeyDown);

        public Task HandleEventAsync(EventCallbackWorkItem callback, object? argument) =>
            ((IHandleEvent)owner).HandleEventAsync(callback, argument);

        private Task HandleComplete() => owner.CompleteRangeSelection(index);
        private Task HandleKeyDown(KeyboardEventArgs args) => series == -2 ? owner.HandleSliceKeyDown(args, index) : owner.HandlePointKeyDown(args, index, series);
        private Task HandleClick()
        {
            if (series == -3)
            {
                owner.ToggleSeries(index);
                return Task.CompletedTask;
            }
            return series == -2 ? owner.SelectSlice(index) : owner.Options.EnableRangeSelection ? Task.CompletedTask : owner.SelectPoint(index, series);
        }
    }
}
