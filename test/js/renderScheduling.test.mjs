import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import * as thread from '../../src/Soenneker.Quark.Suite/wwwroot/js/threadinterop.js';

function environment() {
  const frames = new Map(), observers = [], calls = [], scrolls = [];
  let next = 1;
  globalThis.requestAnimationFrame = callback => { const id = next++; frames.set(id, callback); return id; };
  globalThis.cancelAnimationFrame = id => frames.delete(id);
  globalThis.MutationObserver = globalThis.ResizeObserver = class {
    constructor(callback) { this.callback = callback; observers.push(this); }
    observe() {}
    unobserve() {}
    disconnect() { this.disconnected = true; }
  };
  globalThis.window = { ResizeObserver };
  const element = {
    scrollHeight: 200, scrollTop: 100, clientHeight: 100,
    listeners: new Map(),
    addEventListener(name, callback) { this.listeners.set(name, callback); },
    removeEventListener(name) { this.listeners.delete(name); },
    scrollTo(options) { scrolls.push(options); this.scrollTop = this.scrollHeight - this.clientHeight; }
  };
  const receiver = { invokeMethodAsync(...args) { calls.push(args); return Promise.resolve(); } };
  return { frames, observers, calls, scrolls, element, receiver,
    flush() { const pending = [...frames.values()]; frames.clear(); pending.forEach(callback => callback()); }
  };
}

test('streaming mutations and resize callbacks share one frame', () => {
  const env = environment();
  thread.initialize(env.element, env.receiver, 'instant', 'auto');
  env.flush();
  for (let i = 0; i < 100; i++) {
    env.element.scrollHeight++;
    env.observers.forEach(observer => observer.callback([]));
  }
  assert.equal(env.frames.size, 1);
  env.flush();
  assert.equal(env.scrolls.length, 2);
  assert.equal(env.scrolls[1].top, 300);
  thread.dispose(env.element);
});

test('a user who scrolls away before the pending frame is not pulled back', () => {
  const env = environment();
  thread.initialize(env.element, env.receiver, 'instant');
  env.flush();
  env.observers[0].callback([]);
  env.element.scrollTop = 0;
  env.element.listeners.get('scroll')();
  env.flush();
  assert.equal(env.scrolls.length, 1);
  assert.deepEqual(env.calls.at(-1), ['SetIsAtBottom', false]);
  thread.dispose(env.element);
});

test('disposal cancels initial and streaming frames without stale interop', () => {
  const env = environment();
  thread.initialize(env.element, env.receiver);
  const stale = [...env.frames.values()][0];
  thread.dispose(env.element);
  assert.equal(env.frames.size, 0);
  stale();
  assert.equal(env.scrolls.length, 0);
  assert.equal(env.calls.length, 0);
  assert.ok(env.observers.every(observer => observer.disconnected));
});

test('thread settings can change without scrolling back to the bottom', () => {
  const env = environment();
  thread.initialize(env.element, env.receiver, 'instant', 'auto', true);
  env.flush();
  thread.initialize(env.element, env.receiver, 'instant', 'auto', false);
  env.element.scrollHeight += 100;
  env.observers[0].callback([]);
  env.flush();
  assert.equal(env.scrolls.length, 1);
  assert.equal(env.observers.length, 2);
  thread.dispose(env.element);
});

test('smooth scrolling keeps following during intermediate scroll events', () => {
  const env = environment();
  env.element.scrollTop = 0;
  env.element.scrollTo = options => env.scrolls.push(options);
  thread.initialize(env.element, env.receiver, 'smooth', 'smooth', true);
  env.flush();
  env.element.scrollTop = 20;
  env.element.listeners.get('scroll')();
  env.element.scrollHeight += 100;
  env.observers[0].callback([]);
  env.flush();
  assert.equal(env.scrolls.length, 2);
  thread.dispose(env.element);
});

test('streaming text skips child observation scans while direct child replacement remains observed', () => {
  const env = environment();
  let childReads = 0;
  const first = { parentElement: env.element }, second = { parentElement: env.element };
  let children = [first];
  Object.defineProperty(env.element, 'children', { get() { childReads++; return children; } });
  thread.initialize(env.element, env.receiver, 'instant');
  const mutation = env.observers[0], resize = env.observers[1], observed = [], unobserved = [];
  resize.observe = child => observed.push(child);
  resize.unobserve = child => unobserved.push(child);
  const initialReads = childReads;
  for (let i = 0; i < 100; i++) {
    mutation.callback([{ type: 'characterData', target: first }]);
    mutation.callback([{ type: 'childList', target: first }]);
  }
  assert.equal(childReads, initialReads);
  first.parentElement = null;
  children = [second];
  mutation.callback([{ type: 'childList', target: env.element }]);
  assert.equal(childReads, initialReads + 1);
  assert.deepEqual(observed, [second]);
  assert.deepEqual(unobserved, [first]);
  thread.dispose(env.element);
});

test('scroll notifications read each geometry value once', () => {
  const env = environment();
  thread.initialize(env.element, env.receiver, 'instant');
  env.flush();
  const reads = { scrollTop: 0, scrollHeight: 0, clientHeight: 0 };
  for (const name of Object.keys(reads)) {
    const value = env.element[name];
    Object.defineProperty(env.element, name, { get() { reads[name]++; return value; } });
  }
  env.element.listeners.get('scroll')();
  assert.deepEqual(reads, { scrollTop: 1, scrollHeight: 1, clientHeight: 1 });
  thread.dispose(env.element);
});

