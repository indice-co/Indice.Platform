/**
 * Pins the page to one colour scheme, so colour assertions do not depend on the light or dark preference of the machine
 * running them. Returns the undo.
 */
export function pinColourScheme(scheme: 'light' | 'dark'): () => void {
  const root = document.documentElement;
  const previous = root.style.colorScheme;
  root.style.colorScheme = scheme;
  return () => {
    root.style.colorScheme = previous;
  };
}

/** Resolves a CSS colour (a hex, a `var()`, a `light-dark()` pair) to the `rgb()` the browser uses for it inside `scope`. */
export function resolveColour(value: string, scope: Element = document.documentElement): string {
  const probe = document.createElement('span');
  probe.style.color = value;
  scope.appendChild(probe);
  const colour = getComputedStyle(probe).color;
  probe.remove();
  return colour;
}
