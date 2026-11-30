import test from 'node:test';
import assert from 'node:assert/strict';
import { updateRows } from '../../src/Soenneker.Quark.Suite/wwwroot/js/comparisonchartinterop.js';

test('a chart shares one observer and releases removed rows after Blazor detaches them', t => {
    const observers = [];
    const saved = globalThis.IntersectionObserver;
    globalThis.IntersectionObserver = class {
        targets = new Set();
        constructor(callback) { this.deliver = callback; observers.push(this); }
        observe(row) { this.targets.add(row); }
        unobserve(row) { this.targets.delete(row); }
        disconnect() { this.targets.clear(); }
        takeRecords() { return []; }
    };
    t.after(() => { globalThis.IntersectionObserver = saved; });
    const rows = Object.fromEntries(Array.from({ length: 100 }, (_, i) => [i, {
        state: null, setAttribute(_, state) { this.state = state; },
        getAttribute() { return this.state; }, removeAttribute() { this.state = null; }
    }]));
    updateRows('chart', rows, null);
    assert.equal(observers.length, 1);
    const [observer] = observers;
    assert.equal(observer.targets.size, 100);
    observer.deliver([{ target: rows[0], isIntersecting: true }]);
    assert.equal(rows[0].state, 'visible');
    assert.equal(observer.targets.size, 99);
    updateRows('chart', null, Object.fromEntries(Object.keys(rows).map(id => [id, null])));
    assert.equal(rows[0].state, null);
    assert.equal(observer.targets.size, 0);
    updateRows('chart', { fresh: rows[0] }, null);
    observer.deliver([{ target: rows[0], isIntersecting: true }]);
    assert.equal(rows[0].state, 'hidden');
    updateRows('chart', null, { fresh: null });
});
