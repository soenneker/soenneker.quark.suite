import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';

const source = await readFile(new URL('../../src/Soenneker.Quark.Suite/wwwroot/js/nodeeditorinterop.js', import.meta.url), 'utf8');
const editor = await import('data:text/javascript;base64,' + Buffer.from(source +
  '\nexport { handleKeyDown, handlePointerDown, handleContextMenu, closeContextMenu, schedulePointerMove, handlePointerUp, cancelActiveInteraction, renderEditorFrame, scheduleEdgeUpdate, editors };').toString('base64'));

function fixture(t, kind = 'node') {
  const frames = new Map(), timers = new Map(), calls = [], operations = [];
  let next = 1;
  globalThis.requestAnimationFrame = callback => { const id = next++; frames.set(id, callback); return id; };
  globalThis.cancelAnimationFrame = id => frames.delete(id);
  globalThis.setTimeout = callback => { const id = next++; timers.set(id, callback); return id; };
  globalThis.clearTimeout = id => timers.delete(id);
  const classList = { add() {}, remove() {}, toggle() {} };
  const node = { dataset: { nodeId: 'a', nodeX: '20', nodeY: '30', selectable: 'true', disabled: 'false' },
    style: new Proxy({}, { set(target, key, value) { operations.push(`node:${key}`); target[key] = value; return true; } }),
    setAttribute() {}, getBoundingClientRect() { operations.push('node:read'); return { left: 20, top: 30, right: 40, bottom: 50 }; }
  };
  const state = { root: { id: 'test-editor', dataset: {}, classList,
      style: { setProperty() {} }, getBoundingClientRect() { operations.push('root:read'); return { left: 0, top: 0 }; },
      querySelectorAll() { return []; } },
    viewport: { style: {} }, background: null, edgeLayer: {}, edgeElements: [], addHandleElements: [],
    portCenters: new Map(), geometryFrame: 0,
    selectionRectangle: { classList, style: {} }, nodeElements: [node], selectedNodeIds: new Set(['a']), selectedNodeId: 'a', selectedEdgeId: null,
    panX: 0, panY: 0, zoom: 1, options: { snapToGrid: false }, edgeFrame: 0, edgesDirty: false, renderingFrame: false,
    hasPendingPointerMove: false, pendingPointerMove: { type: 'pointermove', clientX: 0, clientY: 0, pointerId: 0 },
    viewportTimer: 0, destroyed: false, cleanup: [], validationSequence: 0,
    dotNetRef: { invokeMethodAsync(...args) { calls.push(args); return Promise.resolve(); } },
    interaction: { kind, pointerId: 1, startClientX: 0, startClientY: 0, startX: 20, startY: 30,
      startPanX: 0, startPanY: 0, moved: false, nodes: [{ node, startX: 20, startY: 30 }], node,
      rootRect: { left: 0, top: 0, width: 1000, height: 1000 }, baseSelection: new Set(['a']), mode: 'replace' }
  };
  state.renderFrame = () => editor.renderEditorFrame(state);
  editor.editors.set(state.root.id, state);
  t.after(() => editor.destroy(state.root.id));
  return { state, node, operations, calls, frames, timers,
    move(x, y = x, pointerId = 1) { editor.schedulePointerMove(state, { clientX: x, clientY: y, pointerId }); },
    end(type = 'pointerup', pointerId = 1) { editor.handlePointerUp(state, { type, pointerId, clientX: 999, clientY: 999 }); },
    flush() { const callbacks = [...frames.values()]; frames.clear(); callbacks.forEach(callback => callback()); }
  };
}

test('100 node moves share a frame with edge geometry and preserve the owning pointer', t => {
  const env = fixture(t);
  for (let i = 1; i <= 100; i++) env.move(i);
  env.move(900, 900, 2);
  assert.equal(env.frames.size, 1);
  assert.deepEqual(env.operations, []);
  env.flush();
  assert.equal(env.node.dataset.nodeX, '120');
  assert.equal(env.node.dataset.nodeY, '130');
  assert.deepEqual(env.operations, ['node:transform', 'root:read']);
  assert.equal(env.frames.size, 0);
});

test('release flushes the last movement before notifying managed code', t => {
  const env = fixture(t);
  env.move(50, 60);
  env.end();
  assert.deepEqual(env.calls, [['InvokeNodesMoved', [{ nodeId: 'a', x: 70, y: 90, previousX: 20, previousY: 30 }]]]);
  assert.equal(env.state.interaction, null);
  env.flush();
  assert.equal(env.operations.filter(op => op === 'node:transform').length, 1);
});

