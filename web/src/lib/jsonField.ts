/** The value under `key` in parsed JSON `v`, or undefined when `v` is not an object or lacks it. */
export function jsonField(v: unknown, key: string): unknown {
  if (typeof v !== "object" || v === null) return undefined;
  return Object.getOwnPropertyDescriptor(v, key)?.value;
}
