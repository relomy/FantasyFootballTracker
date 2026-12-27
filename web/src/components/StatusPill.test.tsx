import { describe, expect, it } from "vitest";
import { render, screen } from "@testing-library/react";
import { StatusPill } from "./StatusPill";
import { DERIVED_NOTE } from "@/lib/crossReference";

describe("StatusPill", () => {
  it("shows the label and marks it as derived via title", () => {
    render(
      <StatusPill
        status={{ label: "Trending up", tone: "added", derived: true }}
      />,
    );
    expect(screen.getByText("Trending up")).toHaveAttribute(
      "title",
      DERIVED_NOTE,
    );
  });
});
