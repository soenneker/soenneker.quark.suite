const { initialize: observe, destroy: stopObserving } = await import(new URL(import.meta.url).pathname.endsWith(".min.js") ? "./scrollrevealinterop.min.js" : "./scrollrevealinterop.js");

// Chart rows reveal once; CSS sequences the bars, markers, and values.
export function initialize(element) {
  observe(element, {
    once: true,
    threshold: 0.15,
    rootMargin: "0px 0px -24px 0px"
  });
}

export function destroy(element) {
  stopObserving(element);
  element?.removeAttribute("data-scroll-reveal-state");
}

const charts = new Map();

export function updateRows(chartId, added, removed) {
  let chart = charts.get(chartId);
  if (!chart && added) {
    const onEntries = entries => {
      if (charts.get(chartId) !== chart) return;
      for (const entry of entries) {
        if (entry.isIntersecting && entry.target.getAttribute("data-scroll-reveal-state") === "hidden") {
          entry.target.setAttribute("data-scroll-reveal-state", "visible");
          chart.observer.unobserve(entry.target);
        }
      }
    };
    const observer = typeof IntersectionObserver === "function" ? new IntersectionObserver(onEntries,
      { threshold: 0.15, rootMargin: "0px 0px -24px 0px" }) : null;
    chart = { observer, onEntries, rows: new Map() };
    charts.set(chartId, chart);
  }
  if (!chart) return;
  // A removed Blazor element reference can already resolve to null in the browser.
  for (const id in removed) {
    const row = chart.rows.get(id);
    if (!row) continue;
    chart.observer?.unobserve(row);
    row.removeAttribute("data-scroll-reveal-state");
    chart.rows.delete(id);
  }
  if (removed && added && chart.observer) chart.onEntries(chart.observer.takeRecords());
  for (const id in added) {
    const row = added[id];
    if (!row || chart.rows.has(id)) continue;
    row.setAttribute("data-scroll-reveal-state", chart.observer ? "hidden" : "visible");
    chart.rows.set(id, row);
    chart.observer?.observe(row);
  }
  if (!chart.rows.size) {
    chart.observer?.disconnect();
    charts.delete(chartId);
  }
}
