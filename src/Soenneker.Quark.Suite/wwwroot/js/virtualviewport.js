// Minified and unminified adapters can coexist; share viewport ownership across both module URLs.
const viewportStates = globalThis[Symbol.for("quark.virtual.viewports")] ??= new WeakMap();
const estimatedHeight = 24;
const overscan = 8;

// Fenwick sums keep scrolling and individual row measurements logarithmic.
function rebuildHeights(state) {
    const keys = state.keys ?? [];
    state.indexes = new Map();
    state.tree = new Float64Array(keys.length + 1);
    for (let i = 0; i < keys.length; i++) {
        state.indexes.set(keys[i], i);
        state.tree[i + 1] += state.heights.get(keys[i]) ?? state.estimate;
        const parent = i + 1 + ((i + 1) & -(i + 1));
        if (parent < state.tree.length) state.tree[parent] += state.tree[i + 1];
    }
}
function appendHeights(state, start) {
    const keys = state.keys;
    if (state.tree.length <= keys.length) {
        const tree = new Float64Array(Math.max(keys.length + 1, Math.ceil(state.tree.length * 1.5)));
        tree.set(state.tree);
        state.tree = tree;
    }
    // Build each new Fenwick node from the disjoint ranges immediately to its left.
    for (let i = start + 1; i <= keys.length; i++) {
        const key = keys[i - 1];
        state.indexes.set(key, i - 1);
        let sum = state.heights.get(key) ?? state.estimate;
        const boundary = i - (i & -i);
        for (let child = i - 1; child > boundary; child -= child & -child) sum += state.tree[child];
        state.tree[i] = sum;
    }
}
function prefix(state, count) {
    let sum = 0;
    for (let i = count; i > 0; i -= i & -i) sum += state.tree[i];
    return sum;
}
function indexAt(state, offset) {
    const count = state.keys?.length ?? 0;
    let index = 0, sum = 0;
    for (let bit = 2 ** Math.floor(Math.log2(Math.max(1, count))); bit >= 1; bit /= 2) {
        const next = index + bit;
        if (next <= count && sum + state.tree[next] <= offset) { index = next; sum += state.tree[next]; }
    }
    return Math.min(index, Math.max(0, count - 1));
}
function measure(state, key, height) {
    const index = state.indexes.get(key);
    if (index === undefined) return;
    const previous = state.heights.get(key) ?? state.estimate;
    if (height === previous) return;
    if (height === state.estimate) state.heights.delete(key);
    else state.heights.set(key, height);
    for (let i = index + 1; i <= state.keys.length; i += i & -i) state.tree[i] += height - previous;
}

function contentTop(element, state) {
    const spacer = element.querySelector(state.spacerSelector);
    return spacer ? spacer.getBoundingClientRect().top - state.scroller.getBoundingClientRect().top + state.scroller.scrollTop - state.scroller.clientTop : 0;
}

function rememberAnchor(element, state) {
    if (!state.keys?.length) return;
    const offset = Math.max(0, state.scroller.scrollTop - contentTop(element, state));
    const index = indexAt(state, offset);
    state.anchor ??= {};
    state.anchor.key = state.keys[index];
    state.anchor.offset = offset - prefix(state, index);
}

function schedule(element, state) {
    if (!state.frame && !state.destroyed) state.frame = window.requestAnimationFrame(state.runRefresh ??= () => refresh(element, state));
}

function measureRows(element, state) {
    state.rowsDirty = false;
    const currentRows = state.nextRows ??= new Set();
    let requestedRow;
    for (const row of element.querySelectorAll(state.rowSelector)) {
        if (row.parentElement && row.parentElement !== element) continue;
        currentRows.add(row);
        const key = row.getAttribute(state.keyAttribute);
        if (state.scrollRequest && key === state.scrollRequest.key) requestedRow = row;
        measure(state, key, Math.max(1, row.getBoundingClientRect().height));
        if (!state.rows.has(row)) state.resize.observe(row);
    }
    for (const row of state.rows) if (!currentRows.has(row)) state.resize.unobserve(row);
    state.nextRows = state.rows;
    state.nextRows.clear();
    state.rows = currentRows;
    return requestedRow;
}