test('a gesture that crosses the threshold then returns is not mistaken for a click', t => {
  const env = fixture(t);
  env.move(30);
  env.move(0);
  env.end();
  assert.equal(env.calls[0][0], 'InvokeNodesMoved');
  assert.equal(env.calls[0][1][0].x, 20);
});

test('sub-threshold movements do not schedule work or commit a drag', t => {
  const env = fixture(t);
  env.move(1, 1);
  env.end();
  assert.equal(env.frames.size, 0);
  assert.equal(env.calls.length, 0);
});

for (const cancel of ['pointercancel', 'blur', 'destroy']) {
  test(`${cancel} discards pending movement`, t => {
    const env = fixture(t);
    env.move(40);
    if (cancel === 'pointercancel') env.end(cancel);
    if (cancel === 'blur') editor.cancelActiveInteraction(env.state);
    if (cancel === 'destroy') editor.destroy(env.state.root.id);
    env.flush();
    assert.equal(env.node.dataset.nodeX, '20');
    assert.equal(env.calls.length, 0);
  });
}

test('foreign pointer release cannot consume the pending owner movement', t => {
  const env = fixture(t);
  env.move(40);
  env.end('pointerup', 2);
  assert.equal(env.calls.length, 0);
  assert.equal(env.state.hasPendingPointerMove, true);
  env.end();
  assert.equal(env.calls[0][1][0].x, 60);
});

test('pan and already queued geometry share a frame', t => {
  const env = fixture(t, 'pan');
  editor.scheduleEdgeUpdate(env.state);
  for (let i = 0; i <= 100; i++) env.move(i);
  env.flush();
  assert.equal(env.state.panX, 100);
  assert.equal(env.state.viewport.style.transform, 'translate3d(100px, 100px, 0) scale(1)');
  assert.equal(env.timers.size, 1);
  assert.deepEqual(env.operations, ['root:read']);
  assert.equal(env.frames.size, 0);
});

test('marquee scans nodes once per frame and commits final selection', t => {
  const env = fixture(t, 'marquee');
  for (let i = 1; i <= 100; i++) env.move(i);
  env.flush();
  assert.equal(env.operations.filter(op => op === 'node:read').length, 1);
  env.end();
  assert.deepEqual(env.calls, [['InvokeNodeSelectionChanged', ['a']]]);
});

test('connection preview batches without rebuilding unrelated edge geometry', t => {
  const env = fixture(t);
  env.state.interaction = null;
  env.state.connection = { pointerId: 1, startX: 0, startY: 0, sourcePlacement: 'bottom' };
  env.state.preview = { setAttribute(name, value) { env.operations.push(`preview:${name}`); this[name] = value; }, classList: { add() {} } };
  for (let i = 1; i <= 100; i++) env.move(i);
  env.flush();
  assert.deepEqual(env.operations, ['root:read', 'preview:d']);
  assert.equal(env.state.connection.currentX, 100);
});

test('zoom applies pending node movement at the preceding scale', t => {
  const env = fixture(t);
  Object.assign(env.state.options, { minZoom: 0.1, maxZoom: 4 });
  Object.assign(env.state.root, { clientWidth: 1000, clientHeight: 1000 });
  env.move(100);
  editor.zoomBy(env.state.root.id, 1);
  assert.equal(env.node.dataset.nodeX, '120');
  assert.equal(env.state.zoom, 2);
  env.flush();
  assert.equal(env.node.dataset.nodeX, '120');
});

test('reset view does not get overwritten by an earlier queued pan', t => {
  const env = fixture(t, 'pan');
  Object.assign(env.state.options, { minZoom: 0.1, maxZoom: 4, initialZoom: 1, initialX: 5, initialY: 10 });
  env.move(100);
  editor.resetView(env.state.root.id);
  env.flush();
  assert.equal(env.state.panX, 5);
  assert.equal(env.state.panY, 10);
});

