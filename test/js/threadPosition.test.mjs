import test from 'node:test';
import assert from 'node:assert/strict';
import { updateItems, jumpToLatest, destroyAutoScroll } from '../../src/Soenneker.Quark.Suite/wwwroot/js/virtualviewport.js';
import { submitOtp } from '../../src/Soenneker.Quark.Suite/wwwroot/js/inputinterop.js';

test('virtual thread opens at an unmounted key and keeps its position after prepends', () => {
    const frames = [];
    globalThis.window = { requestAnimationFrame(callback) { return frames.push(callback); } };
    globalThis.ResizeObserver = globalThis.MutationObserver = class {
        observe() {}
        disconnect() {}
    };
    const attrs = new Set(['data-pending-scroll']);
    const scroller = {
        dataset: { threadPosition: 'last-anchor', lastAnchorKey: '50' },
        style: {}, clientHeight: 120, scrollTop: 0,
        setAttribute: name => attrs.add(name), removeAttribute: name => attrs.delete(name),
        addEventListener() {}, removeEventListener() {}
    };
    const element = { parentElement: scroller, querySelectorAll: () => [], querySelector: () => null };
    const keys = Array.from({ length: 100 }, (_, index) => String(index));
    const update = () => {
        updateItems(element, null, keys, false, false, false, true);
        frames.shift()();
    };
    update();
    assert.equal(scroller.scrollTop, 50 * 24);
    assert.equal(attrs.size, 0);
    keys.unshift('older');
    update();
    assert.equal(scroller.scrollTop, 51 * 24);
    jumpToLatest(element);
    assert.ok(attrs.has('data-autoscrolling'));
    frames.shift()();
    assert.equal(scroller.scrollTop, keys.length * 24 - 120);
    assert.equal(attrs.size, 0);
    destroyAutoScroll(element);
});

test('OTP only submits the current sanitized code via native form validation', () => {
    const submissions = [];
    const input = { value: '12-34', form: { requestSubmit() { submissions.push(input.value); } } };
    submitOtp(input, '12-34', '1234');
    input.value = '5678';
    submitOtp(input, '12-34', '1234');
    assert.deepEqual(submissions, ['1234']);
    assert.equal(input.value, '5678');
});
