const editors = new Map();
const edgeParts = new WeakMap();
const addHandleParts = new WeakMap();

export function initialize(id, optionsJson, dotNetRef) {
    destroy(id);

    const root = document.getElementById(id);
    if (!root) {
        throw new Error(`Node editor '${id}' was not found.`);
    }

    const state = {
        root,
        viewport: root.querySelector("[data-slot='node-editor-viewport']"),
        background: root.querySelector("[data-slot='node-editor-background']"),
        edgeLayer: root.querySelector("[data-slot='node-editor-edge-layer']"),
        selectionRectangle: root.querySelector("[data-slot='node-editor-selection-rectangle']"),
        preview: root.querySelector("[data-connection-preview]"),
        dotNetRef,
        options: normalizeOptions(JSON.parse(optionsJson)),
        panX: 0,
        panY: 0,
        zoom: 1,
        selectedNodeId: null,
        selectedNodeIds: new Set(),
        selectedEdgeId: null,
        copiedNodeId: null,
        interaction: null,
        connection: null,
        resizeObserver: null,
        edgeFrame: 0,
        edgesDirty: false,
        renderingFrame: false,
        hasPendingPointerMove: false,
        pendingPointerMove: { clientX: 0, clientY: 0, pointerId: 0, type: "pointermove" },
        renderFrame: null,
        viewportTimer: 0,
        validationSequence: 0,
        destroyed: false,
        ports: new Map(),
        portCenters: new Map(),
        geometryFrame: 0,
        nodeElements: [],
        edgeElements: [],
        edgeElementsById: new Map(),
        connectionCounts: new Map(),
        addHandleElements: [],
        cleanup: []
    };

    state.panX = state.options.initialX;
    state.panY = state.options.initialY;
    state.zoom = clamp(state.options.initialZoom, state.options.minZoom, state.options.maxZoom);
    state.renderFrame = () => renderEditorFrame(state);

    const onPointerDown = event => handlePointerDown(state, event);
    const onPointerMove = event => schedulePointerMove(state, event);
    const onPointerUp = event => handlePointerUp(state, event);
    const onWheel = event => handleWheel(state, event);
    const onKeyDown = event => handleKeyDown(state, event);
    const onClick = event => handleClick(state, event);
    const onDoubleClick = event => handleDoubleClick(state, event);
    const onDragStart = event => handlePaletteDragStart(state, event);
    const onDragEnd = event => handlePaletteDragEnd(state, event);
    const onDragOver = event => handlePaletteDragOver(state, event);
    const onDrop = event => handlePaletteDrop(state, event);
    const onContextMenu = event => handleContextMenu(state, event);
    const onOutsidePointerDown = event => {
        if (!state.contextMenu?.contains(event.target)) closeContextMenu(state);
    };
    const onBlur = () => { closeContextMenu(state); cancelActiveInteraction(state); };
    root.addEventListener("contextmenu", onContextMenu);
    document.addEventListener("pointerdown", onOutsidePointerDown, true);
    state.cleanup.push(
        () => closeContextMenu(state),
        () => root.removeEventListener("contextmenu", onContextMenu),
        () => document.removeEventListener("pointerdown", onOutsidePointerDown, true)
    );

    root.addEventListener("pointerdown", onPointerDown);
    root.addEventListener("wheel", onWheel, { passive: false });
    root.addEventListener("keydown", onKeyDown);
    root.addEventListener("click", onClick);
    root.addEventListener("dblclick", onDoubleClick);
    root.addEventListener("dragover", onDragOver);
    root.addEventListener("drop", onDrop);
    document.addEventListener("dragstart", onDragStart);
    document.addEventListener("dragend", onDragEnd);
    window.addEventListener("pointermove", onPointerMove);
    window.addEventListener("pointerup", onPointerUp);
    window.addEventListener("pointercancel", onPointerUp);
    window.addEventListener("blur", onBlur);

    state.cleanup.push(
        () => root.removeEventListener("pointerdown", onPointerDown),
        () => root.removeEventListener("wheel", onWheel),
        () => root.removeEventListener("keydown", onKeyDown),
        () => root.removeEventListener("click", onClick),
        () => root.removeEventListener("dblclick", onDoubleClick),
        () => root.removeEventListener("dragover", onDragOver),
        () => root.removeEventListener("drop", onDrop),
        () => document.removeEventListener("dragstart", onDragStart),
        () => document.removeEventListener("dragend", onDragEnd),
        () => window.removeEventListener("pointermove", onPointerMove),
        () => window.removeEventListener("pointerup", onPointerUp),
        () => window.removeEventListener("pointercancel", onPointerUp),
        () => window.removeEventListener("blur", onBlur)
    );

    let canvasWidth = root.clientWidth;
    let canvasHeight = root.clientHeight;
    state.resizeObserver = new ResizeObserver(entries => {
        if (state.options.fitViewOnInitialize && entries.some(entry => entry.target === root)) {
            const width = root.clientWidth;
            const height = root.clientHeight;
            const resized = width !== canvasWidth || height !== canvasHeight;
            canvasWidth = width;
            canvasHeight = height;
            if (resized && width > 0 && height > 0 && state.nodeElements.length > 0) {
                fitView(id);
            }
        }
        scheduleEdgeUpdate(state);
    });
    state.resizeObserver.observe(root);
    editors.set(id, state);

    applyViewport(state);
    refresh(id, optionsJson, null, [], null);

    if (state.options.fitViewOnInitialize) {
        requestAnimationFrame(() => {
            requestAnimationFrame(() => {
                if (!state.destroyed) {
                    fitView(id);
                    revealViewport(state);
                }
            });
        });
    } else {
        revealViewport(state);
    }
}

export function refresh(id, optionsJson, selectedNodeId, selectedNodeIds, selectedEdgeId) {
    const state = editors.get(id);
    if (!state) {
        return;
    }

    state.options = normalizeOptions(JSON.parse(optionsJson));
    state.selectedNodeId = selectedNodeId;
    state.selectedNodeIds.clear();
    if (Array.isArray(selectedNodeIds) && selectedNodeIds.length > 0) {
        for (const nodeId of selectedNodeIds) state.selectedNodeIds.add(nodeId);
    } else if (selectedNodeId) state.selectedNodeIds.add(selectedNodeId);
    state.selectedEdgeId = selectedEdgeId;
    state.viewport = state.root.querySelector("[data-slot='node-editor-viewport']");
    state.background = state.root.querySelector("[data-slot='node-editor-background']");
    state.edgeLayer = state.root.querySelector("[data-slot='node-editor-edge-layer']");
    state.selectionRectangle = state.root.querySelector("[data-slot='node-editor-selection-rectangle']");
    state.preview = state.root.querySelector("[data-connection-preview]");
    rebuildGeometryIndex(state);
    focusEdgeLabelEditor(state);

    state.nodeElements.forEach(node => {
        setNodeSelection(node, state.selectedNodeIds.has(node.dataset.nodeId));
    });

    state.resizeObserver?.disconnect();
    state.resizeObserver?.observe(state.root);
    state.nodeElements.forEach(node => state.resizeObserver?.observe(node));

    state.edgeElements.forEach(edge => {
        edge.dataset.selected = edge.dataset.edgeId === selectedEdgeId ? "true" : "false";
        edge.setAttribute("aria-pressed", edge.dataset.selected);
        const path = (edgeParts.get(edge) ?? refreshEdgeParts(edge)).path;
        if (path) {
            path.classList.toggle("stroke-primary", edge.dataset.selected === "true");
            path.classList.toggle("stroke-muted-foreground/35", edge.dataset.selected !== "true");
            path.setAttribute("stroke-width", edge.dataset.selected === "true" ? "2" : "1.5");
        }
    });

    updatePortCapacities(state);
    state.zoom = clamp(state.zoom, state.options.minZoom, state.options.maxZoom);
    applyViewport(state);
    if (state.root.dataset.initialized === "true") {
        revealViewport(state);
    }
    scheduleEdgeUpdate(state);
}

export function zoomBy(id, delta) {
    const state = editors.get(id);
    if (!state) {
        return;
    }

    zoomAt(state, state.root.clientWidth / 2, state.root.clientHeight / 2, state.zoom + delta);
}

export function resetView(id) {
    const state = editors.get(id);
    if (!state) {
        return;
    }

    flushPointerMove(state);
    state.panX = state.options.initialX;
    state.panY = state.options.initialY;
    state.zoom = clamp(state.options.initialZoom, state.options.minZoom, state.options.maxZoom);
    applyViewport(state, true);
}