test('shared ports are measured once per frame and reuse coordinates without retaining stale geometry', t => {
  const env = fixture(t);
  let x = 10, reads = 0;
  const port = { dataset: { placement: 'bottom' }, getBoundingClientRect() {
    reads++; return { left: x, top: 20, width: 4, height: 4 };
  } };
  let pathWrites = 0;
  const path = { setAttribute() { pathWrites++; } };
  let queries = 0;
  const edge = { dataset: { sourceNode: 'a', sourcePort: 'out', targetNode: 'a', targetPort: 'out' }, style: {},
    querySelector(selector) { queries++; return selector === '[data-edge-path]' || selector === '[data-edge-hit]' ? path : null; }
  };
  env.state.ports = new Map([['a\u0000out', port]]);
  env.state.edgeElements = [edge, edge];
  editor.scheduleEdgeUpdate(env.state);
  env.flush();
  const center = env.state.portCenters.get(port);
  assert.equal(center.x, 12);
  assert.equal(reads, 1);
  const initialQueries = queries;
  const initialWrites = pathWrites;
  editor.scheduleEdgeUpdate(env.state);
  env.flush();
  assert.equal(pathWrites, initialWrites);
  x = 40;
  editor.scheduleEdgeUpdate(env.state);
  env.flush();
  assert.equal(env.state.portCenters.get(port), center);
  assert.equal(center.x, 42);
  assert.equal(reads, 3);
  assert.ok(pathWrites > initialWrites);
  assert.equal(queries, initialQueries);
});

for (const [modifiers, expected] of [[{}, 'pan'], [{ shiftKey: true }, 'marquee'], [{ ctrlKey: true }, 'marquee'], [{ button: 1 }, 'pan']]) {
  test(`empty-space gesture ${JSON.stringify(modifiers)} starts ${expected}`, t => {
    const { state } = fixture(t);
    state.interaction = null;
    state.root.focus = () => {};
    state.options.panEnabled = state.options.marqueeSelectionEnabled = true;
    editor.handlePointerDown(state, { button: 0, pointerId: 1, clientX: 10, clientY: 20,
      target: { closest() { return null; } }, preventDefault() {}, ...modifiers });
    assert.equal(state.interaction.kind, expected);
  });
}

test('node context menu deletes the selection and pastes at the clicked graph position', async t => {
  const { state, node, calls } = fixture(t);
  state.interaction = null;
  state.options.deleteKeyEnabled = state.options.commandShortcutsEnabled = true;
  state.selectedNodeIds.add('b');
  let removed = false;
  const previousDocument = globalThis.document, previousWindow = globalThis.window;
  t.after(() => { globalThis.document = previousDocument; globalThis.window = previousWindow; });
  globalThis.document = { createElement() {
    return { dataset: {}, style: {}, children: [], listeners: {}, setAttribute() {},
      addEventListener(name, handler) { this.listeners[name] = handler; },
      append(child) { this.children.push(child); },
      get firstElementChild() { return this.children[0]; },
      getBoundingClientRect() { return { width: 160, height: 70 }; },
      focus() { document.activeElement = this; }, remove() { removed = true; } };
  } };
  globalThis.window = { innerWidth: 800, innerHeight: 600 };
  state.root.append = () => {};
  state.root.focus = () => {};
  editor.handleContextMenu(state, { target: { closest(selector) { return selector.includes("node-editor-node") ? node : null; } },
    clientX: 790, clientY: 590, preventDefault() {}, stopPropagation() {} });
  const menu = state.contextMenu;
  assert.deepEqual(menu.children.map(item => item.textContent), ['Copy', 'Duplicate', 'Delete']);
  assert.equal(menu.style.left, '640px');
  menu.children[2].listeners.click({ stopPropagation() {} });
  assert.deepEqual(calls.at(-1), ['InvokeDeleteRequested', { nodeIds: ['a', 'b'], nodeId: 'a', edgeId: null }]);
  assert.equal(removed, true);
  assert.equal(state.contextMenu, null);

  const openMenu = (targetNode, x, y) => editor.handleContextMenu(state, {
    target: { closest: selector => selector.includes("node-editor-node") ? targetNode : null },
    clientX: x, clientY: y, preventDefault() {}, stopPropagation() {}
  });
  openMenu(node, 100, 120);
  state.contextMenu.children[0].listeners.click({ stopPropagation() {} });
  state.panX = 10;
  state.panY = 20;
  state.zoom = 2;
  openMenu(null, 110, 140);
  assert.deepEqual(state.contextMenu.children.map(item => item.textContent), ['Paste', 'Fit view']);
  state.contextMenu.children[0].listeners.click({ stopPropagation() {} });
  assert.deepEqual(calls.at(-1), ['InvokeDuplicateAt', 'a', { x: 50, y: 60 }]);

  state.root.dataset.clipboardEnabled = 'true';
  openMenu(node, 100, 120);
  state.contextMenu.children[0].listeners.click({ stopPropagation() {} });
  assert.deepEqual(calls.at(-1), ['InvokeCopyRequested', ['a', 'b']]);
  openMenu(null, 110, 140);
  state.contextMenu.children[0].listeners.click({ stopPropagation() {} });
  await state.pendingCopy;
  assert.deepEqual(calls.at(-1), ['InvokePasteRequested', { x: 50, y: 60 }]);
});

