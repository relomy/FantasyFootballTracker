import { expect, it } from "vitest";
import { withContentKeys } from "./contentKeys";

const keysOf = (items: string[]) =>
  withContentKeys(items, (s) => s).map((k) => k.key);

it("keys each item by its content and numbers repeats", () => {
  expect(keysOf(["a", "b", "a", "a"])).toEqual(["a", "b", "a#2", "a#3"]);
});

it("keeps an item's key when an unrelated item is inserted before it", () => {
  expect(keysOf(["x", "b"])[1]).toBe(keysOf(["b"])[0]);
});

it("returns the items in order", () => {
  const items = [{ id: 1 }, { id: 2 }];
  expect(
    withContentKeys(items, (i) => String(i.id)).map((k) => k.item),
  ).toEqual(items);
});
