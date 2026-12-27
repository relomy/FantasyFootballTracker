import { useEffect, useLayoutEffect, useRef, useState } from "react";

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
    const close = (e: KeyboardEvent) => {
      if (e.key !== "Escape") return;
      row.current?.focus();
      setChosen(null);
    };
    window.addEventListener("keydown", close);
    return () => window.removeEventListener("keydown", close);
  }, [chosen]);
  return [chosen, choose] as const;
}
