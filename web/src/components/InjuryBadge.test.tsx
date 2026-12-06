import { describe, expect, it } from "vitest";
import { render, screen } from "@testing-library/react";
import { parentOrThrow } from "@/test/dom";
import { InjuryBadge } from "./InjuryBadge";

// Labels for every code are pinned by lib/injury.test.ts against the shared fixture.
describe("InjuryBadge", () => {
  it("renders nothing for a healthy player", () => {
    const { container } = render(<InjuryBadge status={null} />);
    expect(container).toBeEmptyDOMElement();
  });

  it("renders nothing for an unrecognised code instead of crashing", () => {
    const { container } = render(<InjuryBadge status="XYZ" />);
    expect(container).toBeEmptyDOMElement();
  });

  it("shows the code, with the full status as hover title and screen-reader text", () => {
    render(<InjuryBadge status="IR" />);
    const spoken = screen.getByText("Injury: Injured reserve");
    expect(spoken).toHaveClass("sr-only");
    const badge = parentOrThrow(spoken);
    expect(badge).toHaveAttribute("title", "Injured reserve");
    expect(screen.getByText("IR")).toBeVisible();
    expect(badge).not.toHaveAttribute("role");
    expect(badge).not.toHaveAttribute("aria-label");
  });

  it("gives warn and serious statuses different tones", () => {
    render(
      <>
        <InjuryBadge status="Q" />
        <InjuryBadge status="D" />
        <InjuryBadge status="O" />
        <InjuryBadge status="IR" />
      </>,
    );
    const tone = (label: string) =>
      parentOrThrow(screen.getByText(`Injury: ${label}`)).className;
    expect(tone("Questionable")).toBe(tone("Doubtful"));
    expect(tone("Out")).toBe(tone("Injured reserve"));
    expect(tone("Questionable")).not.toBe(tone("Out"));
  });
});
