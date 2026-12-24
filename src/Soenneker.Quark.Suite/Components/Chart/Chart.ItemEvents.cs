using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;

namespace Soenneker.Quark;

public partial class Chart
{
    private Dictionary<(int Index, int Series), ItemEvents>? _itemEvents;

    private ItemEvents GetItemEvents(int index, int series)
    {
        var events = _itemEvents ??= [];
        var key = (index, series);
        if (!events.TryGetValue(key, out var item)) events.Add(key, item = new ItemEvents(this, index, series));
        return item;
    }

    private void PruneItemEvents()
    {
        if (_itemEvents is null) return;
        foreach (var entry in _itemEvents)
        {
            var (index, series) = entry.Key;
            if (series == -3 ? index >= Series.Count || IsRadial :
                index >= PointCount || series >= Series.Count || (series == -2) != IsRadial)
                _itemEvents.Remove(entry.Key);
        }
    }

    // Keep each delegate target identical to its Blazor receiver. The renderer can
    // then store the delegate directly instead of boxing a callback on every update.
    private sealed class ItemEvents(Chart owner, int index, int series) : IHandleEvent
    {
        private Action? _hover;
        private Func<Task>? _press, _focus;
        private ItemActions? _actions;

        internal EventCallback Hover => new(this, _hover ??= HandleHover);
        internal EventCallback Press => new(this, _press ??= HandlePress);
        internal EventCallback Focus => new(this, _focus ??= HandleFocus);
        internal ItemActions Actions => _actions ??= new(owner, index, series);

        public Task HandleEventAsync(EventCallbackWorkItem callback, object? argument) =>
            owner.HoverEvents.HandleEventAsync(callback, argument);

        private void HandleHover()
        {
            if (series == -2) owner.HoverEvents.Slice(index);
            else if (series == -1) owner.HoverEvents.Category(index);
            else owner.HoverEvents.Point(index, series);
        }

        private Task HandlePress() => series == -1 ? owner.HoverEvents.PressCategory(index) : owner.HoverEvents.PressPoint(index, series);
        private Task HandleFocus() => owner.HoverEvents.FocusPoint(index, series);
    }
}
