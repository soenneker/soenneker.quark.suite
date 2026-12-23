const instances = new WeakMap();

export function initialize(element, options, dotNetRef) {
  destroy(element);

  if (!element) {
    return;
  }

  const dataAttribute = options?.dataAttribute || "scrollspy";
  const offset = Number.isFinite(options?.offset) ? options.offset : 0;
  const smooth = options?.smooth !== false;
  const history = options?.history !== false;
  const throttleTime = Number.isFinite(options?.throttleTime) ? options.throttleTime : 0;
  const anchorAttribute = `data-${dataAttribute}-anchor`;
  const offsetAttribute = `data-${dataAttribute}-offset`;
  const anchorSelector = `[${anchorAttribute}]`;
  let anchors = element.querySelectorAll(anchorSelector);
  const initialHash = window.location.hash.replace("#", "");
  let previousId = null;
  let timeout = 0;
  let frame = 0;
  let initialTimeout = 0;
  element.setAttribute("data-scrollspy-initialized", "true");

  const getScrollElement = () => {
    let target = options?.targetSelector ? document.querySelector(options.targetSelector) : document.documentElement;

    if (!target) {
      target = document.documentElement;
    }

    const viewport = target.querySelector?.('[data-slot="scroll-area-viewport"]');
    return viewport instanceof HTMLElement ? viewport : target;
  };

  const getScrollTop = (scrollElement) => {
    return scrollElement === document.documentElement || scrollElement === document.body
      ? window.scrollY || document.documentElement.scrollTop || 0
      : scrollElement.scrollTop;
  };

  const setActiveSection = (sectionId, force = false) => {
    if (!sectionId) {
      return;
    }

    if (!force && previousId === sectionId) {
      return;
    }

    anchors.forEach((anchor) => {
      const id = anchor.getAttribute(anchorAttribute)?.replace("#", "");

      if (id === sectionId) {
        anchor.setAttribute("data-active", "true");
        anchor.setAttribute("aria-current", "location");
      } else {
        anchor.removeAttribute("data-active");
        anchor.removeAttribute("aria-current");
      }
    });

    if (dotNetRef) {
      dotNetRef.invokeMethodAsync("HandleUpdate", sectionId);
    }

    if (history && (force || previousId !== sectionId)) {
      const url = new URL(window.location.href);
      url.hash = sectionId;
      window.history.replaceState({}, "", `${url.pathname}${url.search}${url.hash}`);
    }

    previousId = sectionId;
  };

  const getAnchorOffset = (anchor) => {
    const custom = anchor.getAttribute(offsetAttribute);
    const parsed = custom == null ? NaN : Number.parseInt(custom, 10);
    return Number.isFinite(parsed) ? parsed : offset;
  };

  const getSectionTop = (section, scrollElement) => {
    const top = section.getBoundingClientRect().top + getScrollTop(scrollElement);
    return scrollElement === document.documentElement || scrollElement === document.body
      ? top
      : top - scrollElement.getBoundingClientRect().top - scrollElement.clientTop;
  };

  const handleScroll = () => {
    anchors = element.querySelectorAll(anchorSelector);

    if (!anchors.length) {
      return;
    }

    const scrollElement = getScrollElement();
    const scrollTop = getScrollTop(scrollElement);
    const scrollHeight = scrollElement.scrollHeight || document.documentElement.scrollHeight;
    const clientHeight = scrollElement.clientHeight || window.innerHeight;
    if (scrollTop + clientHeight >= scrollHeight - 2) {
      setActiveSection(anchors[anchors.length - 1].getAttribute(anchorAttribute)?.replace("#", ""));
      return;
    }

    const viewport = scrollElement === document.documentElement || scrollElement === document.body;
    const containerTop = viewport ? 0 : scrollElement.getBoundingClientRect().top + scrollElement.clientTop;
    let activeIndex = 0;
    let minDelta = Number.POSITIVE_INFINITY;

    for (let index = 0; index < anchors.length; index++) {
      const anchor = anchors[index];
      const sectionId = anchor.getAttribute(anchorAttribute)?.replace("#", "");
      const section = sectionId ? document.getElementById(sectionId) : null;

      if (!section) {
        continue;
      }

      const customOffset = getAnchorOffset(anchor);
      const top = section.getBoundingClientRect().top + scrollTop - containerTop - customOffset;
      const delta = Math.abs(top - scrollTop);

      if (top <= scrollTop && delta < minDelta) {
        minDelta = delta;
        activeIndex = index;
      }
    }

    const sectionId = anchors[activeIndex]?.getAttribute(anchorAttribute)?.replace("#", "");
    setActiveSection(sectionId);
  };

  const runScroll = () => {
    timeout = 0;
    frame = 0;
    handleScroll();
  };
  const scheduleScroll = () => {
    if (throttleTime > 0) {
      if (timeout) {
        return;
      }

      timeout = window.setTimeout(runScroll, throttleTime);

      return;
    }

    if (frame) {
      return;
    }

    frame = window.requestAnimationFrame(runScroll);
  };

  const scrollToAnchor = (anchor, event) => {
    if (event) {
      event.preventDefault();

      if (initialTimeout) {
        window.clearTimeout(initialTimeout);
        initialTimeout = 0;
      }
    }

    const sectionId = anchor.getAttribute(anchorAttribute)?.replace("#", "");
    const section = sectionId ? document.getElementById(sectionId) : null;

    if (!section) {
      return;
    }

    const scrollElement = getScrollElement();
    const top = getSectionTop(section, scrollElement) - getAnchorOffset(anchor);

    if (scrollElement === document.documentElement || scrollElement === document.body) {
      window.scrollTo({ top, left: 0, behavior: smooth ? "smooth" : "auto" });
    } else {
      scrollElement.scrollTo({ top, left: 0, behavior: smooth ? "smooth" : "auto" });
    }

    setActiveSection(sectionId, true);
  };

  const handleClick = (event) => {
    if (event.defaultPrevented || event.button > 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
    const anchor = event.target?.closest?.(anchorSelector);

    if (!anchor || !element.contains(anchor)) {
      return;
    }

    scrollToAnchor(anchor, event);
  };

  const scrollToHashSection = () => {
    if (!initialHash) {
      return;
    }

    const escaped = window.CSS?.escape ? CSS.escape(initialHash) : initialHash.replace(/"/g, '\\"');
    const anchor = element.querySelector(`[data-${dataAttribute}-anchor="${escaped}"]`);

    if (anchor) {
      scrollToAnchor(anchor);
    }
  };

  window.addEventListener("scroll", scheduleScroll, true);
  window.addEventListener("resize", scheduleScroll);
  element.addEventListener("click", handleClick);

  initialTimeout = window.setTimeout(() => {
    initialTimeout = 0;
    scrollToHashSection();
    handleScroll();
  }, 100);

  instances.set(element, {
    dispose: () => {
      window.removeEventListener("scroll", scheduleScroll, true);
      window.removeEventListener("resize", scheduleScroll);
      window.clearTimeout(initialTimeout);

      if (timeout) {
        window.clearTimeout(timeout);
      }

      if (frame) {
        window.cancelAnimationFrame(frame);
      }

      element.removeEventListener("click", handleClick);
      element.removeAttribute("data-scrollspy-initialized");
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

export function scrollPageToTop(smooth) {
  const animate = smooth && !window.matchMedia("(prefers-reduced-motion: reduce)").matches;
  window.scrollTo({ top: 0, behavior: animate ? "smooth" : "instant" });
}

export function registerScrollProgress() {
  if (customElements.get("quark-scroll-progress")) return;

  customElements.define("quark-scroll-progress", class extends HTMLElement {
    connectedCallback() {
      this.observer = new ResizeObserver(this.update);
      this.observer.observe(document.body);
      this.observer.observe(document.documentElement);
      window.addEventListener("scroll", this.update, { passive: true });
      window.addEventListener("resize", this.update);
      this.update();
    }

    disconnectedCallback() {
      this.observer.disconnect();
      window.removeEventListener("scroll", this.update);
      window.removeEventListener("resize", this.update);
    }

    update = () => {
      const root = document.scrollingElement || document.documentElement;
      const range = root.scrollHeight - root.clientHeight;
      const fraction = range > 0 ? Math.max(0, Math.min(1, root.scrollTop / range)) : 0;
      this.hidden = fraction === 0;
      this.style.setProperty("--quark-scroll-remaining", 100 * (1 - fraction));
    };
  });
}