function refresh(element, state) {
    state.frame = 0;
    if (state.destroyed) return;
    // Pure scrolling changes the window, not the heights of its mounted rows.
    const requestedRow = state.rowsDirty || state.scrollRequest ? measureRows(element, state) : null;
    const total = prefix(state, state.keys?.length ?? 0);

    if (state.hasAfter && total <= state.scroller.clientHeight + 100 && !state.loadingAfter && state.receiver && state.afterCursor !== (state.keys?.at(-1) ?? null)) {
        state.afterCursor = state.keys?.at(-1) ?? null;
        state.loadingAfter = true;
        state.receiver.invokeMethodAsync('RequestAfter').catch(() => {}).finally(() => {
            state.loadingAfter = false;
            schedule(element, state);
        });
    }
    const top = contentTop(element, state);
    let target = state.scroller.scrollTop;
    const position = state.parentScroll && state.scroller.dataset?.threadPosition;
    if (position && !state.positioned && state.keys?.length) {
        const index = state.indexes.get(state.scroller.dataset.lastAnchorKey);
        const end = Math.max(0, top + total - state.scroller.clientHeight);
        target = position === "start" ? 0 : position === "last-anchor" && index != null
            ? Math.min(end, top + prefix(state, index)) : end;
        state.follow = target >= end;
        state.positioned = true;
        state.anchor = !state.follow && position === "last-anchor" && index != null
            ? { key: state.keys[index], offset: 0 } : null;
    } else if (state.follow && (state.autoScroll || state.autoScrollOnce)) {
        target = state.keys ? Math.max(0, top + total - state.scroller.clientHeight) : state.scroller.scrollHeight;
        state.autoScrollOnce = false;
    } else if (state.anchor && state.keys) {
        const index = (state.indexes.get(state.anchor.key) ?? -1);
        if (index >= 0) target = Math.max(0, top + prefix(state, index) + state.anchor.offset);
    }
    if (state.scrollRequest && state.keys) {
        const index = (state.indexes.get(state.scrollRequest.key) ?? -1);
        if (index >= 0) {
            const rowTop = top + prefix(state, index);
            const rowBottom = top + prefix(state, index + 1);
            target = rowTop < target ? rowTop : rowBottom > target + state.scroller.clientHeight ? rowBottom - state.scroller.clientHeight : target;
        } else state.scrollRequest = null;
    }
    if (state.keys && state.receiver) {
        const first = indexAt(state, Math.max(0, target - top));
        const last = indexAt(state, Math.max(0, target - top + state.scroller.clientHeight));
        let start = Math.max(0, first - state.overscan);
        let end = Math.min(state.keys.length, last + state.overscan + 1);
        // Keep focused controls mounted while the user edits or drags an item.
        const focused = state.pinFocus && !state.scrollRequest && element.contains(globalThis.document?.activeElement) ? globalThis.document.activeElement.closest(state.rowSelector) : null;
        const focusIndex = focused ? (state.indexes.get(focused.getAttribute(state.keyAttribute)) ?? -1) : -1;
        const pinned = state.pinFocus && !state.scrollRequest && focusIndex >= 0 && (focusIndex < start || focusIndex >= end) ? focusIndex : -1;
        if (state.dragging && state.range) {
            start = Math.min(start, state.range[0]);
            end = Math.min(state.keys.length, Math.max(end, state.range[1]));
        }
        state.range ??= [0, 0];
        state.range[0] = start;
        state.range[1] = end;
        if (!state.pending) {
            const count = end - start;
            const topSpacer = prefix(state, start);
            const endOffset = prefix(state, end);
            const bottomSpacer = total - endOffset;
            const before = pinned < 0 ? 0 : pinned < start ? prefix(state, pinned) : prefix(state, pinned) - endOffset;
            const after = pinned < 0 ? 0 : (pinned < start ? topSpacer : total) - prefix(state, pinned + 1);
            const args = state.signature;
            if (args?.length !== (state.pinFocus ? 8 : 5) || args[0] !== start || args[1] !== count ||
                args[2] !== topSpacer || args[3] !== bottomSpacer || args[4] !== !state.follow ||
                (state.pinFocus && (args[5] !== pinned || args[6] !== before || args[7] !== after))) {
                state.signature = state.pinFocus
                    ? [start, count, topSpacer, bottomSpacer, !state.follow, pinned, before, after]
                    : [start, count, topSpacer, bottomSpacer, !state.follow];
                state.pending = true;
                state.receiver.invokeMethodAsync(state.pinFocus ? 'SetVirtualWindow' : 'SetWindow', ...state.signature).catch(() => {}).finally(() => {
                    state.pending = false;
                    state.invalidateRows();
                });
            }
        }
    } else if (state.receiver && state.paused !== !state.follow) {
        state.paused = !state.follow;
        state.receiver.invokeMethodAsync('SetWindow', 0, 0, 0, 0, state.paused).catch(() => {});
    }
    if (state.scroller.scrollTop !== target) state.scroller.scrollTop = target;
    state.expectedTop = state.scroller.scrollTop;
    if (position && !state.pending) {
        state.scroller.removeAttribute("data-pending-scroll");
        state.scroller.removeAttribute("data-autoscrolling");
    }
    if (state.scrollRequest && requestedRow) {
        const selector = state.scrollRequest.focusSelector;
        if (selector) (requestedRow.matches(selector) ? requestedRow : requestedRow.querySelector(selector))?.focus({ preventScroll: true });
        state.scrollRequest = null;
        rememberAnchor(element, state);
    }
}

