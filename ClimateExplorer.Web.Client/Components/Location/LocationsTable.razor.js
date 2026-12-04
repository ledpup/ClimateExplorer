// The breakpoint below which LocationsTable.razor.css hides the "Has anomaly" and "Has trend" checkboxes
export function isSmallScreen() {
    return window.matchMedia("(max-width: 767px)").matches;
}
