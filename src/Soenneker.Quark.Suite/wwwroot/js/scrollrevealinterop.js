const instances = new WeakMap();

export function initialize(element, options, callback) {
  destroy(element);

  if (!element) {
    return;
  }

  const show = () => {
    if (element.getAttribute("data-scroll-reveal-state") === "visible") return;
    element.setAttribute("data-scroll-reveal-state", "visible");
    callback?.invokeMethodAsync("NotifyReveal").catch(error => {
      if (element.isConnected) console.error("ScrollReveal callback failed.", error);
    });
  };
  const hide = () => element.setAttribute("data-scroll-reveal-state", "hidden");

  if (options?.disabled === true || !("IntersectionObserver" in window)) {
    element.removeAttribute("data-scroll-reveal-state");
    show();
    return;
  }

  hide();

  const observer = new IntersectionObserver((entries) => {
    if (!instances.has(element) || instances.get(element).observer !== observer) return;
    const entry = entries[entries.length - 1];

    if (entry.isIntersecting) {
      show();

      if (options?.once !== false) {
        observer.unobserve(element);
      }
    } else if (options?.once === false) {
      hide();
    }
  }, {
    threshold: Number.isFinite(options?.threshold) ? options.threshold : 0.15,
    rootMargin: options?.rootMargin || "0px 0px -10% 0px"
  });

  observer.observe(element);
  instances.set(element, {
    observer,
    dispose: () => {
      observer.disconnect();
      element.removeAttribute("data-scroll-reveal-state");
    }
  });
}

export function destroy(element) {
  const instance = instances.get(element);

  if (!instance) {
    return;
  }

  instance.dispose();
  instances.delete(element);
}
