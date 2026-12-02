const visibilityObservers = new WeakMap();

export function unobserveVisibility(container) {
    visibilityObservers.get(container)?.disconnect();
    visibilityObservers.delete(container);
}

export function observeVisibility(container, receiver) {
    unobserveVisibility(container);
    if (!container?.isConnected) return;
    const notify = () => {
        unobserveVisibility(container);
        if (container.isConnected) receiver.invokeMethodAsync("OnCodeEditorVisible").catch(() => {});
    };
    if (typeof IntersectionObserver === "undefined") {
        notify();
        return;
    }
    const observer = new IntersectionObserver(entries => {
        if (visibilityObservers.get(container) !== observer) return;
        if (entries.some(entry => entry.isIntersecting)) notify();
    });
    visibilityObservers.set(container, observer);
    observer.observe(container);
}

const { register: registerFileDrop, unregister: unregisterFileDrop } = await import(new URL(import.meta.url).pathname.endsWith(".min.js") ? "./filedropinterop.min.js" : "./filedropinterop.js");
const editors = new WeakMap();
const pendingEditors = new WeakMap();
const activeEditors = new Set();
let configured = false;
let configuration = null;
let monacoModule = null;
let monacoPromise = null;
let domObserver = null;
let themesDefined = false;
const workerObjectUrls = new Map();

function toAbsoluteUrl(url, parameterName) {
    if (typeof url !== 'string' || url.trim().length === 0) {
        throw new Error(`${parameterName} must be a non-empty string.`);
    }

    return new URL(url, document.baseURI).href;
}

function normalizeWorkerUrls(workerUrls) {
    const urls = workerUrls || {};
    const editor = toAbsoluteUrl(urls.editor, 'workerUrls.editor');

    return {
        editor,
        json: toAbsoluteUrl(urls.json || editor, 'workerUrls.json'),
        css: toAbsoluteUrl(urls.css || editor, 'workerUrls.css'),
        html: toAbsoluteUrl(urls.html || editor, 'workerUrls.html'),
        typescript: toAbsoluteUrl(urls.typescript || editor, 'workerUrls.typescript')
    };
}

function getWorkerKey(label) {
    switch ((label || '').toLowerCase()) {
        case 'json':
            return 'json';
        case 'css':
        case 'less':
        case 'scss':
            return 'css';
        case 'handlebars':
        case 'html':
        case 'razor':
            return 'html';
        case 'javascript':
        case 'typescript':
            return 'typescript';
        default:
            return 'editor';
    }
}

function createWorkerBootstrapUrl(workerUrl) {
    const url = toAbsoluteUrl(workerUrl, 'workerUrl');

    if (globalThis.location) {
        const worker = new URL(url);

        if (worker.origin === globalThis.location.origin) {
            return url;
        }
    }

    let objectUrl = workerObjectUrls.get(url);

    if (!objectUrl) {
        const source = `import ${JSON.stringify(url)};`;
        objectUrl = URL.createObjectURL(new Blob([source], { type: 'text/javascript' }));
        workerObjectUrls.set(url, objectUrl);
    }

    return objectUrl;
}

function configureWorkers(workerUrls) {
    const normalizedWorkerUrls = normalizeWorkerUrls(workerUrls);
    const previousEnvironment = globalThis.MonacoEnvironment || {};

    globalThis.MonacoEnvironment = {
        ...previousEnvironment,
        globalAPI: true,
        getWorker: undefined,
        getWorkerUrl: (_moduleId, label) => {
            const key = getWorkerKey(label);
            return createWorkerBootstrapUrl(normalizedWorkerUrls[key] || normalizedWorkerUrls.editor);
        }
    };

    return normalizedWorkerUrls;
}

function removeEditorState(state) {
    if (!state) {
        return;
    }

    activeEditors.delete(state);

    if (state.container) {
        editors.delete(state.container);
    }

    state.container = null;

    if (activeEditors.size === 0 && domObserver) {
        domObserver.disconnect();
        domObserver = null;
    }
}

function getEditorState(container) {
    const state = editors.get(container);

    if (!state) {
        throw new Error('Editor not found for container');
    }

    return state;
}

function getEditor(container) {
    return getEditorState(container).editor;
}

function disposeEditorState(state) {
    if (!state) {
        return;
    }

    if (state.contentChangeDisposable) {
        state.contentChangeDisposable.dispose();
        state.contentChangeDisposable = null;
    }

    if (state.valueChangeDisposable) {
        state.valueChangeDisposable.dispose();
        state.valueChangeDisposable = null;
    }

    removeFileDropState(state);

    if (state.editor) {
        const model = state.editor.getModel();
        state.editor.dispose();
        state.editor = null;

        if (state.ownsModel && model) {
            model.dispose();
        }
    }
}

