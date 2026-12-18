// State follows the DOM node lifetime, including when a component changes masks.
const digitMasks = new WeakMap();
const onlyDigits = value => value.replace(/[^0-9]/g, "");

function applyDigitMask(input) {
    const { mask, slots } = digitMasks.get(input);
    const raw = onlyDigits(input.value);
    const before = onlyDigits(input.value.slice(0, input.selectionStart)).length;
    let formatted = "", count = 0, caret = 0;
    const complete = raw.length >= slots;
    for (const token of mask) {
        if (count === raw.length && !complete) break;
        formatted += token === "#" ? raw[count++] : token;
        if (count <= before) caret = formatted.length;
    }
    input.value = formatted;
    input.setSelectionRange(caret, caret);
}

export function registerDigitMask(input, mask) {
    if (!digitMasks.has(input)) {
        input.addEventListener("beforeinput", event => {
            if (input.selectionStart !== input.selectionEnd) return;
            let start = input.selectionStart, end = start;
            if (event.inputType === "deleteContentBackward") {
                while (start > 0 && !/[0-9]/.test(input.value[start - 1])) start--;
                if (start !== end) input.setSelectionRange(Math.max(0, start - 1), end);
            } else if (event.inputType === "deleteContentForward") {
                while (end < input.value.length && !/[0-9]/.test(input.value[end])) end++;
                if (start !== end) input.setSelectionRange(start, Math.min(input.value.length, end + 1));
            }
        });
        input.addEventListener("input", () => applyDigitMask(input));
    }
    digitMasks.set(input, { mask, slots: mask.split("#").length - 1 });
}

export function getSelection(input) {
    if (!input || typeof input.selectionStart !== "number" || typeof input.selectionEnd !== "number") {
        return null;
    }

    return {
        start: input.selectionStart,
        end: input.selectionEnd,
        value: input.value
    };
}

export function restoreSelection(input, start, end, value) {
    if (!input || document.activeElement !== input || typeof input.setSelectionRange !== "function") {
        return;
    }

    if (typeof value === "string" && input.value !== value) {
        return;
    }

    const length = input.value.length;
    const safeStart = Math.max(0, Math.min(start, length));
    const safeEnd = Math.max(safeStart, Math.min(end, length));

    input.setSelectionRange(safeStart, safeEnd);
}

const comboboxKeyHandlers = new WeakMap();
const comboboxObservers = new WeakMap();

export function registerComboboxKeys(input) {
    if (!input || comboboxKeyHandlers.has(input)) return;

    const onKeyDown = event => {
        // Blazor's key event does not expose composition state. Keep IME confirmation
        // away from selection handlers, without interfering with the native input.
        if (event.isComposing || event.keyCode === 229) {
            event.stopPropagation();
            return;
        }
        if (input.disabled || input.readOnly || event.altKey || event.ctrlKey || event.metaKey) return;

        const open = input.getAttribute("aria-expanded") === "true";
        const key = event.key;
        if (((key === "ArrowDown" || key === "ArrowUp") && (open || input.tagName !== "TEXTAREA")) ||
            (open && (key === "Home" || key === "End" || key === "Enter" || key === "Escape")) ||
            (key === "Backspace" && input.value === "" && input.getAttribute("data-combobox-multiple") === "true")) {
            event.preventDefault();
        }
    };

    const observer = new MutationObserver(() => {
        const id = input.getAttribute("aria-activedescendant");
        const option = id && document.getElementById(id);
        if (option && input.getAttribute("aria-expanded") === "true") option.scrollIntoView({ block: "nearest", inline: "nearest" });
    });
    observer.observe(input, { attributes: true, attributeFilter: ["aria-activedescendant", "aria-expanded"] });
    comboboxObservers.set(input, observer);
    comboboxKeyHandlers.set(input, onKeyDown);
    input.addEventListener("keydown", onKeyDown);
}

export function unregisterComboboxKeys(input) {
    comboboxObservers.get(input)?.disconnect();
    comboboxObservers.delete(input);
    const handler = input && comboboxKeyHandlers.get(input);
    if (!handler) return;
    input.removeEventListener("keydown", handler);
    comboboxKeyHandlers.delete(input);
}

export function registerTagInputKeys(input, delimiters) {
    if (!input) return;
    unregisterComboboxKeys(input);
    const delimiterKeys = new Set(delimiters);
    const onKeyDown = event => {
        if (event.isComposing || event.keyCode === 229) {
            event.stopPropagation();
            return;
        }
        if (input.disabled || input.readOnly || event.altKey || event.ctrlKey || event.metaKey) return;
        const key = event.key;
        const open = input.getAttribute("aria-expanded") === "true";
        if (key === "Enter" || delimiterKeys.has(key) ||
            (open && (key === "ArrowUp" || key === "ArrowDown")) ||
            (input.value === "" && (key === "Backspace" || key === "Delete" || key === "ArrowLeft" || key === "ArrowRight" || key === "Home" || key === "End")))
            event.preventDefault();
    };
    comboboxKeyHandlers.set(input, onKeyDown);
    input.addEventListener("keydown", onKeyDown);
}

export function registerNavigationKeys(element, keys) {
    if (!element) return;
    unregisterComboboxKeys(element);
    const navigationKeys = new Set(keys);
    const onKeyDown = event => {
        if (!event.isComposing && !event.altKey && !event.ctrlKey && !event.metaKey && navigationKeys.has(event.key))
            event.preventDefault();
    };
    comboboxKeyHandlers.set(element, onKeyDown);
    element.addEventListener("keydown", onKeyDown);
}

export function submitOtp(input, original, sanitized) {
    if (!input?.form || input.disabled || input.readOnly) return;
    if (input.value !== original && input.value !== sanitized) return;
    input.value = sanitized;
    input.form.requestSubmit();
}