function createState(element, options = {}) {
    let scroller = element;
    if (options.parentScroll) {
        scroller = element.parentElement;
        while (scroller?.parentElement && !/(auto|scroll)/.test(getComputedStyle(scroller).overflowY)) scroller = scroller.parentElement;
    }
    const state = { scroller, parentScroll: !!options.parentScroll, estimate: options.estimate ?? estimatedHeight, overscan: options.overscan ?? overscan,
        rowSelector: options.rowSelector ?? '[data-console-key]', keyAttribute: options.keyAttribute ?? 'data-console-key',
        spacerSelector: options.spacerSelector ?? '[data-console-spacer="top"]', keys: null, heights: new Map(), rows: new Set(), follow: true, autoScroll: true, frame: 0, pending: false, destroyed: false };
    rebuildHeights(state);
    state.invalidateRows = () => {
        state.rowsDirty = true;
        schedule(element, state);
    };
    state.rowsDirty = true;
    state.resize = new ResizeObserver(state.invalidateRows);
    state.resize.observe(state.scroller);
    state.observer = new MutationObserver(mutations => {
        if (mutations.some(m => !(m.target.nodeType === Node.ELEMENT_NODE ? m.target : m.target.parentElement)?.closest('[data-slot="console-actions"]')))
            state.invalidateRows();
    });
    state.observer.observe(element, { childList: true, subtree: true, characterData: true });
    state.scroll = () => {
        if (state.scroller.scrollTop === state.expectedTop) return;
        const upward = state.scroller.scrollTop < (state.expectedTop ?? state.scroller.scrollTop);
        state.expectedTop = state.scroller.scrollTop;
        // Even a small upward movement means the user wants to read history.
        state.follow = !upward && state.scroller.scrollHeight - state.scroller.clientHeight - state.scroller.scrollTop <= 32;
        rememberAnchor(element, state);
        schedule(element, state);
        if (!upward && state.scroller.scrollHeight - state.scroller.clientHeight - state.scroller.scrollTop <= 100 && state.hasAfter && !state.loadingAfter && state.receiver) {
            state.loadingAfter = true;
            state.receiver.invokeMethodAsync('RequestAfter').catch(() => {}).finally(() => { state.loadingAfter = false; });
        }
        if (upward && state.scroller.scrollTop <= 100 && state.hasOlder && !state.loading && state.receiver) {
            state.loading = true;
            state.receiver.invokeMethodAsync('RequestOlder').catch(() => {}).finally(() => { state.loading = false; });
        }
    };
    state.scroller.addEventListener('scroll', state.scroll, { passive: true });
    // Browser anchoring competes with the measured key-based anchor during prepends.
    state.previousOverflowAnchor = state.scroller.style.overflowAnchor;
    state.scroller.style.overflowAnchor = 'none';
    viewportStates.set(element, state);
    return state;
}

