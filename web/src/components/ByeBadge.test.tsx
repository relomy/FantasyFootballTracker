import { describe, expect, it } from "vitest";
import { render, screen } from "@testing-library/react";
import { parentOrThrow } from "@/test/dom";
import { BYE_REASON_LABEL } from "@/lib/byeReasons";
import { ByeBadge } from "./ByeBadge";
import { InjuryBadge } from "./InjuryBadge";

const tone = (text: string) => parentOrThrow(screen.getByText(text)).className;

describe("ByeBadge", () => {
  const yes = { state: "known", value: true } as const;
  const no = { state: "known", value: false } as const;

  it.each([undefined, null, no])(
    "renders nothing when byeThisWeek is %j",
    (v) => {
      const { container } = render(<ByeBadge byeThisWeek={v} />);
      expect(container).toBeEmptyDOMElement();
    },
  );

  it("shows a neutral ? with the reason label as tooltip when unknown", () => {
    render(
      <ByeBadge byeThisWeek={{ state: "unknown", reason: "readFailed" }} />,
    );
    const spoken = screen.getByText(
      `Bye week couldn't be checked: ${BYE_REASON_LABEL.readFailed}`,
    );
    expect(parentOrThrow(spoken)).toHaveAttribute("title", spoken.textContent);
    expect(screen.getByText("?")).toBeVisible();
    expect(screen.queryByText("BYE")).toBeNull();
  });

  it("shows BYE, spelled out as hover title and screen-reader text", () => {
    render(<ByeBadge byeThisWeek={yes} />);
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
        <ByeBadge byeThisWeek={yes} />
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
