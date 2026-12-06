// Deliberate type-aware violation for type-aware.test.js; only type information shows the
// call returns a promise. Excluded from `npm run lint` and the tsc build.
async function load(): Promise<number> {
  return 1;
}

export function start(): void {
  load();
}