test('node edges measure every unique endpoint before writing paths', async () => {
  const source = await readFile(new URL('../../src/Soenneker.Quark.Suite/wwwroot/js/nodeeditorinterop.js', import.meta.url), 'utf8');
  // Expose the pure scheduling boundary in the test module without changing its public API.
  const { updateEdges } = await import('data:text/javascript;base64,' + Buffer.from(source + '\nexport { updateEdges };').toString('base64'));
  const operations = [];
  const ports = new Map();
  for (let i = 0; i < 3; i++) ports.set(`${i}\0p`, {
    dataset: { placement: 'right' },
    getBoundingClientRect() { operations.push(`read${i}`); return { left: i * 100, top: 0, width: 10, height: 10 }; }
  });
  const edge = (from, to) => ({
    dataset: { sourceNode: String(from), sourcePort: 'p', targetNode: String(to), targetPort: 'p' },
    style: {},
    querySelector(selector) {
      if (selector === '[data-edge-path]' || selector === '[data-edge-hit]')
        return { setAttribute() { operations.push('write'); } };
      return null;
    }
  });
  updateEdges({ edgeLayer: {}, root: { getBoundingClientRect: () => ({ left: 0, top: 0 }) },
    ports, portCenters: new Map(), geometryFrame: 0, panX: 0, panY: 0, zoom: 1,
    edgeElements: [edge(0, 1), edge(1, 2)], addHandleElements: [] });
  assert.deepEqual(operations.slice(0, 3), ['read0', 'read1', 'read2']);
  assert.equal(operations.filter(op => op.startsWith('read')).length, 3);
  assert.ok(operations.slice(3).every(op => op === 'write'));
});

test('node keyboard movement advances a grid cell and leaves descendant controls alone', async () => {
  const source = await readFile(new URL('../../src/Soenneker.Quark.Suite/wwwroot/js/nodeeditorinterop.js', import.meta.url), 'utf8');
  const { handleKeyDown } = await import('data:text/javascript;base64,' + Buffer.from(source + '\nexport { handleKeyDown };').toString('base64'));
  const calls = [];
  const node = { dataset: { nodeId: 'first', nodeX: '0', nodeY: '0', selectable: 'true' }, style: {},
    closest(selector) { return selector === "[data-slot='node-editor-node']" ? this : null; }
  };
  const state = { options: { draggableNodes: true, snapToGrid: true, gridSize: 16 }, selectedNodeIds: new Set(),
    edgeFrame: 1, dotNetRef: { invokeMethodAsync(...args) { calls.push(args); return Promise.resolve(); } } };
  let prevented = 0;
  handleKeyDown(state, { target: node, key: 'ArrowRight', preventDefault() { prevented++; } });
  assert.equal(node.dataset.nodeX, '16');
  assert.equal(calls.length, 1);
  assert.equal(prevented, 1);
  const button = { closest(selector) { return selector === "[data-slot='node-editor-node']" ? node : null; } };
  handleKeyDown(state, { target: button, key: 'ArrowLeft', preventDefault() { prevented++; } });
  assert.equal(node.dataset.nodeX, '16');
  assert.equal(calls.length, 1);
  assert.equal(prevented, 1);
  node.dataset.disabled = 'true';
  handleKeyDown(state, { target: node, key: 'ArrowLeft', preventDefault() { prevented++; } });
  assert.equal(calls.length, 1);
});

test('last anchor opens at the user turn, pauses following, and resumes on demand', () => {
  const env = environment();
  const el = env.element;
  el.dataset = { threadPosition: 'last-anchor' };
  el.clientTop = 0;
  el.scrollTop = 0;
  el.getBoundingClientRect = () => ({ top: 10 });
  el.querySelectorAll = () => [20, 70].map(top => ({
    getBoundingClientRect: () => ({ top }), closest: () => el
  }));
  const flags = new Set(['data-pending-scroll']);
  el.setAttribute = name => flags.add(name);
  el.removeAttribute = name => flags.delete(name);
  el.scrollTo = ({ top }) => { el.scrollTop = Math.min(top, el.scrollHeight - el.clientHeight); };
  thread.initialize(el, env.receiver);
  env.flush();
  assert.equal(el.scrollTop, 60);
  assert.equal(flags.size, 0);
  el.scrollHeight += 100;
  env.observers[0].callback([]);
  env.flush();
  assert.equal(el.scrollTop, 60);
  thread.scrollToBottom(el);
  assert.ok(flags.has('data-autoscrolling'));
  el.listeners.get('scroll')();
  assert.equal(flags.size, 0);
  el.scrollHeight += 100;
  env.observers[0].callback([]);
  env.flush();
  assert.equal(el.scrollTop, 300);
  thread.dispose(el);
});

test('start position keeps history visible while new content arrives', () => {
  const env = environment();
  env.element.dataset = { threadPosition: 'start' };
  thread.initialize(env.element, env.receiver);
  env.flush();
  env.observers[0].callback([]);
  env.flush();
  assert.equal(env.element.scrollTop, 0);
  thread.dispose(env.element);
});
