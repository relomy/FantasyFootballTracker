import { expect, it } from "vitest";
import { jsonField } from "./jsonField";

it("reads a field of a parsed object", () => {
  expect(jsonField(JSON.parse('{"a":"x","b":null}'), "a")).toBe("x");
  expect(jsonField(JSON.parse('{"a":"x","b":null}'), "b")).toBeNull();
});

it.each([
  ["a missing field", { a: 1 }],
  ["null", null],
  ["a string", "a"],
  ["a number", 7],
  ["undefined", undefined],
])("is undefined for %s", (_case, value) => {
  expect(jsonField(value, "b")).toBeUndefined();
});

it("ignores inherited properties, which parsed JSON never has", () => {
  expect(jsonField({}, "toString")).toBeUndefined();
});