export function fitView(id) {
    const state = editors.get(id);
    if (!state) {
        return;
    }

    flushPointerMove(state);
    const nodes = state.root.querySelectorAll("[data-slot='node-editor-node']");
    if (nodes.length === 0) {
        resetView(id);
        return;
    }

    let minX = Infinity;
    let minY = Infinity;
    let maxX = -Infinity;
    let maxY = -Infinity;

    nodes.forEach(node => {
        const x = number(node.dataset.nodeX);
        const y = number(node.dataset.nodeY);
        minX = Math.min(minX, x);
        minY = Math.min(minY, y);
        maxX = Math.max(maxX, x + node.offsetWidth);
        maxY = Math.max(maxY, y + node.offsetHeight);
    });

    state.root.querySelectorAll("[data-slot='node-editor-add-handle']").forEach(handle => {
        const x = number(handle.dataset.handleX);
        const y = number(handle.dataset.handleY);
        minX = Math.min(minX, x - 12);
        minY = Math.min(minY, y - 12);
        maxX = Math.max(maxX, x + 12);
        maxY = Math.max(maxY, y + 12);
    });

    const padding = 72;
    const width = Math.max(1, maxX - minX);
    const height = Math.max(1, maxY - minY);
    const availableWidth = Math.max(1, state.root.clientWidth - padding * 2);
    const availableHeight = Math.max(1, state.root.clientHeight - padding * 2);

    state.zoom = clamp(Math.min(availableWidth / width, availableHeight / height), state.options.minZoom, Math.max(state.options.minZoom, Math.min(1.15, state.options.maxZoom)));
    state.panX = (state.root.clientWidth - width * state.zoom) / 2 - minX * state.zoom;
    state.panY = (state.root.clientHeight - height * state.zoom) / 2 - minY * state.zoom;
    applyViewport(state, true);
}

export function clientToGraphPoint(id, clientX, clientY) {
    const state = editors.get(id);
    if (!state) {
        throw new Error(`Node editor '${id}' is not initialized.`);
    }

    return clientToGraph(state, clientX, clientY);
}

export function destroy(id) {
    const state = editors.get(id);
    if (!state) {
        return;
    }

    state.cleanup.forEach(cleanup => cleanup());
    state.destroyed = true;
    state.hasPendingPointerMove = false;
    state.validationSequence++;
    if (state.edgeFrame) cancelAnimationFrame(state.edgeFrame);
    if (state.viewportTimer) clearTimeout(state.viewportTimer);
    state.resizeObserver?.disconnect();
    state.root.classList.remove("cursor-grabbing");
    hideSelectionRectangle(state);
    editors.delete(id);
}

function setNodeSelection(node, selected) {
    node.dataset.selected = selected ? "true" : "false";
    const description = node.dataset.nodeDescription;
    if (selected || description) {
        node.setAttribute("aria-description", selected ? (description ? "Selected. " + description : "Selected") : description);
    } else {
        node.removeAttribute("aria-description");
    }
}

function closeContextMenu(state, restoreFocus = false) {
    if (!state.contextMenu) return;
    state.contextMenu.remove();
    state.contextMenu = null;
    if (restoreFocus) state.root.focus({ preventScroll: true });
}

function copySelection(state) {
    if (state.root.dataset.clipboardEnabled === "true") {
        state.pendingCopy = state.dotNetRef.invokeMethodAsync("InvokeCopyRequested", [...state.selectedNodeIds]);
        state.pendingCopy.catch(console.error);
    } else {
        state.copiedNodeId = state.selectedNodeId;
    }
}

function canPaste(state) {
    return state.root.dataset.clipboardEnabled === "true" ? !!state.pendingCopy : !!state.copiedNodeId;
}

function pasteSelection(state, point = null) {
    if (state.root.dataset.clipboardEnabled === "true") {
        state.pendingCopy.then(() => state.dotNetRef.invokeMethodAsync("InvokePasteRequested", point)).catch(console.error);
    } else if (point) {
        state.dotNetRef.invokeMethodAsync("InvokeDuplicateAt", state.copiedNodeId, point).catch(console.error);
    } else {
        state.dotNetRef.invokeMethodAsync("InvokeDuplicateRequested", state.copiedNodeId).catch(console.error);
    }
}

function handleContextMenu(state, event) {
    if (event.target.closest("input,textarea,select,[contenteditable]:not([contenteditable='false']),[data-slot='node-editor-controls']")) return;
    const node = event.target.closest("[data-slot='node-editor-node']");
    const edge = event.target.closest("[data-edge-id]");
    const target = node || edge;
    if (target && (target.dataset.disabled === "true" || target.dataset.selectable !== "true")) return;
    event.preventDefault();
    event.stopPropagation();
    closeContextMenu(state);
    cancelActiveInteraction(state);
    if (node && !state.selectedNodeIds.has(node.dataset.nodeId)) selectNodes(state, [node.dataset.nodeId]);
    else if (edge) selectEdge(state, edge.dataset.edgeId);

    const menu = document.createElement("div");
    menu.dataset.slot = "node-editor-context-menu";
    menu.setAttribute("role", "menu");
    menu.setAttribute("aria-label", "Editor actions");
    menu.style.cssText = "position:fixed;z-index:10000;min-width:160px;padding:4px;border:1px solid var(--border,#ddd);border-radius:6px;background:var(--popover,#fff);color:var(--popover-foreground,#111);box-shadow:0 4px 12px #0002;";
    const add = (label, action) => {
        const button = document.createElement("button");
        button.type = "button";
        button.setAttribute("role", "menuitem");
        button.textContent = label;
        button.style.cssText = "display:block;width:100%;padding:6px 10px;border:0;border-radius:4px;background:transparent;color:inherit;text-align:left;font:inherit;cursor:pointer;";
        button.addEventListener("click", event => {
            event.stopPropagation();
            closeContextMenu(state, true);
            action();
        });
        menu.append(button);
    };
    const invoke = (...args) => state.dotNetRef.invokeMethodAsync(...args).catch(console.error);
    if (node && state.options.commandShortcutsEnabled)
        add("Copy", () => copySelection(state));
    if (state.options.commandShortcutsEnabled && canPaste(state)) {
        const point = clientToGraph(state, event.clientX, event.clientY);
        add("Paste", () => pasteSelection(state, point));
    }
    if (node && state.options.commandShortcutsEnabled) {
        add("Duplicate", () => invoke("InvokeDuplicateRequested", node.dataset.nodeId));
    }
    if (target && state.options.deleteKeyEnabled) {
        const request = { nodeIds: [...state.selectedNodeIds], nodeId: state.selectedNodeId, edgeId: state.selectedEdgeId };
        add("Delete", () => invoke("InvokeDeleteRequested", request));
    }
    if (edge && state.options.inlineEdgeLabelEditingEnabled && edge.dataset.labelEditable === "true") {
        add("Edit label", () => invoke("InvokeEdgeLabelEditRequested", edge.dataset.edgeId));
    }
    if (!target) add("Fit view", () => fitView(state.root.id));
    if (!menu.children.length) return;
    menu.addEventListener("pointerdown", event => event.stopPropagation());
    menu.addEventListener("contextmenu", event => event.preventDefault());
    menu.addEventListener("keydown", event => {
        event.stopPropagation();
        const items = [...menu.children];
        const index = items.indexOf(document.activeElement);
        if (["ArrowDown", "ArrowUp", "Home", "End"].includes(event.key)) {
            event.preventDefault();
            const next = event.key === "Home" ? 0 : event.key === "End" ? items.length - 1 :
                (index + (event.key === "ArrowDown" ? 1 : -1) + items.length) % items.length;
            items[next].focus();
        } else if (event.key === "Escape" || event.key === "Tab") {
            event.preventDefault();
            closeContextMenu(state, true);
        }
    });
    state.root.append(menu);
    state.contextMenu = menu;
    const bounds = menu.getBoundingClientRect();
    menu.style.left = `${Math.max(0, Math.min(event.clientX, window.innerWidth - bounds.width))}px`;
    menu.style.top = `${Math.max(0, Math.min(event.clientY, window.innerHeight - bounds.height))}px`;
    menu.firstElementChild.focus();
}

