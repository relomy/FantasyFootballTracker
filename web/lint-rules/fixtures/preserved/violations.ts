// Deliberate violations for preserved.test.js. Excluded from `npm run lint` and the tsc build.
type Entry = { ownedByMe: boolean };

export const readsOwnedByMe = (entry: Entry): boolean => entry.ownedByMe;
export const assertsNonNull = (text?: string): number => text!.length;
export const casts = (value: unknown): string => value as string;