function cleanupDetachedEditors() {
    for (const state of activeEditors) {
        if (!state.container || !state.container.isConnected) {
            disposeEditorState(state);
            removeEditorState(state);
        }
    }
}

function ensureDomObserver() {
    if (domObserver || typeof MutationObserver === 'undefined' || !document?.body) {
        return;
    }

    domObserver = new MutationObserver(() => {
        cleanupDetachedEditors();
    });

    domObserver.observe(document.body, {
        childList: true,
        subtree: true
    });
}

function ensureThemesDefined() {
    const monaco = monacoModule || globalThis.monaco;

    if (themesDefined || !monaco?.editor) {
        return;
    }

    const lightThemeName = String.fromCharCode(113, 117, 97, 114, 107, 76, 105, 103, 104, 116);

    monaco.editor.defineTheme(lightThemeName, {
        base: 'vs',
        inherit: true,
        rules: [
            { token: 'attribute.name', foreground: 'B91C1C' },
            { token: 'metatag.content.html', foreground: 'B91C1C' },
            { token: 'string.sql', foreground: 'B91C1C' }
        ],
        colors: {
            'editor.background': '#f5f5f5',
            'editorGutter.background': '#f5f5f5',
            'editorLineNumber.foreground': '#686868',
            'editorLineNumber.activeForeground': '#171717',
            'editorIndentGuide.background1': '#d4d4d4',
            'editorIndentGuide.activeBackground1': '#a3a3a3'
        }
    });

    themesDefined = true;
}

async function ensureMonacoLoaded() {
    if (!configured || !configuration) {
        throw new Error('Monaco not configured. Call ensureConfigured first.');
    }

    if (!monacoPromise) {
        monacoPromise = import(configuration.moduleUrl)
            .then((module) => {
                monacoModule = globalThis.monaco?.editor ? globalThis.monaco : module;
                globalThis.monaco = monacoModule;
                ensureThemesDefined();
                return monacoModule;
            })
            .catch((error) => {
                monacoPromise = null;
                throw error;
            });
    }

    return monacoPromise;
}

export function ensureConfigured(moduleUrl, workerUrls) {
    const normalizedModuleUrl = toAbsoluteUrl(moduleUrl, 'moduleUrl');

    if (configured) {
        if (configuration?.moduleUrl !== normalizedModuleUrl) {
            throw new Error('Monaco is already configured with a different module URL.');
        }

        return;
    }

    configuration = {
        moduleUrl: normalizedModuleUrl,
        workerUrls: configureWorkers(workerUrls)
    };
    configured = true;
}

export async function createEditor(container, optionsJson) {
    const options = optionsJson ? JSON.parse(optionsJson) : {};

    if (!configured) {
        throw new Error('Monaco not configured. Call ensureConfigured first.');
    }

    if (!container || !container.isConnected) {
        return;
    }

    const request = {};
    pendingEditors.set(container, request);
    let monaco;
    try {
        monaco = await ensureMonacoLoaded();
    } catch (error) {
        if (pendingEditors.get(container) === request) {
            pendingEditors.delete(container);
        }
        throw error;
    }

    if (pendingEditors.get(container) !== request) {
        return;
    }
    pendingEditors.delete(container);
    if (!container.isConnected) return;
    ensureThemesDefined();
    cleanupDetachedEditors();

    const existingState = editors.get(container);

    if (existingState) {
        disposeEditorState(existingState);
        removeEditorState(existingState);
    }

    const editor = monaco.editor.create(container, options);
    const state = {
        container,
        editor,
        contentChangeDisposable: null,
        valueChangeDisposable: null,
        fileDropCleanup: null,
        pendingDropPosition: null,
        ownsModel: !options.model
    };

    editors.set(container, state);
    activeEditors.add(state);
    ensureDomObserver();
}

export function setValue(container, value) {
    getEditor(container).setValue(value || '');
}

export function getValue(container) {
    return getEditor(container).getValue();
}

export async function updateEditorOptions(container, readOnly, wordWrap, minimap, autoHeight, minLines, maxLines, ariaLabel) {
    const state = editors.get(container);
    if (!state?.editor) return;
    state.editor.updateOptions({ readOnly: !!readOnly, wordWrap: wordWrap ? 'on' : 'off', minimap: { enabled: !!minimap }, ariaLabel: ariaLabel || 'Code editor' });
    if (autoHeight) {
        if (!state.autoHeight) state.heightBeforeAuto = container.style.height;
        state.autoHeight = true;
        await addContentChangeListener(container, minLines, maxLines);
    } else if (state.autoHeight) {
        state.contentChangeDisposable?.dispose();
        state.contentChangeDisposable = null;
        state.autoHeight = false;
        container.style.height = state.heightBeforeAuto || '';
        state.editor.layout();
    }
}

