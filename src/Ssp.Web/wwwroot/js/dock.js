// Gives the width and the height of an element in pixels. A splitter drag needs them to turn pixels into fractions.
export function size(element) {
    const rect = element.getBoundingClientRect();
    return [rect.width, rect.height];
}

// Gives the left, top, width and height of an element in pixels. A floating window needs them to turn pointer places into fractions.
export function bounds(element) {
    const rect = element.getBoundingClientRect();
    return [rect.left, rect.top, rect.width, rect.height];
}

// Sets drag data on a tab. Firefox starts no drag without it.
export function allowDrag(element) {
    // Blazor handles tab selection. Stop the browser from scrolling the strip at the same time.
    element.addEventListener("keydown", e => {
        if (e.altKey || e.shiftKey || e.ctrlKey || e.metaKey || !e.target.matches(".dock-tab")) return;
        if (["ArrowLeft", "ArrowRight", "Home", "End"].includes(e.key)) e.preventDefault();
        if (e.key === "Enter" && e.target.getAttribute("aria-selected") === "true") {
            e.preventDefault();
            document.getElementById(e.target.getAttribute("aria-controls"))?.focus();
        }
    });
    element.addEventListener("dragstart", e => {
        const tab = e.target.closest?.(".dock-tab");
        if (tab) {
            e.dataTransfer.setData("text/plain", tab.dataset.panel);
            e.dataTransfer.effectAllowed = "move";
        }
    });
}