function handlePointerDown(state, event) {
    if (event.button !== 0 && event.button !== 1) {
        return;
    }

    if (state.root.dataset.connectionPending === "true") {
        return;
    }

    if (event.target.closest("[data-edge-label-editor]")) {
        return;
    }

    const endpoint = event.button === 0 ? event.target.closest("[data-edge-endpoint]") : null;
    if (endpoint && state.options.connectionsEnabled) {
        event.preventDefault();
        event.stopPropagation();
        beginReconnect(state, endpoint, event);
        return;
    }

    if (event.button === 0 && event.target.closest("[data-slot='node-editor-add-handle']")) {
        return;
    }

    const port = event.button === 0 ? event.target.closest("[data-slot='node-editor-port']") : null;
    if (port && state.options.connectionsEnabled && port.dataset.portType === "source") {
        if (!portAvailable(state, port, null)) {
            rejectInteraction(state, portCapacityMessage(port));
            return;
        }

        event.preventDefault();
        event.stopPropagation();
        beginConnection(state, port, event);
        return;
    }

    const edge = event.button === 0 ? event.target.closest("[data-edge-id]") : null;
    if (edge) {
        if (edge.dataset.disabled === "true" || edge.dataset.selectable !== "true") {
            return;
        }

        event.preventDefault();
        selectEdge(state, edge.dataset.edgeId);
        edge.focus({ preventScroll: true });
        return;
    }

    const node = event.button === 0 ? event.target.closest("[data-slot='node-editor-node']") : null;
    if (node && state.root.contains(node)) {
        if (node.dataset.disabled === "true") {
            return;
        }

        const nodeId = node.dataset.nodeId;
        const wasSelected = state.selectedNodeIds.has(nodeId);
        const modifiesSelection = event.shiftKey || event.ctrlKey || event.metaKey;
        if (node.dataset.selectable === "true") {
            if (event.ctrlKey || event.metaKey) {
                const next = new Set(state.selectedNodeIds);
                next.has(nodeId) ? next.delete(nodeId) : next.add(nodeId);
                selectNodes(state, [...next]);
            } else if (event.shiftKey) {
                selectNodes(state, [...state.selectedNodeIds, nodeId]);
            } else if (!wasSelected) {
                selectNodes(state, [nodeId]);
            }
            node.focus({ preventScroll: true });
        }

        if (!state.options.draggableNodes || event.target.closest("button,input,textarea,select,a,[contenteditable='true']")) {
            return;
        }

        event.preventDefault();
        if (!state.selectedNodeIds.has(nodeId)) {
            return;
        }

        const nodes = state.nodeElements
            .filter(candidate => state.selectedNodeIds.has(candidate.dataset.nodeId) && candidate.dataset.disabled !== "true")
            .map(candidate => ({
                node: candidate,
                startX: number(candidate.dataset.nodeX),
                startY: number(candidate.dataset.nodeY)
            }));
        state.interaction = {
            kind: "node",
            pointerId: event.pointerId,
            node,
            nodes,
            startClientX: event.clientX,
            startClientY: event.clientY,
            startX: number(node.dataset.nodeX),
            startY: number(node.dataset.nodeY),
            collapseOnClick: wasSelected && state.selectedNodeIds.size > 1 && !modifiesSelection,
            moved: false
        };
        nodes.forEach(item => item.node.dataset.dragging = "true");
        return;
    }

    if (event.target.closest("[data-slot='node-editor-controls']")) {
        return;
    }

    state.root.focus({ preventScroll: true });

    if (event.button === 0 && state.options.marqueeSelectionEnabled &&
        (event.shiftKey || event.ctrlKey || event.metaKey || !state.options.panEnabled)) {
        event.preventDefault();
        const rootRect = state.root.getBoundingClientRect();
        state.interaction = {
            kind: "marquee",
            pointerId: event.pointerId,
            startClientX: event.clientX,
            startClientY: event.clientY,
            rootRect,
            baseSelection: new Set(state.selectedNodeIds),
            mode: event.ctrlKey || event.metaKey ? "toggle" : event.shiftKey ? "add" : "replace",
            moved: false
        };
        return;
    }

    if (!state.options.panEnabled) {
        if (event.button === 0) selectNodes(state, []);
        return;
    }

    event.preventDefault();
    state.interaction = {
        kind: "pan",
        pointerId: event.pointerId,
        startClientX: event.clientX,
        startClientY: event.clientY,
        startPanX: state.panX,
        startPanY: state.panY
    };
    state.root.classList.add("cursor-grabbing");
}

function schedulePointerMove(state, event) {
    if (state.destroyed) return;

    if (state.connection) {
        if (state.connection.pointerId !== null && state.connection.pointerId !== event.pointerId) return;
    } else {
        const interaction = state.interaction;
        if (!interaction || interaction.pointerId !== event.pointerId) return;

        // Detect intent on every event, even if the pointer returns to its origin
        // before the next frame. Such a gesture must not become a plain click.
        if (!interaction.moved && (interaction.kind === "node" || interaction.kind === "marquee")) {
            const threshold = interaction.kind === "node" ? 3 : 4;
            if (Math.hypot(event.clientX - interaction.startClientX, event.clientY - interaction.startClientY) < threshold) return;
            interaction.moved = true;
        }
    }

    state.pendingPointerMove.clientX = event.clientX;
    state.pendingPointerMove.clientY = event.clientY;
    state.pendingPointerMove.pointerId = event.pointerId;
    state.hasPendingPointerMove = true;
    scheduleEditorFrame(state);
}

function flushPointerMove(state) {
    if (!state.hasPendingPointerMove || state.destroyed) return;
    state.hasPendingPointerMove = false;
    handlePointerMove(state, state.pendingPointerMove);
}

function handlePointerMove(state, event) {
    if (state.connection) {
        if (state.connection.pointerId !== null && state.connection.pointerId !== event.pointerId) {
            return;
        }

        const point = clientToGraph(state, event.clientX, event.clientY);
        state.connection.currentX = point.x;
        state.connection.currentY = point.y;
        updateConnectionPreview(state);
        return;
    }

    const interaction = state.interaction;
    if (!interaction || interaction.pointerId !== event.pointerId) {
        return;
    }

    if (event.type === "pointercancel") {
        cancelActiveInteraction(state);
        return;
    }

    if (interaction.kind === "pan") {
        state.panX = interaction.startPanX + event.clientX - interaction.startClientX;
        state.panY = interaction.startPanY + event.clientY - interaction.startClientY;
        applyViewport(state, true);
        return;
    }

    if (interaction.kind === "marquee") {
        updateMarqueeSelection(state, interaction, event.clientX, event.clientY);
        return;
    }

    if (!interaction.moved && Math.hypot(event.clientX - interaction.startClientX, event.clientY - interaction.startClientY) < 3) {
        return;
    }

    interaction.moved = true;
    let x = interaction.startX + (event.clientX - interaction.startClientX) / state.zoom;
    let y = interaction.startY + (event.clientY - interaction.startClientY) / state.zoom;

    if (state.options.snapToGrid) {
        x = Math.round(x / state.options.gridSize) * state.options.gridSize;
        y = Math.round(y / state.options.gridSize) * state.options.gridSize;
    }

    const deltaX = x - interaction.startX;
    const deltaY = y - interaction.startY;
    for (const item of interaction.nodes) setNodePosition(item.node, item.startX + deltaX, item.startY + deltaY);
    scheduleEdgeUpdate(state);
}

function handlePointerUp(state, event) {
    if (state.connection) {
        if (state.connection.pointerId !== null && state.connection.pointerId !== event.pointerId) {
            return;
        }

        if (event.type === "pointercancel") {
            cancelConnection(state);
        } else {
            finishConnection(state, event);
        }
        return;
    }

    const interaction = state.interaction;
    if (!interaction || interaction.pointerId !== event.pointerId) {
        return;
    }

    if (event.type === "pointercancel") {
        cancelActiveInteraction(state);
        return;
    }

    flushPointerMove(state);
    state.interaction = null;
    state.root.classList.remove("cursor-grabbing");

    if (interaction.kind === "marquee") {
        hideSelectionRectangle(state);
        if (!interaction.moved) {
            if (interaction.mode === "replace") selectNodes(state, []);
        } else {
            selectNodes(state, [...state.selectedNodeIds], true, true);
        }
        return;
    }

    if (interaction.kind === "node") {
        interaction.nodes.forEach(item => item.node.dataset.dragging = "false");
        if (interaction.moved) {
            const changes = interaction.nodes.map(item => ({
                nodeId: item.node.dataset.nodeId,
                x: number(item.node.dataset.nodeX),
                y: number(item.node.dataset.nodeY),
                previousX: item.startX,
                previousY: item.startY
            }));
            state.dotNetRef.invokeMethodAsync("InvokeNodesMoved", changes).catch(console.error);
        } else if (interaction.collapseOnClick) {
            selectNodes(state, [interaction.node.dataset.nodeId]);
        }
    }
}

function cancelActiveInteraction(state) {
    state.hasPendingPointerMove = false;
    if (state.connection) {
        cancelConnection(state);
    }

    const interaction = state.interaction;
    state.interaction = null;
    state.root.classList.remove("cursor-grabbing");
    if (interaction?.kind === "node") {
        interaction.nodes.forEach(item => {
            item.node.dataset.dragging = "false";
            setNodePosition(item.node, item.startX, item.startY);
        });
        scheduleEdgeUpdate(state);
    } else if (interaction?.kind === "marquee") {
        hideSelectionRectangle(state);
        setSelectedNodes(state, interaction.baseSelection);
    }
}

function handleWheel(state, event) {
    if (!state.options.zoomEnabled) {
        return;
    }

    event.preventDefault();
    const rect = state.root.getBoundingClientRect();
    const delta = Math.max(-0.18, Math.min(0.18, -event.deltaY * 0.0012));
    zoomAt(state, event.clientX - rect.left, event.clientY - rect.top, state.zoom * (1 + delta));
}

