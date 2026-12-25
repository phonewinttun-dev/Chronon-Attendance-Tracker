// The modules table needs about this much room before attendance and actions fit without scrolling.
export function prefersTable() {
    return window.matchMedia('(min-width: 1280px)').matches;
}
