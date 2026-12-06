import { describe, expect, it } from "vitest";
import { render, screen } from "@testing-library/react";
import { parentOrThrow } from "@/test/dom";
import { ByeBadge } from "./ByeBadge";
import { InjuryBadge } from "./InjuryBadge";

const tone = (text: string) => parentOrThrow(screen.getByText(text)).className;

describe("ByeBadge", () => {
  it.each([undefined, false])("renders nothing when byeThisWeek is %s", (v) => {
    const { container } = render(<ByeBadge byeThisWeek={v} />);
    expect(container).toBeEmptyDOMElement();
  });

  it("shows BYE, spelled out as hover title and screen-reader text", () => {
    render(<ByeBadge byeThisWeek />);
    const spoken = screen.getByText("Bye week: no game this week");
    expect(spoken).toHaveClass("sr-only");
    expect(parentOrThrow(spoken)).toHaveAttribute(
      "title",
      "Bye week: no game this week",
    );
    expect(screen.getByText("BYE")).toBeVisible();
  });

  it("has the warn tone of the warn injury badges", () => {
    render(
      <>
        <ByeBadge byeThisWeek />
        <InjuryBadge status="Q" />
        <InjuryBadge status="O" />
      </>,
    );
    expect(tone("Bye week: no game this week")).toBe(
      tone("Injury: Questionable"),
    );
    expect(tone("Bye week: no game this week")).not.toBe(tone("Injury: Out"));
  });
});