function handleClick(state, event) {
    const addHandle = event.target.closest("[data-slot='node-editor-add-handle']");
    if (addHandle && !addHandle.disabled) {
        if (addHandle.dataset.pending === "true") {
            return;
        }

        event.preventDefault();
        addHandle.dataset.pending = "true";
        state.dotNetRef.invokeMethodAsync("InvokeAddRequested", {
            handleId: addHandle.dataset.addHandleId,
            sourceNodeId: addHandle.dataset.sourceNode,
            sourcePortId: addHandle.dataset.sourcePort,
            x: number(addHandle.dataset.handleX),
            y: number(addHandle.dataset.handleY)
        }).catch(console.error).finally(() => {
            if (addHandle.isConnected) {
                addHandle.dataset.pending = "false";
            }
        });
        return;
    }

    const port = event.target.closest("[data-slot='node-editor-port']");
    if (!port || !state.options.connectionsEnabled || state.root.dataset.connectionPending === "true" || event.detail !== 0) {
        return;
    }

    if (port.dataset.portType === "source") {
        if (!portAvailable(state, port, null)) {
            rejectInteraction(state, portCapacityMessage(port));
            return;
        }

        beginConnection(state, port, null);
    } else if (state.connection) {
        completeConnection(state, port);
    }
}

function handleDoubleClick(state, event) {
    if (!state.options.inlineEdgeLabelEditingEnabled || event.target.closest("[data-edge-label-editor]")) {
        return;
    }

    const edge = event.target.closest("[data-edge-id]");
    if (!edge || edge.dataset.disabled === "true" || edge.dataset.selectable !== "true" ||
        edge.dataset.labelEditable !== "true") {
        return;
    }

    event.preventDefault();
    event.stopPropagation();
    state.dotNetRef.invokeMethodAsync("InvokeEdgeLabelEditRequested", edge.dataset.edgeId).catch(console.error);
}

function handleKeyDown(state, event) {
    const isEditing = event.target.closest("input,textarea,select,[contenteditable]:not([contenteditable='false'])");
    if (isEditing) {
        return;
    }

    if (event.key === "Escape" && (state.connection || state.interaction)) {
        event.preventDefault();
        cancelActiveInteraction(state);
        return;
    }

    const modifier = event.ctrlKey || event.metaKey;
    if (modifier && state.options.commandShortcutsEnabled) {
        const key = event.key.toLowerCase();
        if (key === "z") {
            event.preventDefault();
            state.dotNetRef.invokeMethodAsync(event.shiftKey ? "InvokeRedoRequested" : "InvokeUndoRequested").catch(console.error);
            return;
        }

        if (key === "y") {
            event.preventDefault();
            state.dotNetRef.invokeMethodAsync("InvokeRedoRequested").catch(console.error);
            return;
        }

        if (key === "d" && state.selectedNodeId) {
            event.preventDefault();
            state.dotNetRef.invokeMethodAsync("InvokeDuplicateRequested", state.selectedNodeId).catch(console.error);
            return;
        }

        if (key === "c" && state.selectedNodeId) {
            event.preventDefault();
            copySelection(state);
            return;
        }

        if (key === "v" && canPaste(state)) {
            event.preventDefault();
            pasteSelection(state);
            return;
        }
    }

    if ((event.key === "Delete" || event.key === "Backspace") && state.options.deleteKeyEnabled && (state.selectedNodeId || state.selectedEdgeId)) {
        event.preventDefault();
        state.dotNetRef.invokeMethodAsync("InvokeDeleteRequested", {
            nodeIds: [...state.selectedNodeIds],
            nodeId: state.selectedNodeId,
            edgeId: state.selectedEdgeId
        }).catch(console.error);
        return;
    }

    const edge = event.target.closest("[data-edge-id]");
    if (edge && event.key === "F2" && state.options.inlineEdgeLabelEditingEnabled &&
        edge.dataset.disabled !== "true" && edge.dataset.selectable === "true" &&
        edge.dataset.labelEditable === "true") {
        event.preventDefault();
        state.dotNetRef.invokeMethodAsync("InvokeEdgeLabelEditRequested", edge.dataset.edgeId).catch(console.error);
        return;
    }

    if (edge && edge.dataset.disabled !== "true" && edge.dataset.selectable === "true" && (event.key === "Enter" || event.key === " ")) {
        event.preventDefault();
        selectEdge(state, edge.dataset.edgeId);
        return;
    }

    const node = event.target.closest("[data-slot='node-editor-node']");
    if (node && event.target === node && node.dataset.disabled !== "true" && node.dataset.selectable === "true" && (event.key === "Enter" || event.key === " ")) {
        event.preventDefault();
        selectNode(state, node.dataset.nodeId);
        return;
    }

    if (!node || event.target !== node || node.dataset.disabled === "true" || !state.options.draggableNodes || !["ArrowLeft", "ArrowRight", "ArrowUp", "ArrowDown"].includes(event.key)) {
        return;
    }

    event.preventDefault();
    const amount = (event.shiftKey ? 10 : 1) * (state.options.snapToGrid ? state.options.gridSize : 1);
    let x = number(node.dataset.nodeX);
    let y = number(node.dataset.nodeY);
    const previousX = x;
    const previousY = y;

    if (event.key === "ArrowLeft") x -= amount;
    if (event.key === "ArrowRight") x += amount;
    if (event.key === "ArrowUp") y -= amount;
    if (event.key === "ArrowDown") y += amount;

    if (state.options.snapToGrid) {
        if (event.key === "ArrowLeft" || event.key === "ArrowRight") {
            x = Math.round(x / state.options.gridSize) * state.options.gridSize;
        } else {
            y = Math.round(y / state.options.gridSize) * state.options.gridSize;
        }
    }

    const deltaX = x - previousX;
    const deltaY = y - previousY;
    const nodes = state.selectedNodeIds.has(node.dataset.nodeId)
        ? state.nodeElements.filter(candidate => state.selectedNodeIds.has(candidate.dataset.nodeId) && candidate.dataset.disabled !== "true")
        : [node];
    const changes = nodes.map(candidate => {
        const candidatePreviousX = number(candidate.dataset.nodeX);
        const candidatePreviousY = number(candidate.dataset.nodeY);
        const nextX = candidatePreviousX + deltaX;
        const nextY = candidatePreviousY + deltaY;
        setNodePosition(candidate, nextX, nextY);
        return {
            nodeId: candidate.dataset.nodeId,
            x: nextX,
            y: nextY,
            previousX: candidatePreviousX,
            previousY: candidatePreviousY
        };
    });
    scheduleEdgeUpdate(state);
    state.dotNetRef.invokeMethodAsync("InvokeNodesMoved", changes).catch(console.error);
}

function beginConnection(state, port, event) {
    if (state.connection) {
        cancelConnection(state);
    }

    const start = portCenterInGraph(state, port);
    state.connection = {
        mode: "create",
        edgeId: null,
        movingEndpoint: null,
        sourceNodeId: port.dataset.nodeId,
        sourcePortId: port.dataset.portId,
        sourcePlacement: port.dataset.placement,
        startX: start.x,
        startY: start.y,
        currentX: start.x,
        currentY: start.y,
        pointerId: event?.pointerId ?? null
    };

    state.preview?.classList.remove("hidden");
    port.setAttribute("aria-pressed", "true");
    markConnectionTargets(state, "target");
    updateConnectionPreview(state);
}

function beginReconnect(state, endpoint, event) {
    const edge = endpoint.closest("[data-edge-id]");
    if (!edge || edge.dataset.disabled === "true") {
        return;
    }

    const source = findPort(state, edge.dataset.sourceNode, edge.dataset.sourcePort);
    const target = findPort(state, edge.dataset.targetNode, edge.dataset.targetPort);
    if (!source || !target) {
        return;
    }

    if (state.connection) {
        cancelConnection(state);
    }

    const sourcePoint = portCenterInGraph(state, source);
    const targetPoint = portCenterInGraph(state, target);
    const movingEndpoint = endpoint.dataset.edgeEndpoint;
    state.connection = {
        mode: "change",
        edgeId: edge.dataset.edgeId,
        movingEndpoint,
        sourceNodeId: edge.dataset.sourceNode,
        sourcePortId: edge.dataset.sourcePort,
        targetNodeId: edge.dataset.targetNode,
        targetPortId: edge.dataset.targetPort,
        sourcePlacement: source.dataset.placement,
        targetPlacement: target.dataset.placement,
        startX: sourcePoint.x,
        startY: sourcePoint.y,
        endX: targetPoint.x,
        endY: targetPoint.y,
        currentX: movingEndpoint === "source" ? sourcePoint.x : targetPoint.x,
        currentY: movingEndpoint === "source" ? sourcePoint.y : targetPoint.y,
        pointerId: event.pointerId
    };

    state.preview?.classList.remove("hidden");
    endpoint.setAttribute("aria-pressed", "true");
    markConnectionTargets(state, movingEndpoint === "source" ? "source" : "target");
    updateConnectionPreview(state);
}