export function updateViewport(element, receiver, keys, autoScroll, hasOlderItems, options = {}) {
    let state = viewportStates.get(element);
    if (state && state.parentScroll !== !!options.parentScroll) { destroyAutoScroll(element); state = null; }
    state ??= createState(element, options);
    if (state.keys !== null && keys === null) state.signature = null;
    // The caller can supply a fresh array (or mutate one) when just the paging options change.
    const count = keys?.length ?? 0;
    const previousCount = state.indexes.size;
    let unchangedPrefix = 0;
    if (count >= previousCount) {
        while (unchangedPrefix < previousCount && state.indexes.get(keys[unchangedPrefix]) === unchangedPrefix)
            unchangedPrefix++;
    }
    state.keys = keys;
    if (previousCount > 0 && unchangedPrefix === previousCount && count > previousCount) {
        appendHeights(state, previousCount);
    } else if (unchangedPrefix !== count || count !== previousCount) {
        // VirtualItems follows its previous first key during a reorder. Resend the
        // measured window if that key moved, even when the pixel offsets did not.
        if (options.pinFocus && state.signature && state.indexes.get(keys?.[state.signature[0]]) !== state.signature[0])
            state.signature = null;
        rebuildHeights(state);
        for (const key of state.heights.keys()) if (!state.indexes.has(key)) state.heights.delete(key);
    }
    state.receiver = receiver;
    state.autoScroll = autoScroll;
    state.hasOlder = hasOlderItems;
    if (!options.hasAfter) state.afterCursor = undefined;
    state.hasAfter = options.hasAfter;
    state.disabledKeys = options.disabledKeys?.length ? new Set(options.disabledKeys) : null;
    state.pinFocus = !!options.pinFocus;
    state.invalidateRows();
}

export function jumpToLatest(element) {
    const state = viewportStates.get(element);
    if (!state) return;
    if (state.parentScroll && state.scroller.dataset?.threadPosition) state.scroller.setAttribute("data-autoscrolling", "");
    state.follow = true;
    state.autoScrollOnce = true;
    state.anchor = null;
    schedule(element, state);
}

export function initializeAutoScroll(element) {
    destroyAutoScroll(element);
    schedule(element, createState(element));
}

export function destroyAutoScroll(element) {
    const state = viewportStates.get(element);
    if (!state) return;
    state.destroyed = true;
    state.observer.disconnect();
    state.resize.disconnect();
    state.scroller.removeEventListener('scroll', state.scroll);
    state.scroller.style.overflowAnchor = state.previousOverflowAnchor;
    if (state.frame) window.cancelAnimationFrame(state.frame);
    viewportStates.delete(element);
}

export function scrollToIndex(element, index, focusSelector = null) {
    const state = viewportStates.get(element);
    if (!state || !state.keys || index < 0 || index >= state.keys.length) return;
    state.follow = false;
    state.anchor = null;
    state.scrollRequest = { key: state.keys[index], focusSelector };
    schedule(element, state);
}

export function getViewport(element) { return viewportStates.get(element); }
export function setDragging(element, dragging) {
    const state = viewportStates.get(element);
    if (state) { state.dragging = dragging; schedule(element, state); }
}

export function updateItems(element, receiver, keys, follow, before, after, parentScroll, disabledKeys = []) {
    updateViewport(element, receiver, keys, follow, before, { parentScroll, hasAfter: after, disabledKeys, pinFocus: true,
        rowSelector: '[data-virtual-key]', keyAttribute: 'data-virtual-key', spacerSelector: '[data-virtual-spacer="top"]' });
}
