import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import test from 'node:test';
import { runInNewContext } from 'node:vm';

const source = readFileSync(new URL('../../src/Soenneker.Quark.Suite/wwwroot/js/virtualviewport.js', import.meta.url), 'utf8').replaceAll('export function ', 'function ');

function fixture(count = 10000) {
    const frames = new Map();
    let frameId = 0;
    let rows = [];
    let rowQueries = 0;
    let windowArgs;
    let olderCalls = 0;
    let afterCalls = 0;
    let disposed = 0;
    const listeners = new Map();
    const element = {
        scrollTop: 0, clientTop: 0, clientHeight: 480, scrollHeight: count * 24,
        style: { overflowAnchor: 'auto' },
        getBoundingClientRect: () => ({ top: 0 }), contains: node => !!node && node.parentElement === element,
        querySelector: () => ({ getBoundingClientRect: () => ({ top: -element.scrollTop }) }),
        querySelectorAll: () => { rowQueries++; return rows; },
        addEventListener: (name, handler) => listeners.set(name, handler),
        removeEventListener: name => listeners.delete(name)
    };
    let scrollTop = 0;
    Object.defineProperty(element, 'scrollTop', {
        get: () => scrollTop,
        set: value => { scrollTop = Math.max(0, Math.min(value, element.scrollHeight - element.clientHeight)); }
    });
    let keys = Array.from({ length: count }, (_, i) => String(i));
    const receiver = { invokeMethodAsync: async (name, ...args) => {
        if (name === 'RequestOlder') { olderCalls++; return; }
        if (name === 'RequestAfter') { afterCalls++; return; }
        windowArgs = args;
        const visible = keys.slice(args[0], args[0] + args[1]);
        if (args[5] >= 0) visible.push(keys[args[5]]);
        rows = visible.map(key => {
            const row = { dataset: { consoleKey: key }, getAttribute: () => key, parentElement: element,
                getBoundingClientRect: () => ({ height: 24 }), matches: () => true,
                closest: () => row, focus: () => { context.document.activeElement = row; } };
            return row;
        });
    }};
    let resize, mutate;
    const context = {
        window: { requestAnimationFrame: callback => { frames.set(++frameId, callback); return frameId; }, cancelAnimationFrame: id => frames.delete(id) },
        ResizeObserver: class { constructor(callback) { resize = callback; } observe() {} unobserve() {} disconnect() { disposed++; } },
        MutationObserver: class { constructor(callback) { mutate = callback; } observe() {} disconnect() { disposed++; } },
        document: { activeElement: null },
        Node: { ELEMENT_NODE: 1 }
    };
    runInNewContext(source + '\nthis.api = {updateViewport, updateItems, setDragging, scrollToIndex, jumpToLatest, destroyAutoScroll};', context);
    const update = (next = keys, follow = true) => { keys = next; context.api.updateViewport(element, receiver, keys, follow, true); };
    async function flush() {
        for (let i = 0; frames.size && i < 30; i++) {
            const callbacks = [...frames.values()]; frames.clear();
            for (const callback of callbacks) callback();
            await Promise.resolve(); await Promise.resolve(); await Promise.resolve();
        }
        assert.equal(frames.size, 0, 'viewport should settle without a render loop');
    }
    return { element, update, flush, get rowQueries() { return rowQueries; },
        mutate() { mutate([{ target: { nodeType: 1, closest: () => null } }]); }, get args() { return windowArgs; }, get keys() { return keys; },
        plain() { context.api.updateViewport(element, receiver, null, true, false); },
        get olderCalls() { return olderCalls; }, get afterCalls() { return afterCalls; },
        generic(next = keys, after = false) { keys = next; context.api.updateItems(element, receiver, keys, false, true, after, false); },
        drag() { context.api.setDragging(element, true); },
        focusFirst() { rows[0].focus(); },
        reveal(index) { context.api.scrollToIndex(element, index, '[data-virtual-key]'); },
        get focusedKey() { return context.document.activeElement?.dataset.consoleKey; }, get disposed() { return disposed; },
        scroll(top) { element.scrollTop = top; listeners.get('scroll')(); },
        expand() { rows[0].getBoundingClientRect = () => ({ height: 240 }); resize(); },
        latest() { context.api.jumpToLatest(element); }, destroy() { context.api.destroyAutoScroll(element); }, listeners };
}

test('reordering the first key resends an otherwise identical window', async () => {
    const f = fixture(); f.generic(); await f.flush();
    const previous = f.args;
    f.generic([...f.keys]); await f.flush();
    assert.equal(f.args, previous);
    f.generic([...f.keys].reverse()); await f.flush();
    assert.notEqual(f.args, previous);
    assert.deepEqual(f.args, previous);
});

test('a drag range stays within the height index when the list shrinks', async () => {
    const f = fixture(); f.generic(); await f.flush();
    f.drag(); f.generic(['0', '1']); await f.flush();
    assert.equal(f.args[1], 2);
    assert.equal(f.args[3], 0);
});