function finishConnection(state, event) {
    const expectedType = state.connection?.movingEndpoint === "source" ? "source" : "target";
    const hit = document.elementFromPoint(event.clientX, event.clientY);
    if (!hit || !state.root.contains(hit)) {
        cancelConnection(state);
        return;
    }

    let port = hit.closest("[data-slot='node-editor-port']");
    if (!port) {
        const node = hit.closest("[data-slot='node-editor-node']");
        // Include the visible target ring, even when the graph is zoomed out.
        let closestDistance = 6;
        for (const target of state.ports.values()) {
            if (target.dataset.connectionTarget !== "true" || (node && !node.contains(target))) continue;
            const rect = target.getBoundingClientRect();
            if (!rect.width || !rect.height) continue;
            const dx = Math.max(rect.left - event.clientX, 0, event.clientX - rect.right);
            const dy = Math.max(rect.top - event.clientY, 0, event.clientY - rect.bottom);
            const distance = Math.hypot(dx, dy);
            if (distance <= closestDistance) {
                closestDistance = distance;
                port = target;
            }
        }
    }
    if (port?.dataset.portType === expectedType) {
        completeConnection(state, port);
    } else {
        cancelConnection(state);
    }
}

async function completeConnection(state, port) {
    const connection = state.connection;
    if (!connection || port.dataset.disabled === "true") {
        cancelConnection(state);
        return;
    }

    const candidate = {
        edgeId: connection.edgeId,
        sourceNodeId: connection.movingEndpoint === "source" ? port.dataset.nodeId : connection.sourceNodeId,
        sourcePortId: connection.movingEndpoint === "source" ? port.dataset.portId : connection.sourcePortId,
        targetNodeId: connection.movingEndpoint === "target" || connection.mode === "create" ? port.dataset.nodeId : connection.targetNodeId,
        targetPortId: connection.movingEndpoint === "target" || connection.mode === "create" ? port.dataset.portId : connection.targetPortId
    };

    if (candidate.sourceNodeId === candidate.targetNodeId) {
        cancelConnection(state);
        rejectInteraction(state, "A node cannot connect to itself.");
        return;
    }

    const source = findPort(state, candidate.sourceNodeId, candidate.sourcePortId);
    const target = findPort(state, candidate.targetNodeId, candidate.targetPortId);
    if (!source || !target || !portAvailable(state, source, connection.edgeId) || !portAvailable(state, target, connection.edgeId)) {
        cancelConnection(state);
        rejectInteraction(state, !source || !portAvailable(state, source, connection.edgeId)
            ? portCapacityMessage(source)
            : portCapacityMessage(target));
        return;
    }

    cancelConnection(state);
    const validationSequence = ++state.validationSequence;
    state.root.dataset.connectionPending = "true";

    try {
        const validation = await state.dotNetRef.invokeMethodAsync("InvokeConnectionValidationRequested", candidate);
        if (state.destroyed || validationSequence !== state.validationSequence) {
            return;
        }

        const allowed = validation?.allowed ?? validation?.Allowed ?? true;
        const currentSource = findPort(state, candidate.sourceNodeId, candidate.sourcePortId);
        const currentTarget = findPort(state, candidate.targetNodeId, candidate.targetPortId);
        if (!allowed || !state.options.connectionsEnabled ||
            currentSource?.dataset.portType !== "source" || currentTarget?.dataset.portType !== "target" ||
            !portAvailable(state, currentSource, candidate.edgeId) || !portAvailable(state, currentTarget, candidate.edgeId)) {
            return;
        }

        if (candidate.edgeId) {
            const edge = state.edgeElementsById.get(candidate.edgeId)?.dataset;
            if (!edge || edge.disabled === "true" || edge.sourceNode !== connection.sourceNodeId ||
                edge.sourcePort !== connection.sourcePortId || edge.targetNode !== connection.targetNodeId ||
                edge.targetPort !== connection.targetPortId) {
                return;
            }
            await state.dotNetRef.invokeMethodAsync("InvokeConnectionChangeRequested", candidate);
        } else {
            await state.dotNetRef.invokeMethodAsync("InvokeConnectionRequested", candidate);
        }
    } catch (error) {
        console.error(error);
    } finally {
        if (!state.destroyed && validationSequence === state.validationSequence) {
            state.root.dataset.connectionPending = "false";
        }
    }
}

function cancelConnection(state) {
    state.hasPendingPointerMove = false;
    state.root.querySelectorAll("[aria-pressed='true'][data-slot='node-editor-port'], [aria-pressed='true'][data-edge-endpoint]")
        .forEach(element => element.removeAttribute("aria-pressed"));
    state.connection = null;
    state.preview?.classList.add("hidden");
    markConnectionTargets(state, null);
}

function markConnectionTargets(state, expectedType) {
    const fixedNodeId = expectedType === "target"
        ? state.connection?.sourceNodeId
        : state.connection?.targetNodeId;

    state.ports.forEach(port => {
        const eligible = expectedType !== null &&
            port.dataset.portType === expectedType &&
            port.dataset.nodeId !== fixedNodeId &&
            port.dataset.disabled !== "true" &&
            portAvailable(state, port, state.connection?.edgeId ?? null);
        port.dataset.connectionTarget = eligible ? "true" : "false";
    });
}

function updateConnectionPreview(state) {
    if (!state.connection || !state.preview) {
        return;
    }

    const connection = state.connection;
    state.preview.setAttribute("d", connection.movingEndpoint === "source"
        ? edgePath(connection.currentX, connection.currentY, connection.endX, connection.endY, "bottom", connection.targetPlacement)
        : edgePath(connection.startX, connection.startY, connection.currentX, connection.currentY, connection.sourcePlacement, "top"));
}

function handlePaletteDragStart(state, event) {
    const item = event.target.closest("[data-slot='node-editor-palette-item']");
    if (!item || !event.dataTransfer) {
        return;
    }

    event.dataTransfer.effectAllowed = "copy";
    event.dataTransfer.setData("application/x-quark-node", JSON.stringify({
        type: item.dataset.paletteType,
        data: item.dataset.paletteData || null
    }));
    item.dataset.dragging = "true";
}

function handlePaletteDragEnd(state, event) {
    const item = event.target.closest("[data-slot='node-editor-palette-item']");
    if (item) {
        item.dataset.dragging = "false";
    }

    state.root.dataset.dropTarget = "false";
}

function handlePaletteDragOver(state, event) {
    if (!event.dataTransfer?.types.includes("application/x-quark-node")) {
        return;
    }

    event.preventDefault();
    event.dataTransfer.dropEffect = "copy";
    state.root.dataset.dropTarget = "true";
}

function handlePaletteDrop(state, event) {
    const serialized = event.dataTransfer?.getData("application/x-quark-node");
    state.root.dataset.dropTarget = "false";
    if (!serialized) {
        return;
    }

    event.preventDefault();
    try {
        const payload = JSON.parse(serialized);
        if (!payload.type) {
            return;
        }

        const point = clientToGraph(state, event.clientX, event.clientY);
        const edge = document.elementFromPoint(event.clientX, event.clientY)?.closest("[data-edge-id]");
        state.dotNetRef.invokeMethodAsync("InvokeNodeDropRequested", {
            type: payload.type,
            data: payload.data,
            x: point.x,
            y: point.y,
            edgeId: edge && state.root.contains(edge) ? edge.dataset.edgeId : null
        }).catch(console.error);
    } catch (error) {
        console.error("Could not read dropped node editor palette data.", error);
    }
}

function selectNode(state, nodeId) {
    selectNodes(state, nodeId ? [nodeId] : []);
}

function selectNodes(state, nodeIds, notify = true, forceNotify = false) {
    const requestedIds = new Set(nodeIds);
    const uniqueIds = [];
    if (requestedIds.size <= 4) {
        for (const id of requestedIds) {
            for (const node of state.nodeElements) {
                if (node.dataset.nodeId === id && node.dataset.selectable === "true" && node.dataset.disabled !== "true") {
                    uniqueIds.push(id);
                    break;
                }
            }
        }
    } else {
        const selectableIds = new Set();
        for (const node of state.nodeElements) {
            if (node.dataset.selectable === "true" && node.dataset.disabled !== "true") {
                selectableIds.add(node.dataset.nodeId);
            }
        }
        for (const id of requestedIds) {
            if (selectableIds.has(id)) uniqueIds.push(id);
        }
    }
    const unchanged = uniqueIds.length === state.selectedNodeIds.size && uniqueIds.every(id => state.selectedNodeIds.has(id)) && state.selectedEdgeId === null;

    setSelectedNodes(state, uniqueIds);
    if (notify && (forceNotify || !unchanged)) {
        state.dotNetRef.invokeMethodAsync("InvokeNodeSelectionChanged", uniqueIds).catch(console.error);
    }
}

function setSelectedNodes(state, nodeIds) {
    if (nodeIds !== state.selectedNodeIds) {
        state.selectedNodeIds.clear();
        state.selectedNodeId = null;
        for (const id of nodeIds) {
            state.selectedNodeIds.add(id);
            state.selectedNodeId = id;
        }
    }
    state.selectedEdgeId = null;
    state.nodeElements.forEach(node => {
        setNodeSelection(node, state.selectedNodeIds.has(node.dataset.nodeId));
    });
    applyEdgeSelectionAppearance(state);
}

