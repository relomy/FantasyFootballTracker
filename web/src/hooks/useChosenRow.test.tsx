import { describe, expect, it, vi } from "vitest";
import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import ThemeToggle from "@/components/ThemeToggle";
import { useChosenRow } from "./useChosenRow";

function List({ name }: { name: string }) {
  const [chosen, choose] = useChosenRow();
  return (
    <button
      type="button"
      aria-expanded={chosen === name}
      onClick={(e) => choose(name, e.currentTarget)}
    >
      {name}
    </button>
  );
}

const row = (name: string) => screen.getByRole("button", { name });
const isOpen = (name: string) =>
  row(name).getAttribute("aria-expanded") === "true";

describe("useChosenRow", () => {
  it("keeps one row open across lists, and Escape returns to it", async () => {
    render(
      <>
        <List name="Ann" />
        <List name="Bo" />
      </>,
    );
    await userEvent.click(row("Ann"));
    await userEvent.click(row("Bo"));
    expect([isOpen("Ann"), isOpen("Bo")]).toEqual([false, true]);
    await userEvent.tab({ shift: true });
    await userEvent.keyboard("{Escape}");
    expect(isOpen("Bo")).toBe(false);
    expect(row("Bo")).toHaveFocus();
  });

  it("leaves the row open when Escape closes the theme menu", async () => {
    vi.stubGlobal("matchMedia", () => ({
      matches: false,
      addEventListener() {},
      removeEventListener() {},
    }));
    render(
      <>
        <List name="Ann" />
        <ThemeToggle />
      </>,
    );
    await userEvent.click(row("Ann"));
    await userEvent.click(row("Theme"));
    await userEvent.keyboard("{Escape}");
    expect(row("Theme")).toHaveAttribute("aria-expanded", "false");
    expect(isOpen("Ann")).toBe(true);
    await userEvent.keyboard("{Escape}");
    expect(isOpen("Ann")).toBe(false);
  });
});
