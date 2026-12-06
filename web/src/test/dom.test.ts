import { describe, expect, it } from "vitest";
import { closestOrThrow, parentOrThrow } from "./dom";

function itemWithText(text: string): HTMLSpanElement {
  const list = document.createElement("ul");
  const item = document.createElement("li");
  const label = document.createElement("span");
  label.textContent = text;
  item.append(label);
  list.append(item);
  return label;
}

describe("closestOrThrow", () => {
  it("returns the nearest enclosing element with the tag", () => {
    const label = itemWithText("Jaylen Waddle");
    expect(closestOrThrow(label, "li").tagName).toBe("LI");
  });

  it("names the tag and the element's text when nothing encloses it", () => {
    const label = itemWithText("Jaylen Waddle");
    expect(() => closestOrThrow(label, "section")).toThrow(
      'No <section> encloses "Jaylen Waddle"',
    );
  });
});

describe("parentOrThrow", () => {
  it("returns the parent element", () => {
    const label = itemWithText("Claim Carl");
    expect(parentOrThrow(label).tagName).toBe("LI");
  });

  it("names the element's text when it has no parent", () => {
    const detached = document.createElement("span");
    detached.textContent = "Claim Carl";
    expect(() => parentOrThrow(detached)).toThrow(
      '"Claim Carl" has no parent element',
    );
  });
});