function selectEdge(state, edgeId) {
    if (state.selectedEdgeId === edgeId && state.selectedNodeIds.size === 0) {
        return;
    }

    state.selectedNodeId = null;
    state.selectedNodeIds.clear();
    state.selectedEdgeId = edgeId;
    state.nodeElements.forEach(node => {
        setNodeSelection(node, false);
    });
    applyEdgeSelectionAppearance(state);
    state.dotNetRef.invokeMethodAsync("InvokeEdgeSelected", edgeId).catch(console.error);
}

function applyEdgeSelectionAppearance(state) {
    state.edgeElements.forEach(edge => {
        const selected = edge.dataset.edgeId === state.selectedEdgeId;
        edge.dataset.selected = selected ? "true" : "false";
        edge.setAttribute("aria-pressed", edge.dataset.selected);
        const path = (edgeParts.get(edge) ?? refreshEdgeParts(edge)).path;
        if (path) {
            path.classList.toggle("stroke-primary", selected);
            path.classList.toggle("stroke-muted-foreground/35", !selected);
            path.setAttribute("stroke-width", selected ? "2" : "1.5");
        }
    });
}

function updateMarqueeSelection(state, interaction, clientX, clientY) {
    const distance = Math.hypot(clientX - interaction.startClientX, clientY - interaction.startClientY);
    if (!interaction.moved && distance < 4) {
        return;
    }

    interaction.moved = true;
    const rootRect = interaction.rootRect;
    const startX = clamp(interaction.startClientX - rootRect.left, 0, rootRect.width);
    const startY = clamp(interaction.startClientY - rootRect.top, 0, rootRect.height);
    const endX = clamp(clientX - rootRect.left, 0, rootRect.width);
    const endY = clamp(clientY - rootRect.top, 0, rootRect.height);
    const left = Math.min(startX, endX);
    const top = Math.min(startY, endY);
    const width = Math.abs(endX - startX);
    const height = Math.abs(endY - startY);

    const selectionBounds = interaction.selectionBounds ??= {};
    selectionBounds.left = rootRect.left + left;
    selectionBounds.top = rootRect.top + top;
    selectionBounds.right = rootRect.left + left + width;
    selectionBounds.bottom = rootRect.top + top + height;
    const intersecting = interaction.intersecting ??= new Set();
    intersecting.clear();
    for (const node of state.nodeElements) {
        if (node.dataset.selectable === "true" && node.dataset.disabled !== "true" &&
            rectanglesIntersect(selectionBounds, node.getBoundingClientRect())) {
            intersecting.add(node.dataset.nodeId);
        }
    }
    const next = interaction.nextSelection ??= new Set();
    next.clear();
    if (interaction.mode !== "replace") {
        for (const nodeId of interaction.baseSelection) next.add(nodeId);
    }
    for (const nodeId of intersecting) {
        if (interaction.mode === "toggle" && interaction.baseSelection.has(nodeId)) next.delete(nodeId);
        else next.add(nodeId);
    }

    if (state.selectionRectangle) {
        state.selectionRectangle.classList.remove("hidden");
        state.selectionRectangle.style.transform = `translate3d(${round(left)}px, ${round(top)}px, 0)`;
        state.selectionRectangle.style.width = `${round(width)}px`;
        state.selectionRectangle.style.height = `${round(height)}px`;
    }
    setSelectedNodes(state, next);
}

function hideSelectionRectangle(state) {
    if (!state?.selectionRectangle) return;
    state.selectionRectangle.classList.add("hidden");
    state.selectionRectangle.style.width = "0";
    state.selectionRectangle.style.height = "0";
}

function rectanglesIntersect(first, second) {
    return first.left <= second.right && first.right >= second.left && first.top <= second.bottom && first.bottom >= second.top;
}

function setNodePosition(node, x, y) {
    const roundedX = round(x), roundedY = round(y);
    node.dataset.nodeX = `${roundedX}`;
    node.dataset.nodeY = `${roundedY}`;
    node.style.transform = `translate3d(${roundedX}px, ${roundedY}px, 0)`;
}

function applyViewport(state, notify = false) {
    if (!state.viewport) {
        return;
    }

    state.viewport.style.transform = `translate3d(${round(state.panX)}px, ${round(state.panY)}px, 0) scale(${round(state.zoom)})`;
    state.root.style.setProperty("--node-editor-zoom", `${state.zoom}`);

    if (state.background) {
        const dotSpacing = 20 * state.zoom;
        state.background.style.backgroundSize = `${round(dotSpacing)}px ${round(dotSpacing)}px`;
        state.background.style.backgroundPosition = `${round(state.panX)}px ${round(state.panY)}px`;
    }

    scheduleEdgeUpdate(state);
    if (notify) {
        scheduleViewportChanged(state);
    }
}

function revealViewport(state) {
    state.root.dataset.initialized = "true";
    state.viewport?.classList.remove("opacity-0");
    state.viewport?.classList.add("opacity-100");
}

function zoomAt(state, viewportX, viewportY, requestedZoom) {
    // Apply earlier pointer input using its original viewport before changing zoom.
    flushPointerMove(state);
    const nextZoom = clamp(requestedZoom, state.options.minZoom, state.options.maxZoom);
    const graphX = (viewportX - state.panX) / state.zoom;
    const graphY = (viewportY - state.panY) / state.zoom;

    state.zoom = nextZoom;
    state.panX = viewportX - graphX * nextZoom;
    state.panY = viewportY - graphY * nextZoom;
    applyViewport(state, true);
}

function scheduleEdgeUpdate(state) {
    state.edgesDirty = true;
    scheduleEditorFrame(state);
}

function scheduleEditorFrame(state) {
    if (!state.destroyed && !state.edgeFrame && !state.renderingFrame) {
        state.edgeFrame = requestAnimationFrame(state.renderFrame);
    }
}

function renderEditorFrame(state) {
    state.edgeFrame = 0;
    if (state.destroyed) return;

    state.renderingFrame = true;
    try {
        flushPointerMove(state);
        if (state.edgesDirty) {
            state.edgesDirty = false;
            updateEdges(state);
        }
    } finally {
        state.renderingFrame = false;
    }
}

function scheduleViewportChanged(state) {
    if (state.viewportTimer) {
        clearTimeout(state.viewportTimer);
    }

    state.notifyViewportChanged ??= () => {
        state.viewportTimer = 0;
        if (!state.destroyed) {
            state.dotNetRef.invokeMethodAsync("InvokeViewportChanged", {
                x: round(state.panX),
                y: round(state.panY),
                zoom: round(state.zoom)
            }).catch(console.error);
        }
    };
    state.viewportTimer = setTimeout(state.notifyViewportChanged, 120);
}

function rebuildGeometryIndex(state) {
    state.portCenters.clear();
    state.ports.clear();
    state.root.querySelectorAll("[data-slot='node-editor-port']").forEach(port => {
        const key = portKey(port.dataset.nodeId, port.dataset.portId);
        if (state.ports.has(key)) {
            throw new Error(`Node editor '${state.root.id}' contains duplicate port '${port.dataset.portId}' on node '${port.dataset.nodeId}'.`);
        }

        state.ports.set(key, port);
    });

    state.nodeElements = [...state.root.querySelectorAll("[data-node-id][data-slot='node-editor-node']")];
    state.edgeElements = state.root.querySelectorAll("[data-edge-id]");
    state.edgeElementsById.clear();
    state.connectionCounts.clear();

    state.edgeElements.forEach(edge => {
        refreshEdgeParts(edge);
        const sourceKey = portKey(edge.dataset.sourceNode, edge.dataset.sourcePort);
        const targetKey = portKey(edge.dataset.targetNode, edge.dataset.targetPort);
        if (!state.ports.has(sourceKey)) {
            throw new Error(`Edge '${edge.dataset.edgeId}' references missing source port '${edge.dataset.sourcePort}' on node '${edge.dataset.sourceNode}'.`);
        }

        if (!state.ports.has(targetKey)) {
            throw new Error(`Edge '${edge.dataset.edgeId}' references missing target port '${edge.dataset.targetPort}' on node '${edge.dataset.targetNode}'.`);
        }

        state.edgeElementsById.set(edge.dataset.edgeId, edge);
        incrementConnectionCount(state.connectionCounts, "source", edge.dataset.sourceNode, edge.dataset.sourcePort);
        incrementConnectionCount(state.connectionCounts, "target", edge.dataset.targetNode, edge.dataset.targetPort);
    });

    state.addHandleElements = state.root.querySelectorAll("[data-add-handle-edge]");
    state.addHandleElements.forEach(handle => {
        refreshAddHandleParts(handle);
        const sourceKey = portKey(handle.dataset.sourceNode, handle.dataset.sourcePort);
        if (!state.ports.has(sourceKey)) {
            throw new Error(`Add handle '${handle.dataset.addHandleEdge}' references missing source port '${handle.dataset.sourcePort}' on node '${handle.dataset.sourceNode}'.`);
        }
    });
}

