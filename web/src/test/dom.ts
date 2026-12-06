/**
 * The nearest `tag` ancestor of `element` (or `element` itself), for scoping queries to a row or
 * section. Throws, naming the tag and the element's text, when there is none.
 */
export function closestOrThrow<K extends keyof HTMLElementTagNameMap>(
  element: Element,
  tag: K,
): HTMLElementTagNameMap[K] {
  const found = element.closest(tag);
  if (found === null) {
    throw new Error(`No <${tag}> encloses "${element.textContent ?? ""}"`);
  }
  return found;
}

/** The parent element of `element`. Throws, naming the element's text, when it has none. */
export function parentOrThrow(element: Element): HTMLElement {
  const parent = element.parentElement;
  if (parent === null) {
    throw new Error(`"${element.textContent ?? ""}" has no parent element`);
  }
  return parent;
}
