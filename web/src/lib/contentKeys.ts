/**
 * Pairs each item with a React key built from its content, for lists whose items carry no id.
 * Repeats of the same content are numbered in order ("a", "a#2"), so sibling keys stay unique
 * and an item keeps its key when unrelated items are added or removed before it.
 */
export function withContentKeys<T>(
  items: readonly T[],
  keyOf: (item: T) => string,
): { key: string; item: T }[] {
  const seen = new Map<string, number>();
  return items.map((item) => {
    const base = keyOf(item);
    const count = (seen.get(base) ?? 0) + 1;
    seen.set(base, count);
    return { key: count === 1 ? base : `${base}#${count}`, item };
  });
}