function refreshEdgeParts(edge) {
    let parts = edgeParts.get(edge);
    if (!parts) { parts = {}; edgeParts.set(edge, parts); }
    parts.hasRoute = false;
    parts.path = edge.querySelector("[data-edge-path]");
    parts.hit = edge.querySelector("[data-edge-hit]");
    parts.sourceEndpoint = edge.querySelector("[data-edge-endpoint='source']");
    parts.targetEndpoint = edge.querySelector("[data-edge-endpoint='target']");
    parts.label = edge.querySelector("[data-edge-label]");
    return parts;
}

function refreshAddHandleParts(handle) {
    let parts = addHandleParts.get(handle);
    if (!parts) { parts = {}; addHandleParts.set(handle, parts); }
    parts.hasRoute = false;
    parts.path = handle.querySelector("[data-add-handle-path]");
    parts.label = handle.querySelector("[data-edge-label]");
    return parts;
}

function updateEdges(state) {
    if (!state.edgeLayer) {
        return;
    }

    const rootRect = state.root.getBoundingClientRect();
    state.geometryFrame++;

    // Read port geometry before changing any SVG paths. Interleaving these reads with
    // path/label writes forces layout repeatedly on graphs with many connections.
    for (const edge of state.edgeElements) {
        const source = state.ports.get(portKey(edge.dataset.sourceNode, edge.dataset.sourcePort));
        const target = state.ports.get(portKey(edge.dataset.targetNode, edge.dataset.targetPort));
        if (source) readEdgePortCenter(state, source, rootRect);
        if (target) readEdgePortCenter(state, target, rootRect);
    }
    for (const placeholder of state.addHandleElements) {
        const source = state.ports.get(portKey(placeholder.dataset.sourceNode, placeholder.dataset.sourcePort));
        if (source) readEdgePortCenter(state, source, rootRect);
    }

    state.edgeElements.forEach(edge => {
        const source = state.ports.get(portKey(edge.dataset.sourceNode, edge.dataset.sourcePort));
        const target = state.ports.get(portKey(edge.dataset.targetNode, edge.dataset.targetPort));
        const parts = edgeParts.get(edge) ?? refreshEdgeParts(edge);
        const path = parts.path;
        const hit = parts.hit;

        if (!source || !target || !path || !hit) {
            parts.hasRoute = false;
            edge.style.display = "none";
            return;
        }

        if (edge.style.display) edge.style.display = "";
        const start = state.portCenters.get(source);
        const end = state.portCenters.get(target);
        if (!routeChanged(parts, start.x, start.y, end.x, end.y, source.dataset.placement, target.dataset.placement)) {
            resizeLabelBackground(parts.label);
            return;
        }
        const d = edgePath(start.x, start.y, end.x, end.y, source.dataset.placement, target.dataset.placement);

        path.setAttribute("d", d);
        hit.setAttribute("d", d);
        const sourceEndpoint = parts.sourceEndpoint;
        const targetEndpoint = parts.targetEndpoint;
        sourceEndpoint?.setAttribute("cx", `${round(start.x)}`);
        sourceEndpoint?.setAttribute("cy", `${round(start.y)}`);
        targetEndpoint?.setAttribute("cx", `${round(end.x)}`);
        targetEndpoint?.setAttribute("cy", `${round(end.y)}`);

        const label = parts.label;
        positionPathLabel(path, label);
    });

    state.addHandleElements.forEach(placeholder => {
        const source = state.ports.get(portKey(placeholder.dataset.sourceNode, placeholder.dataset.sourcePort));
        const parts = addHandleParts.get(placeholder) ?? refreshAddHandleParts(placeholder);
        const path = parts.path;
        if (!source || !path) {
            parts.hasRoute = false;
            placeholder.style.display = "none";
            return;
        }

        if (placeholder.style.display) placeholder.style.display = "";
        const start = state.portCenters.get(source);
        const targetX = number(placeholder.dataset.targetX);
        const targetY = number(placeholder.dataset.targetY);
        const placement = source.dataset.placement;
        const targetPlacement = oppositePlacement(placement);
        if (!routeChanged(parts, start.x, start.y, targetX, targetY, placement, targetPlacement)) {
            resizeLabelBackground(parts.label);
            return;
        }
        path.setAttribute("d", edgePath(start.x, start.y, targetX, targetY, placement, targetPlacement));
        positionPathLabel(path, parts.label);
    });
}

function routeChanged(parts, x1, y1, x2, y2, from, to) {
    if (parts.hasRoute && parts.x1 === x1 && parts.y1 === y1 && parts.x2 === x2 && parts.y2 === y2 &&
        parts.from === from && parts.to === to) return false;
    parts.x1 = x1;
    parts.y1 = y1;
    parts.x2 = x2;
    parts.y2 = y2;
    parts.from = from;
    parts.to = to;
    parts.hasRoute = true;
    return true;
}

function portKey(nodeId, portId) {
    return `${nodeId ?? ""}\u0000${portId ?? ""}`;
}

function readEdgePortCenter(state, port, rootRect) {
    let center = state.portCenters.get(port);
    if (!center) {
        center = { x: 0, y: 0, frame: -1 };
        state.portCenters.set(port, center);
    }
    if (center.frame !== state.geometryFrame) {
        portCenterInGraph(state, port, rootRect, center);
        center.frame = state.geometryFrame;
    }
}

function portCenterInGraph(state, port, rootRect = state.root.getBoundingClientRect(), result = {}) {
    const rect = port.getBoundingClientRect();
    result.x = ((rect.left + rect.width / 2) - rootRect.left - state.panX) / state.zoom;
    result.y = ((rect.top + rect.height / 2) - rootRect.top - state.panY) / state.zoom;
    return result;
}

function findPort(state, nodeId, portId) {
    return state.ports.get(portKey(nodeId, portId)) ?? null;
}

function updatePortCapacities(state) {
    state.ports.forEach(port => {
        const atCapacity = !portAvailable(state, port, null);
        port.dataset.atCapacity = atCapacity ? "true" : "false";
        if (atCapacity) {
            port.setAttribute("aria-description", portCapacityMessage(port));
        } else {
            port.removeAttribute("aria-description");
        }
    });
}

function portAvailable(state, port, excludedEdgeId) {
    if (!port || port.dataset.disabled === "true") {
        return false;
    }

    const maximum = Number.parseInt(port.dataset.maxConnections, 10);
    if (!Number.isFinite(maximum)) {
        return true;
    }

    const nodeId = port.dataset.nodeId;
    const portId = port.dataset.portId;
    const endpoint = port.dataset.portType === "source" ? "source" : "target";
    let count = state.connectionCounts.get(connectionCountKey(endpoint, nodeId, portId)) ?? 0;
    const excludedEdge = excludedEdgeId ? state.edgeElementsById.get(excludedEdgeId) : null;
    if (excludedEdge && excludedEdge.dataset[`${endpoint}Node`] === nodeId && excludedEdge.dataset[`${endpoint}Port`] === portId) {
        count--;
    }
    return count < maximum;
}

function connectionCountKey(endpoint, nodeId, portId) {
    return `${endpoint}\u0000${portKey(nodeId, portId)}`;
}

function incrementConnectionCount(counts, endpoint, nodeId, portId) {
    const key = connectionCountKey(endpoint, nodeId, portId);
    counts.set(key, (counts.get(key) ?? 0) + 1);
}

function portCapacityMessage(port) {
    if (!port) {
        return "That connection endpoint is unavailable.";
    }

    const label = port.getAttribute("aria-label") || "This port";
    return `${label} has reached its connection limit.`;
}

function rejectInteraction(state, message) {
    state.dotNetRef.invokeMethodAsync("InvokeInteractionRejected", message).catch(console.error);
}

function positionPathLabel(path, label) {
    if (!label || !path.getAttribute("d")) {
        return;
    }

    const middle = path.getPointAtLength(path.getTotalLength() / 2);
    label.setAttribute("transform", `translate(${round(middle.x)} ${round(middle.y)})`);

    resizeLabelBackground(label);
}

function resizeLabelBackground(label) {
    if (!label) return;
    const text = label.querySelector("[data-edge-label-text]");
    const background = label.querySelector("[data-edge-label-background]");
    if (text && background) {
        const measuredWidth = typeof text.getComputedTextLength === "function" ? text.getComputedTextLength() : 0;
        const width = Math.max(30, measuredWidth > 0 ? measuredWidth + 16 : text.textContent.trim().length * 6.8 + 16);
        background.setAttribute("x", `${-width / 2}`);
        background.setAttribute("width", `${width}`);
    }
}

function focusEdgeLabelEditor(state) {
    const input = state.root.querySelector("[data-edge-label-input]");
    if (!input || input.dataset.editorFocused === "true") {
        return;
    }

    input.dataset.editorFocused = "true";
    requestAnimationFrame(() => {
        if (!state.destroyed && input.isConnected) {
            input.focus({ preventScroll: true });
            input.select();
        }
    });
}

