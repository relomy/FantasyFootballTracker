import { useEffect, useLayoutEffect, useRef, useState } from "react";

// Closes whichever list has a row open, so a screen never has two.
let closeOpen: (() => void) | null = null;

/**
 * Which row or cell has its details open; choosing it again, or Escape, closes it. The chosen one
 * keeps its place on screen and keeps focus as details open and close above it.
 */
export function useChosenRow() {
  const [chosen, setChosen] = useState<string | null>(null);
  const row = useRef<HTMLElement | null>(null);
  const top = useRef<number | null>(null);
  const choose = (id: string, button: HTMLElement) => {
    row.current = button;
    top.current = button.getBoundingClientRect().top;
    // Safari does not focus a clicked button.
    button.focus({ preventScroll: true });
    if (chosen !== id) closeOpen?.();
    setChosen((was) => (was === id ? null : id));
  };
  useLayoutEffect(() => {
    if (top.current === null || !row.current) return;
    const moved = row.current.getBoundingClientRect().top - top.current;
    top.current = null;
    if (moved) window.scrollBy(0, moved);
  }, [chosen]);
  useEffect(() => {
    if (!chosen) return;
    const shut = () => setChosen(null);
    closeOpen = shut;
    const onKey = (e: KeyboardEvent) => {
      // A menu that took the Escape for itself says so.
      if (e.key !== "Escape" || e.defaultPrevented) return;
      row.current?.focus();
      shut();
    };
    window.addEventListener("keydown", onKey);
    return () => {
      window.removeEventListener("keydown", onKey);
      if (closeOpen === shut) closeOpen = null;
    };
  }, [chosen]);
  return [chosen, choose] as const;
}
