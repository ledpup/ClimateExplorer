// Shows the longest of a Collapsible's three titles (full, compact, minimal) that fits on its header's line, by
// setting data-title-fit on .collapsible-title; Collapsible.razor.css shows the title it names. CSS can't tell
// whether text fits, so without this the title would follow the screen width alone: a phone would show the bare
// name ("Canberra") however short it is. Until this runs (and wherever it can't), the stylesheet's breakpoints
// choose the title.
//
// Loaded once from App.razor and run on the whole document, like tooltip.js, so it works during prerender and
// needs no per-component interop. It refits a title when its header changes size, when the title it shows changes
// size (the room beside it changing), when the title's text changes (a new location), and once web fonts and
// stylesheets have loaded.

const variants = ["full", "compact", "minimal"];

// What each title was last fitted to: its header's width and text. A document change that alters neither skips
// the refit, so the page's other updates don't lay every title out again. A change in size always refits: the
// title's room can change while the header's width and text stay the same, as when the deferred Font Awesome
// stylesheet gives the chevron beside it its width.
const fittedTo = new WeakMap();

// Watches each header and its three title spans. A refit that picks the same title leaves every size as it was,
// so it doesn't start another.
const resizeObserver = new ResizeObserver(entries => {
    const titles = new Set();

    for (const entry of entries) {
        const title = entry.target.classList.contains("collapsible-header")
            ? entry.target.querySelector(".collapsible-title")
            : entry.target.closest(".collapsible-title");

        if (title) {
            titles.add(title);
        }
    }

    for (const title of titles) {
        fit(title, true);
    }
});

const observed = new WeakSet();

function observe(element) {
    if (element && !observed.has(element)) {
        observed.add(element);
        resizeObserver.observe(element);
    }
}

let scanQueued = false;

// Whether a title's text fits its span: whether the span is as wide as it would be with no limit on its width. Both
// widths come from layout, rounded the same way. The text's own width (a Range around it) can't be used: on a phone
// with a fractional pixel ratio (Chrome on Android at 2.8125) it can come out a few thousandths of a pixel wider
// than a span that holds it without an ellipsis, so a title that fits was rejected. scrollWidth and clientWidth
// can't either: they're rounded to whole pixels, so text a fraction of a pixel too wide would pass and be drawn
// with an ellipsis.
function fits(span) {
    const width = span.getBoundingClientRect().width;
    const style = span.style.cssText;

    span.style.flex = "none";
    span.style.maxWidth = "none";
    span.style.width = "max-content";

    const unlimited = span.getBoundingClientRect().width;

    span.style.cssText = style;

    return unlimited <= width;
}

function fit(title, force = false) {
    const header = title.closest(".collapsible-header");

    if (!header || !title.isConnected) {
        return;
    }

    const spans = variants.map(x => title.querySelector(`:scope > .collapsible-title-${x}`));

    if (spans.some(x => !x)) {
        return;
    }

    // A Collapsible given only a Title shows the same text whatever the width: nothing to choose
    if (spans.every(x => x.textContent === spans[0].textContent)) {
        title.removeAttribute("data-title-fit");
        return;
    }

    // Not laid out (a hidden tab or side panel): fit it when its header gets a width
    if (header.clientWidth === 0) {
        return;
    }

    const signature = `${header.clientWidth}|${header.textContent}`;

    if (!force && fittedTo.get(title) === signature) {
        return;
    }

    // Try the longest first. Each try lays the header out again, so a title that only fits once the header's
    // other content (the Change location button) wraps onto the next line counts as fitting, as it would have
    // under the breakpoints.
    let chosen = "minimal";

    for (const [i, variant] of variants.entries()) {
        title.setAttribute("data-title-fit", variant);

        if (fits(spans[i])) {
            chosen = variant;
            break;
        }
    }

    title.setAttribute("data-title-fit", chosen);
    fittedTo.set(title, signature);
}

function scan() {
    scanQueued = false;

    for (const title of document.querySelectorAll(".collapsible-title")) {
        observe(title.closest(".collapsible-header"));

        for (const span of title.children) {
            observe(span);
        }

        fit(title);
    }
}

// Blazor replaces the prerendered markup when it starts, and writes a new location's titles into the same spans:
// either way the document changes, and the next frame refits whatever title moved on. Unchanged titles are skipped.
function queueScan() {
    if (!scanQueued) {
        scanQueued = true;
        requestAnimationFrame(scan);
    }
}

new MutationObserver(queueScan).observe(document.body, { childList: true, subtree: true, characterData: true });

function refitAll() {
    for (const title of document.querySelectorAll(".collapsible-title")) {
        fit(title, true);
    }
}

// Text measured in a fallback font can fit where the web font doesn't, or the other way round; and the deferred
// stylesheets (Font Awesome's icons) change the header's other content
document.fonts.ready.then(refitAll);
window.addEventListener("load", refitAll);

queueScan();