function clientToGraph(state, clientX, clientY) {
    const rect = state.root.getBoundingClientRect();
    return {
        x: (clientX - rect.left - state.panX) / state.zoom,
        y: (clientY - rect.top - state.panY) / state.zoom
    };
}

// Edge routing is synchronous and does not expose these scratch points.
const routePoints = Array.from({ length: 6 }, () => ({ x: 0, y: 0 }));
const cleanedRoutePoints = [];
const routeTop = { x: 0, y: -1 }, routeRight = { x: 1, y: 0 };
const routeLeft = { x: -1, y: 0 }, routeBottom = { x: 0, y: 1 };
function setRoutePoint(index, x, y) {
    const point = routePoints[index];
    point.x = x;
    point.y = y;
    return point;
}

function edgePath(x1, y1, x2, y2, sourcePlacement, targetPlacement) {
    const source = direction(sourcePlacement);
    const target = direction(targetPlacement);
    const distance = Math.hypot(x2 - x1, y2 - y1);
    const preferredLead = clamp(distance * 0.12, 24, 48);
    const placementsOppose = source.x === -target.x && source.y === -target.y;
    const forwardDistance = (x2 - x1) * source.x + (y2 - y1) * source.y;
    const lead = placementsOppose && forwardDistance > 0
        ? Math.min(preferredLead, forwardDistance / 3)
        : preferredLead;
    const startLead = setRoutePoint(1, x1 + source.x * lead, y1 + source.y * lead);
    const endLead = setRoutePoint(4, x2 + target.x * lead, y2 + target.y * lead);
    setRoutePoint(0, x1, y1);
    let count = 2;

    const sourceIsHorizontal = source.x !== 0;
    const targetIsHorizontal = target.x !== 0;

    if (sourceIsHorizontal === targetIsHorizontal) {
        if (sourceIsHorizontal) {
            const targetIsAhead = (endLead.x - startLead.x) * source.x > 0;
            if (targetIsAhead) {
                const middleX = (startLead.x + endLead.x) / 2;
                setRoutePoint(count++, middleX, startLead.y);
                setRoutePoint(count++, middleX, endLead.y);
            } else {
                const side = y2 === y1 ? 1 : Math.sign(y2 - y1);
                const middleY = y1 + side * Math.max(72, lead * 1.5);
                setRoutePoint(count++, startLead.x, middleY);
                setRoutePoint(count++, endLead.x, middleY);
            }
        } else {
            const targetIsAhead = (endLead.y - startLead.y) * source.y > 0;
            if (targetIsAhead) {
                const middleY = (startLead.y + endLead.y) / 2;
                setRoutePoint(count++, startLead.x, middleY);
                setRoutePoint(count++, endLead.x, middleY);
            } else {
                const side = x2 === x1 ? 1 : Math.sign(x2 - x1);
                const middleX = x1 + side * Math.max(72, lead * 1.5);
                setRoutePoint(count++, middleX, startLead.y);
                setRoutePoint(count++, middleX, endLead.y);
            }
        }
    } else {
        setRoutePoint(count++, endLead.x, startLead.y);
    }

    setRoutePoint(count++, endLead.x, endLead.y);
    setRoutePoint(count++, x2, y2);
    return roundedOrthogonalPath(routePoints, count, 12);
}

function roundedOrthogonalPath(points, count, requestedRadius) {
    const cleaned = cleanedRoutePoints;
    cleaned.length = 0;
    for (let index = 0; index < count; index++) {
        const point = points[index];
        const previous = cleaned[cleaned.length - 1];
        if (!previous || previous.x !== point.x || previous.y !== point.y) {
            cleaned.push(point);
        }
    }

    for (let index = cleaned.length - 2; index > 0; index--) {
        const previous = cleaned[index - 1];
        const current = cleaned[index];
        const next = cleaned[index + 1];
        const continuesVertically = previous.x === current.x && current.x === next.x &&
            (current.y - previous.y) * (next.y - current.y) > 0;
        const continuesHorizontally = previous.y === current.y && current.y === next.y &&
            (current.x - previous.x) * (next.x - current.x) > 0;
        if (continuesVertically || continuesHorizontally) {
            for (let nextIndex = index + 1; nextIndex < cleaned.length; nextIndex++) cleaned[nextIndex - 1] = cleaned[nextIndex];
            cleaned.length--;
        }
    }

    if (cleaned.length < 2) {
        return "";
    }

    let path = `M ${round(cleaned[0].x)} ${round(cleaned[0].y)}`;

    for (let index = 1; index < cleaned.length - 1; index++) {
        const previous = cleaned[index - 1];
        const current = cleaned[index];
        const next = cleaned[index + 1];
        const incomingLength = Math.hypot(current.x - previous.x, current.y - previous.y);
        const outgoingLength = Math.hypot(next.x - current.x, next.y - current.y);
        const radius = Math.min(requestedRadius, incomingLength / 2, outgoingLength / 2);
        const beforeX = current.x + (previous.x - current.x) / incomingLength * radius;
        const beforeY = current.y + (previous.y - current.y) / incomingLength * radius;
        const afterX = current.x + (next.x - current.x) / outgoingLength * radius;
        const afterY = current.y + (next.y - current.y) / outgoingLength * radius;
        path += ` L ${round(beforeX)} ${round(beforeY)} Q ${round(current.x)} ${round(current.y)} ${round(afterX)} ${round(afterY)}`;
    }

    const end = cleaned[cleaned.length - 1];
    return `${path} L ${round(end.x)} ${round(end.y)}`;
}

function direction(placement) {
    if (placement === "top") return routeTop;
    if (placement === "right") return routeRight;
    if (placement === "left") return routeLeft;
    return routeBottom;
}

function oppositePlacement(placement) {
    if (placement === "top") return "bottom";
    if (placement === "right") return "left";
    if (placement === "left") return "right";
    return "top";
}

function normalizeOptions(options) {
    const get = (camel, pascal, fallback) => options[camel] ?? options[pascal] ?? fallback;
    const minZoom = Math.max(0.01, finiteNumber(get("minZoom", "MinZoom", 0.35), 0.35));
    const maxZoom = Math.max(minZoom, finiteNumber(get("maxZoom", "MaxZoom", 2), 2));
    return {
        draggableNodes: get("draggableNodes", "DraggableNodes", true),
        panEnabled: get("panEnabled", "PanEnabled", true),
        marqueeSelectionEnabled: get("marqueeSelectionEnabled", "MarqueeSelectionEnabled", true),
        zoomEnabled: get("zoomEnabled", "ZoomEnabled", true),
        connectionsEnabled: get("connectionsEnabled", "ConnectionsEnabled", true),
        deleteKeyEnabled: get("deleteKeyEnabled", "DeleteKeyEnabled", true),
        commandShortcutsEnabled: get("commandShortcutsEnabled", "CommandShortcutsEnabled", true),
        inlineEdgeLabelEditingEnabled: get("inlineEdgeLabelEditingEnabled", "InlineEdgeLabelEditingEnabled", true),
        minZoom,
        maxZoom,
        initialZoom: finiteNumber(get("initialZoom", "InitialZoom", 1), 1),
        initialX: finiteNumber(get("initialX", "InitialX", 0), 0),
        initialY: finiteNumber(get("initialY", "InitialY", 0), 0),
        gridSize: Math.max(1, finiteNumber(get("gridSize", "GridSize", 16), 16)),
        snapToGrid: get("snapToGrid", "SnapToGrid", false),
        fitViewOnInitialize: get("fitViewOnInitialize", "FitViewOnInitialize", false)
    };
}

function finiteNumber(value, fallback) {
    const parsed = Number(value);
    return Number.isFinite(parsed) ? parsed : fallback;
}

function number(value) {
    const parsed = Number.parseFloat(value);
    return Number.isFinite(parsed) ? parsed : 0;
}

function round(value) {
    return Math.round(value * 1000) / 1000;
}

function clamp(value, minimum, maximum) {
    return Math.max(minimum, Math.min(maximum, value));
}

export function loadLayout(key) {
    try {
        const positions = JSON.parse(localStorage.getItem(key));
        if (!positions || typeof positions !== "object" || Array.isArray(positions)) return {};
        return Object.fromEntries(Object.entries(positions).filter(([, point]) =>
            Array.isArray(point) && point.length === 2 && point.every(Number.isFinite)));
    } catch {
        return {};
    }
}

export function saveLayout(key, changes) {
    const positions = Object.assign(Object.create(null), loadLayout(key));
    for (const { nodeId, x, y } of changes) {
        if (Number.isFinite(x) && Number.isFinite(y)) positions[nodeId] = [x, y];
    }
    try {
        localStorage.setItem(key, JSON.stringify(positions));
    } catch {
        // The component keeps the current layout when browser storage is unavailable.
    }
}