export async function setLanguage(container, language) {
    const monaco = await ensureMonacoLoaded();
    const editor = getEditor(container);
    const model = editor.getModel();

    if (model) {
        monaco.editor.setModelLanguage(model, language);
    }
}

export async function setTheme(theme) {
    const monaco = await ensureMonacoLoaded();
    ensureThemesDefined();
    monaco.editor.setTheme(theme);
}

export function disposeEditor(container) {
    pendingEditors.delete(container);
    const state = editors.get(container);

    if (state) {
        disposeEditorState(state);
        removeEditorState(state);
    }
}

// Re-measures the editor after the container becomes visible or changes size (e.g. parent was display:none).
export function layoutEditor(container) {
    const state = editors.get(container);

    if (!state?.editor) return;

    state.editor.layout();
}

export async function updateContentHeight(container, minLines, maxLines) {
    const monaco = await ensureMonacoLoaded();
    const state = editors.get(container);
    if (!state?.editor) return;
    applyContentHeight(state, monaco, minLines, maxLines);
}

function applyContentHeight(state, monaco, minLines, maxLines) {
    const { editor, container } = state;
    const model = editor.getModel();

    if (!model) return;

    const lineCount = model.getLineCount();
    const lineHeight = editor.getOption(monaco.editor.EditorOption.lineHeight);
    const effectiveLines = Math.max(minLines || 1, Math.min(maxLines || lineCount, lineCount));
    const contentHeight = effectiveLines * lineHeight;
    const totalHeight = contentHeight + 20;

    const height = totalHeight + 'px';
    if (container.style.height !== height) {
        container.style.height = height;
        editor.layout();
    }
}

export async function addContentChangeListener(container, minLines, maxLines) {
    const state = getEditorState(container);
    const editor = state.editor;
    const model = editor.getModel();

    if (!model) return;

    const monaco = await ensureMonacoLoaded();
    if (editors.get(container) !== state || !state.editor) return;

    state.contentChangeDisposable?.dispose();
    applyContentHeight(state, monaco, minLines, maxLines);

    state.contentChangeDisposable = model.onDidChangeContent(() => {
        applyContentHeight(state, monaco, minLines, maxLines);
    });
}

export function registerContentChangedCallback(container, dotNetRef) {
    const state = getEditorState(container);

    state.valueChangeDisposable?.dispose();
    state.valueChangeDisposable = state.editor.onDidChangeModelContent(() => {
        dotNetRef.invokeMethodAsync('OnCodeEditorTextChanged', state.editor.getValue());
    });
}

function removeFileDropState(state) {
    if (state?.fileDropCleanup) {
        state.fileDropCleanup();
        state.fileDropCleanup = null;
    }

    if (state)
        state.pendingDropPosition = null;
}

export function configureFileDrop(container, dropZone, inputId) {
    const state = getEditorState(container);
    removeFileDropState(state);

    if (!dropZone) return;
    const overlay = dropZone.querySelector('[data-code-editor-drop-overlay]');
    registerFileDrop(dropZone, inputId, {
        onActive: active => {
            dropZone.dataset.fileDropActive = active ? 'true' : 'false';
            if (overlay) overlay.hidden = !active;
        },
        beforeDrop: event => {
            state.pendingDropPosition = state.editor.getTargetAtClientPoint(event.clientX, event.clientY)?.position
                ?? state.editor.getPosition();
        }
    });
    state.fileDropCleanup = () => unregisterFileDrop(dropZone);
}

export function removeFileDrop(container) {
    removeFileDropState(getEditorState(container));
}

export function insertTextAtDropPosition(container, text) {
    const state = getEditorState(container);
    const editor = state.editor;
    const model = editor.getModel();
    if (!model || !text) return;

    const position = state.pendingDropPosition ?? editor.getPosition() ?? model.getPositionAt(model.getValueLength());
    editor.executeEdits('code-editor-file-drop', [{
        range: {
            startLineNumber: position.lineNumber,
            startColumn: position.column,
            endLineNumber: position.lineNumber,
            endColumn: position.column
        },
        text,
        forceMoveMarkers: true
    }]);

    const offset = model.getOffsetAt(position) + text.length;
    const nextPosition = model.getPositionAt(offset);
    editor.setPosition(nextPosition);
    editor.revealPositionInCenterIfOutsideViewport(nextPosition);
    editor.focus();
    state.pendingDropPosition = null;
}
