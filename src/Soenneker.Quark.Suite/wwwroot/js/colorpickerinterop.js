const registrations = new WeakMap();

export async function pickColor() {
  if (!("EyeDropper" in window)) {
    return null;
  }

  try {
    const result = await new window.EyeDropper().open();
    return result?.sRGBHex ?? null;
  } catch (error) {
    if (error?.name === "AbortError") {
      return null;
    }

    throw error;
  }
}

export function registerCanvas(root, dotNetRef, disabled) {
  if (!root?.querySelector) {
    return false;
  }

  unregisterCanvas(root);

  if (disabled) {
    return true;
  }

  let detachCanvas = null;
  let currentCanvas = null;

  const attachCanvas = () => {
    const canvas = root.closest?.("[data-slot='color-picker-canvas']") ?? root.querySelector("[data-slot='color-picker-canvas']");

    if (canvas === currentCanvas) {
      return;
    }

    detachCanvas?.();
    currentCanvas = canvas;
    detachCanvas = canvas ? wireCanvas(canvas, dotNetRef) : null;
  };

  attachCanvas();

  const observer = new MutationObserver(attachCanvas);
  observer.observe(root, { childList: true, subtree: true });
  registrations.set(root, {
    dispose: () => {
      observer.disconnect();
      detachCanvas?.();
    }
  });
  return true;
}

export function unregisterCanvas(root) {
  const registration = registrations.get(root);

  if (!registration) {
    return;
  }

  registration.dispose();
  registrations.delete(root);
}

function wireCanvas(canvas, dotNetRef) {

  let dragging = false;
  let pointerId = null;
  let hasValue = false;
  let saturation = 0;
  let lightness = 0;
  let frame = 0;
  let suppressClick = false;
  const pendingPointers = [];
  let pendingPointerCount = 0;

  const renderThumb = () => {
    frame = 0;
    if (pendingPointerCount) {
      const rect = canvas.getBoundingClientRect();
      // Keep the latest in-bounds sample, including when a later event leaves the canvas.
      for (let i = pendingPointerCount - 3; i >= 0; i -= 3) {
        if (applyPointer(pendingPointers[i], pendingPointers[i + 1], pendingPointers[i + 2], rect)) break;
      }
      pendingPointerCount = 0;
    }
    const hue = Number.parseFloat(canvas.getAttribute("data-hue") || "0");
    const alpha = Number.parseFloat(canvas.getAttribute("data-alpha") || "1");
    const thumb = canvas.querySelector("[data-slot='color-picker-thumb']");
    if (thumb) {
      thumb.style.left = `clamp(0.5rem, ${saturation}%, calc(100% - 0.5rem))`;
      thumb.style.top = `clamp(0.5rem, ${100 - lightness}%, calc(100% - 0.5rem))`;
      thumb.style.background = `hsl(${hue} ${saturation}% ${lightness}% / ${alpha})`;
    }
  };

  const applyPointer = (clientX, clientY, requireInside, rect) => {

    if (!rect.width || !rect.height) {
      return;
    }

    const inside =
      clientX >= rect.left &&
      clientX <= rect.right &&
      clientY >= rect.top &&
      clientY <= rect.bottom;

    if (requireInside && !inside) {
      return;
    }

    saturation = clamp(((clientX - rect.left) / rect.width) * 100, 0, 100);
    lightness = clamp(100 - (((clientY - rect.top) / rect.height) * 100), 0, 100);
    hasValue = true;
    return true;
  };

  const updateFromEvent = (event, requireInside = false) => {
    pendingPointers[pendingPointerCount++] = event.clientX;
    pendingPointers[pendingPointerCount++] = event.clientY;
    pendingPointers[pendingPointerCount++] = requireInside;
    if (!frame) {
      frame = requestAnimationFrame(renderThumb);
    }
  };

  const pointerDown = event => {
    if (dragging || event.isPrimary === false || (event.button !== undefined && event.button !== 0)) {
      return;
    }

    dragging = true;
    hasValue = false;
    pointerId = event.pointerId;
    suppressClick = true;
    canvas.setPointerCapture?.(pointerId);
    event.preventDefault();
    updateFromEvent(event);
  };

  const pointerMove = event => {
    if (!dragging || event.pointerId !== pointerId) {
      return;
    }

    event.preventDefault();
    updateFromEvent(event, true);
  };

  const stopDragging = event => {
    if (!dragging || event.pointerId !== pointerId) {
      return;
    }

    dragging = false;
    if (canvas.hasPointerCapture?.(pointerId)) {
      canvas.releasePointerCapture(pointerId);
    }
    pointerId = null;
    event.preventDefault();

    if (frame) {
      cancelAnimationFrame(frame);
      renderThumb();
    }
    if (hasValue) {
      dotNetRef.invokeMethodAsync("SetCanvasColor", saturation, lightness);
    }
  };

  const click = event => {
    if (suppressClick) {
      suppressClick = false;
      event.preventDefault();
      event.stopPropagation();
    }
  };

  // Keep one tab stop in the palette. Enter and Space retain the native button behavior.
  const keyDown = event => {
    const cell = event.target.closest?.("[data-slot='color-picker-canvas-cell']");
    if (!cell || event.altKey || event.ctrlKey || event.metaKey) return;
    const cells = canvas.querySelectorAll("[data-slot='color-picker-canvas-cell']");
    const index = Array.prototype.indexOf.call(cells, cell);
    const columns = 11;
    const rowStart = index - index % columns;
    let next;
    switch (event.key) {
      case "ArrowLeft": next = Math.max(rowStart, index - 1); break;
      case "ArrowRight": next = Math.min(rowStart + columns - 1, index + 1); break;
      case "ArrowUp": next = Math.max(index % columns, index - columns); break;
      case "ArrowDown": next = Math.min(cells.length - columns + index % columns, index + columns); break;
      case "Home": next = rowStart; break;
      case "End": next = rowStart + columns - 1; break;
      default: return;
    }
    event.preventDefault();
    cell.tabIndex = -1;
    cells[next].tabIndex = 0;
    cells[next].focus();
  };

  canvas.addEventListener("keydown", keyDown);
  canvas.addEventListener("pointerdown", pointerDown);
  canvas.addEventListener("pointermove", pointerMove);
  canvas.addEventListener("pointerup", stopDragging);
  canvas.addEventListener("pointercancel", stopDragging);
  canvas.addEventListener("lostpointercapture", stopDragging);
  canvas.addEventListener("click", click, true);
  return () => {
    cancelAnimationFrame(frame);
    frame = 0;
    dragging = false;
    if (canvas.hasPointerCapture?.(pointerId)) {
      canvas.releasePointerCapture(pointerId);
    }
    pointerId = null;
    canvas.removeEventListener("keydown", keyDown);
    canvas.removeEventListener("pointerdown", pointerDown);
    canvas.removeEventListener("pointermove", pointerMove);
    canvas.removeEventListener("pointerup", stopDragging);
    canvas.removeEventListener("pointercancel", stopDragging);
    canvas.removeEventListener("lostpointercapture", stopDragging);
    canvas.removeEventListener("click", click, true);
  };
}

function clamp(value, min, max) {
  return Math.min(max, Math.max(min, value));
}
