// Touch targets (#162; docs/design-system.md "Touch targets"). jsdom has no layout, so this pins
// the coarse-pointer rule in tailwind.css and checks each shared primitive renders an element the
// rule's selectors reach. Rendered sizes are checked in a browser; see the design-system doc.
import { readFileSync } from "node:fs";
import { render, screen } from "@testing-library/react";
import { MemoryRouter } from "react-router-dom";
import { assert, beforeEach, describe, expect, it, vi } from "vitest";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Select, SelectTrigger, SelectValue } from "@/components/ui/select";
import ThemeToggle from "@/components/ThemeToggle";
import PrimaryNav from "@/components/shell/PrimaryNav";
import { SegmentedControl } from "@/features/market/SegmentedControl";
import { LeagueChips } from "@/features/market/LeagueChips";
import { TeamPicker } from "@/features/my-team/TeamPicker";

const css = readFileSync("src/styles/tailwind.css", "utf8");

/** The body of the `@media (pointer: coarse)` block, matched by brace depth. */
function coarseBlock(): string {
  const start = css.indexOf("@media (pointer: coarse) {");
  assert.isAtLeast(
    start,
    0,
    "tailwind.css has no @media (pointer: coarse) block",
  );
  const open = css.indexOf("{", start);
  let depth = 0;
  for (let i = open; i < css.length; i++) {
    if (css[i] === "{") depth++;
    if (css[i] === "}" && --depth === 0) return css.slice(open + 1, i);
  }
  throw new Error("unterminated @media (pointer: coarse) block");
}

/** The selector of the rule that holds `marker`, and that rule's text up to its first `}`. */
function ruleWith(marker: string): { selector: string; body: string } {
  const block = coarseBlock();
  const at = block.indexOf(marker);
  assert.isAtLeast(at, 0, `coarse block has no rule with ${marker}`);
  const open = block.lastIndexOf("{", at);
  // The selector starts after the previous rule's `}` or comment's `*/`, or at the block start.
  const selectorStart = Math.max(
    block.lastIndexOf("}", open) + 1,
    block.lastIndexOf("*/", open) + 2,
    0,
  );
  const selector = block
    .slice(selectorStart, open)
    .trim()
    .replace(/\s+/g, " ")
    .replace(/\( /g, "(")
    .replace(/ \)/g, ")");
  return { selector, body: block.slice(open, block.indexOf("}", at)) };
}

const hitBox = ruleWith("&::after");
const field = ruleWith("min-height: 44px;");

const reached = (el: Element) =>
  el.matches(hitBox.selector) || el.matches(field.selector);

beforeEach(() => {
  vi.stubGlobal(
    "matchMedia",
    vi.fn().mockReturnValue({
      matches: false,
      addEventListener: vi.fn(),
      removeEventListener: vi.fn(),
    }),
  );
});

describe("coarse-pointer touch-target rule", () => {
  it("grows a centred ::after hit box to at least 44×44px", () => {
    expect(hitBox.body).toMatch(/position: relative;/);
    expect(hitBox.body).toMatch(/content: "";/);
    expect(hitBox.body).toMatch(/position: absolute;/);
    // Half of 44px either side of the centre: -6px on each edge of a 32px control, 0 from 44px up.
    expect(hitBox.body).toMatch(/inset: min\(0px, 50% - 22px\);/);
  });

  it("gives text fields, which cannot hold ::after, a 44px minimum height", () => {
    expect(field.body).toMatch(/min-height: 44px;/);
  });

  it("leaves links inside running text alone", () => {
    render(
      <p>
        See <a href="/x">this player</a>
      </p>,
    );
    expect(screen.getByRole("link").matches(hitBox.selector)).toBe(false);
  });
});

describe("shared primitives are reached by the touch-target rule", () => {
  it.each(["default", "sm", "lg", "icon"] as const)(
    "Button size %s",
    (size) => {
      render(<Button size={size}>Go</Button>);
      expect(screen.getByRole("button").matches(hitBox.selector)).toBe(true);
    },
  );

  it("Button rendered as a link", () => {
    render(
      <Button asChild>
        <a href="/x">Go</a>
      </Button>,
    );
    expect(screen.getByRole("link").matches(hitBox.selector)).toBe(true);
  });

  it("Input", () => {
    render(<Input aria-label="Find" />);
    expect(screen.getByRole("textbox").matches(field.selector)).toBe(true);
  });

  it("SelectTrigger", () => {
    render(
      <Select value="a">
        <SelectTrigger aria-label="Pick">
          <SelectValue />
        </SelectTrigger>
      </Select>,
    );
    expect(screen.getByRole("combobox").matches(hitBox.selector)).toBe(true);
  });

  it("TeamPicker's native select", () => {
    render(<TeamPicker teams={[]} value={null} onChange={() => {}} />);
    expect(screen.getByRole("combobox").matches(field.selector)).toBe(true);
  });

  it("ThemeToggle options", () => {
    render(<ThemeToggle />);
    const radios = screen.getAllByRole("radio");
    expect(radios).toHaveLength(3);
    for (const r of radios) expect(reached(r)).toBe(true);
  });

  it("PrimaryNav links", () => {
    render(
      <MemoryRouter>
        <PrimaryNav />
      </MemoryRouter>,
    );
    for (const a of screen.getAllByRole("link"))
      expect(a.matches(hitBox.selector)).toBe(true);
  });

  it("SegmentedControl and LeagueChips buttons", () => {
    render(
      <>
        <SegmentedControl
          label="View"
          value="a"
          onChange={() => {}}
          options={[
            { value: "a", label: "A" },
            { value: "b", label: "B" },
          ]}
        />
        <LeagueChips
          leagues={[]}
          meta={{}}
          selected={null}
          onSelect={() => {}}
        />
      </>,
    );
    for (const b of screen.getAllByRole("button"))
      expect(b.matches(hitBox.selector)).toBe(true);
  });
});
