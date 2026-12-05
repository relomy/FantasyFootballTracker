import { describe, expect, it } from "vitest";
import { render, screen } from "@testing-library/react";
import { InjuryBadge } from "./InjuryBadge";

// Expected labels come from the agreed vocabulary (GLOSSARY.md "Injury status").
describe("InjuryBadge", () => {
  it("renders nothing for a healthy player", () => {
    const { container } = render(<InjuryBadge status={null} />);
    expect(container).toBeEmptyDOMElement();
  });

  it("renders nothing for an unrecognised code instead of crashing", () => {
    const { container } = render(<InjuryBadge status="XYZ" />);
    expect(container).toBeEmptyDOMElement();
  });

  it.each([
    ["Q", "Questionable"],
    ["D", "Doubtful"],
    ["O", "Out"],
    ["IR", "Injured reserve"],
    ["PUP", "Physically unable to perform"],
    ["SUS", "Suspended"],
    ["NA", "Not active"],
    ["DNR", "Did not report"],
    ["COV", "COVID-19 list"],
  ])("shows %s with the full status as its label and title", (code, label) => {
    render(<InjuryBadge status={code} />);
    const badge = screen.getByRole("img", { name: `Injury: ${label}` });
    expect(badge).toHaveTextContent(code);
    expect(badge).toHaveAttribute("title", label);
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
      screen.getByRole("img", { name: `Injury: ${label}` }).className;
    expect(tone("Questionable")).toBe(tone("Doubtful"));
    expect(tone("Out")).toBe(tone("Injured reserve"));
    expect(tone("Questionable")).not.toBe(tone("Out"));
  });
});