test('layout storage preserves valid existing points, merges group moves and isolates keys', t => {
  const entries = new Map([['first', '{"kept":[3,4],"invalid":[1,null]}']]);
  Object.defineProperty(globalThis, 'localStorage', { configurable: true, value: {
    getItem: key => entries.get(key) ?? null,
    setItem: (key, value) => entries.set(key, value)
  } });
  t.after(() => { delete globalThis.localStorage; });
  editor.saveLayout('first', [{ nodeId: 'a', x: -1, y: 2 }, { nodeId: 'b', x: 5, y: 6 }]);
  assert.deepEqual(editor.loadLayout('first'), { kept: [3, 4], a: [-1, 2], b: [5, 6] });
  assert.deepEqual(editor.loadLayout('other'), {});
  entries.set('first', 'broken');
  assert.deepEqual(editor.loadLayout('first'), {});
  delete globalThis.localStorage;
  editor.saveLayout('first', [{ nodeId: 'a', x: 1, y: 2 }]);
  assert.deepEqual(editor.loadLayout('first'), {});
});

test('paste waits for a snapshot of the full selection and leaves text inputs alone', async t => {
  const { state } = fixture(t);
  state.root.dataset.clipboardEnabled = 'true';
  state.options.commandShortcutsEnabled = true;
  state.selectedNodeIds.add('b');
  const calls = [];
  let finishCopy;
  state.dotNetRef.invokeMethodAsync = (...args) => {
    calls.push(args);
    return args[0] === 'InvokeCopyRequested' ? new Promise(resolve => { finishCopy = resolve; }) : Promise.resolve();
  };
  const press = (key, editing = false) => editor.handleKeyDown(state, {
    key, ctrlKey: true, target: { closest: () => editing }, preventDefault() {}
  });
  press('c', true);
  press('v', true);
  assert.deepEqual(calls, []);
  press('c');
  state.selectedNodeIds.clear();
  press('v');
  assert.deepEqual(calls, [['InvokeCopyRequested', ['a', 'b']]]);
  finishCopy();
  await state.pendingCopy;
  assert.deepEqual(calls[1], ['InvokePasteRequested', null]);
});

for (const removeTarget of [false, true]) {
  test(`a drop on the port ring survives refresh only while its target exists (removed=${removeTarget})`, async t => {
    const { state, calls } = fixture(t);
    const source = { dataset: { nodeId: 'a', portId: 'out', portType: 'source' }, removeAttribute() {} };
    const target = { dataset: { nodeId: 'b', portId: 'in', portType: 'target', connectionTarget: 'true' },
      removeAttribute() {}, getBoundingClientRect: () => ({ left: 50, right: 62, top: 20, bottom: 32, width: 12, height: 12 }) };
    let renderedPorts = [source, target];
    state.root.querySelector = () => null;
    state.root.querySelectorAll = selector => selector === "[data-slot='node-editor-port']" ? renderedPorts : [];
    Object.assign(state, { ports: new Map(), edgeElementsById: new Map(), connectionCounts: new Map(), interaction: null });
    const refresh = () => editor.refresh(state.root.id, '{}', null, [], null);
    refresh();
    state.connection = { mode: 'create', pointerId: 1, sourceNodeId: 'a', sourcePortId: 'out' };
    const background = { closest: () => null };
    state.root.contains = element => element === background;
    const previousDocument = globalThis.document;
    globalThis.document = { elementFromPoint: () => background };
    t.after(() => { globalThis.document = previousDocument; });

    let accept;
    state.dotNetRef.invokeMethodAsync = method => {
      calls.push(method);
      if (method === 'InvokeConnectionValidationRequested') return new Promise(resolve => { accept = resolve; });
      return Promise.resolve();
    };
    editor.handlePointerUp(state, { type: 'pointerup', pointerId: 1, clientX: 66, clientY: 26 });
    assert.deepEqual(calls, ['InvokeConnectionValidationRequested']);
    if (removeTarget) renderedPorts = [source];
    refresh();
    assert.equal(state.root.dataset.connectionPending, 'true');
    accept({ allowed: true });
    await new Promise(resolve => setImmediate(resolve));
    assert.equal(state.root.dataset.connectionPending, 'false');
    assert.deepEqual(calls.slice(1), removeTarget ? [] : ['InvokeConnectionRequested']);
  });
}