test('large consoles render a bounded window and follow appended output', async () => {
    const f = fixture(); f.update(); await f.flush();
    assert.ok(f.args[1] < 50);
    assert.equal(f.args[0] + f.args[1], 10000);
    f.update([...f.keys, '10000']); await f.flush();
    assert.equal(f.args[0] + f.args[1], 10001);
    assert.equal(f.args[4], false);
});

test('reading history pauses following, survives prepends and resumes explicitly', async () => {
    const f = fixture(); f.update(); await f.flush();
    f.scroll(2400); await f.flush();
    const position = f.element.scrollTop;
    f.update([...f.keys, '10000']); await f.flush();
    assert.equal(f.element.scrollTop, position);
    assert.equal(f.args[4], true);
    f.update(['older-1', 'older-2', ...f.keys]); await f.flush();
    assert.equal(f.element.scrollTop, position + 48);
    f.latest(); await f.flush();
    assert.equal(f.args[0] + f.args[1], f.keys.length);
    assert.equal(f.args[4], false);
});

test('plain consoles preserve an upward scroll through updates and resume on jump to latest', async () => {
    const f = fixture(); f.plain(); await f.flush();
    const position = f.element.scrollTop - 8;
    f.scroll(position); await f.flush();
    assert.equal(f.args[4], true);
    assert.equal(f.element.scrollTop, position);
    f.element.scrollHeight += 24;
    f.plain(); await f.flush();
    assert.equal(f.element.scrollTop, position);
    assert.equal(f.args[4], true);
    f.latest(); await f.flush();
    assert.equal(f.element.scrollTop, f.element.scrollHeight - f.element.clientHeight);
    assert.equal(f.args[4], false);
});

for (const distance of [0.5, 8, 32]) {
    test(`scrolling up ${distance}px pauses following until scrolling back down`, async () => {
        const f = fixture(); f.update(); await f.flush();
        const bottom = f.element.scrollTop;
        f.scroll(bottom - distance); await f.flush();
        assert.equal(f.element.scrollTop, bottom - distance);
        assert.equal(f.args[4], true);
        f.update(); await f.flush();
        assert.equal(f.element.scrollTop, bottom - distance);
        f.scroll(bottom); await f.flush();
        assert.equal(f.element.scrollTop, bottom);
        assert.equal(f.args[4], false);
    });
}

test('expanding an overscan row preserves the visible anchor and paging is upward only', async () => {
    const f = fixture(); f.update(); await f.flush();
    f.scroll(2400); await f.flush();
    f.expand(); await f.flush();
    assert.equal(f.element.scrollTop, 2400 + 216);
    f.scroll(50); await f.flush();
    assert.equal(f.olderCalls, 1);
    f.scroll(70); await f.flush();
    assert.equal(f.olderCalls, 1);
});

test('disabled following starts at the beginning and disposal releases observers', async () => {
    const f = fixture(); f.update(f.keys, false); await f.flush();
    assert.equal(f.args[0], 0);
    assert.equal(f.element.scrollTop, 0);
    f.destroy(); await f.flush();
    assert.equal(f.disposed, 2);
    assert.equal(f.listeners.size, 0);
    assert.equal(f.element.style.overflowAnchor, 'auto');
});

test('a focused row is pinned separately without rendering the intervening thousands of rows', async () => {
    const f = fixture(); f.generic(); await f.flush();
    f.focusFirst();
    f.scroll(180000); await f.flush();
    assert.ok(f.args[1] < 50);
    assert.equal(f.args[5], 0);
    assert.equal(f.focusedKey, '0');
});

test('keyboard navigation reveals and focuses an initially unmounted item', async () => {
    const f = fixture(); f.generic(); await f.flush();
    f.reveal(9999); await f.flush();
    assert.equal(f.focusedKey, '9999');
    assert.ok(f.args[1] < 50);
});

test('short pages load more once and do not loop if the provider makes no progress', async () => {
    const f = fixture(5); f.generic(f.keys, true); await f.flush();
    assert.equal(f.afterCalls, 1);
    f.generic(f.keys, true); await f.flush();
    assert.equal(f.afterCalls, 1);
    f.generic([...f.keys, '5'], true); await f.flush();
    assert.equal(f.afterCalls, 2);
    f.generic(f.keys, false); await f.flush();
    f.generic(f.keys, true); await f.flush();
    assert.equal(f.afterCalls, 3);
});

test('scrolls within one virtual window skip row measurements until invalidated', async () => {
    const f = fixture();
    f.generic(); await f.flush();
    f.scroll(2401); await f.flush();
    const measured = f.rowQueries;
    const window = f.args;
    for (let top = 2402; top < 2424; top++) {
        f.scroll(top);
        await f.flush();
    }
    assert.equal(f.args, window);
    assert.equal(f.rowQueries, measured);
    f.mutate(); await f.flush();
    assert.ok(f.rowQueries > measured);
    const afterMutation = f.rowQueries;
    f.expand(); await f.flush();
    assert.ok(f.rowQueries > afterMutation);
    f.destroy();
});
