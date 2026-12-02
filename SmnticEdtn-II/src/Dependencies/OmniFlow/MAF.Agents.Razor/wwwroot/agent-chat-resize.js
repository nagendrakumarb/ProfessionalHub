const MIN_WIDTH = 360;
const MAX_WIDTH = 900;
const STORAGE_KEY = "professionalhub-agent-chat-width";

const states = new WeakMap();

export function attach(drawer, handle) {
    if (!drawer || !handle || states.has(handle)) return;

    const desktop = window.matchMedia("(min-width: 641px)");
    let stored = 0;
    try { stored = Number(localStorage.getItem(STORAGE_KEY)); } catch { /* Resizing remains available when browser storage is disabled. */ }
    if (Number.isFinite(stored) && stored >= MIN_WIDTH && stored <= MAX_WIDTH)
        drawer.style.setProperty("--agent-chat-width", `${stored}px`);
    updateAria(drawer, handle);

    let drag = null;
    const pointerMove = event => {
        if (!drag || event.pointerId !== drag.pointerId) return;
        setWidth(drawer, handle, drag.width + drag.x - event.clientX);
    };
    const pointerUp = event => {
        if (!drag || event.pointerId !== drag.pointerId) return;
        drag = null;
        handle.releasePointerCapture?.(event.pointerId);
        document.body.style.removeProperty("cursor");
        document.body.style.removeProperty("user-select");
    };
    const pointerDown = event => {
        if (!desktop.matches || event.button !== 0) return;
        event.preventDefault();
        drag = { pointerId: event.pointerId, x: event.clientX, width: drawer.getBoundingClientRect().width };
        handle.setPointerCapture?.(event.pointerId);
        document.body.style.cursor = "ew-resize";
        document.body.style.userSelect = "none";
    };
    const keyDown = event => {
        const current = drawer.getBoundingClientRect().width;
        if (event.key === "ArrowLeft") setWidth(drawer, handle, current + 32);
        else if (event.key === "ArrowRight") setWidth(drawer, handle, current - 32);
        else if (event.key === "Home") setWidth(drawer, handle, MIN_WIDTH);
        else if (event.key === "End") setWidth(drawer, handle, maxWidth());
        else return;
        event.preventDefault();
    };

    handle.addEventListener("pointerdown", pointerDown);
    handle.addEventListener("pointermove", pointerMove);
    handle.addEventListener("pointerup", pointerUp);
    handle.addEventListener("pointercancel", pointerUp);
    handle.addEventListener("keydown", keyDown);
    states.set(handle, { pointerDown, pointerMove, pointerUp, keyDown });
}

export function detach(drawer, handle) {
    const state = states.get(handle);
    if (!state) return;
    handle.removeEventListener("pointerdown", state.pointerDown);
    handle.removeEventListener("pointermove", state.pointerMove);
    handle.removeEventListener("pointerup", state.pointerUp);
    handle.removeEventListener("pointercancel", state.pointerUp);
    handle.removeEventListener("keydown", state.keyDown);
    states.delete(handle);
}

function maxWidth() {
    return Math.min(MAX_WIDTH, Math.floor(window.innerWidth * 0.7));
}

function setWidth(drawer, handle, requested) {
    const width = Math.max(Math.min(MIN_WIDTH, window.innerWidth), Math.min(maxWidth(), requested));
    drawer.style.setProperty("--agent-chat-width", `${width}px`);
    handle.setAttribute("aria-valuenow", String(Math.round(width)));
    try { localStorage.setItem(STORAGE_KEY, String(Math.round(width))); } catch { /* Keep the current width for this visit. */ }
}

function updateAria(drawer, handle) {
    handle.setAttribute("aria-valuemin", String(Math.min(MIN_WIDTH, window.innerWidth)));
    handle.setAttribute("aria-valuemax", String(maxWidth()));
    handle.setAttribute("aria-valuenow", String(Math.round(drawer.getBoundingClientRect().width)));
}
