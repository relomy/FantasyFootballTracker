// The plain JavaScript counterpart of floating-promise.ts, for type-aware.test.js.
async function load() {
  return 1;
}

export function start() {
  load();
}
