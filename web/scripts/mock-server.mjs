// Starts `vite --mode mock` (the mock-data UI, see docs/TESTING.md "Browser checks") on a port and
// resolves once it answers. Shared by capture-ui.mjs and pr-screens.mjs.
import { spawn } from "node:child_process";
import path from "node:path";
import { fileURLToPath } from "node:url";

const webDir = path.join(path.dirname(fileURLToPath(import.meta.url)), "..");

const isUp = (base) =>
  fetch(base).then(
    (r) => r.ok,
    () => false,
  );

async function waitForServer(base, hasExited, attemptsLeft) {
  if (hasExited())
    throw new Error("the mock dev server exited before it was up");
  if (await isUp(base)) return;
  if (attemptsLeft <= 0)
    throw new Error(`the mock dev server did not answer at ${base}`);
  // The poll interval between readiness checks, not a startup sleep.
  await new Promise((resolve) => setTimeout(resolve, 300));
  await waitForServer(base, hasExited, attemptsLeft - 1);
}

/** Resolves `{ base, stop }`; throws if the server exits or never answers. */
export async function startMockServer(port) {
  const base = `http://localhost:${port}`;
  const viteBin = path.join(webDir, "node_modules", "vite", "bin", "vite.js");
  const server = spawn(
    process.execPath,
    [viteBin, "--mode", "mock", "--port", String(port), "--strictPort"],
    { cwd: webDir, stdio: "inherit" },
  );
  let exited = false;
  server.on("exit", () => {
    exited = true;
  });
  try {
    await waitForServer(base, () => exited, 100);
  } catch (error) {
    server.kill();
    throw error;
  }
  return { base, stop: () => server.kill() };
}
