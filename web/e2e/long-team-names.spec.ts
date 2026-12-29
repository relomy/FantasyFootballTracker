// An ESPN team's name is its full ESPN name, which can run long. It wraps and is never cut off.
import type { Locator, Page } from "@playwright/test";
import { expect, expectNoHorizontalOverflow, test } from "./support";

// About 40 characters each, standing in for two of Office Gridiron's teams.
const MINE = "The Perpetually Rebuilding Marmot Cartel";
const THEIRS = "Extraordinarily Overcaffeinated Walruses";
const LONG = {
  "Cubicle Kings": MINE,
  "Break Room Ballers": THEIRS,
};
const WIDTHS = [360, 390, 768, 1280];

async function useLongNames(page: Page): Promise<void> {
  await page.route("**/api/**", async (route) => {
    const response = await route.fetch();
    let body = await response.text();
    for (const [short, long] of Object.entries(LONG))
      body = body.replaceAll(short, long);
    await route.fulfill({ response, body });
  });
}

/** Every line of the element lies on screen and inside every box that would clip it. */
function isCut(holder: Locator): Promise<boolean> {
  return holder.evaluate((element) => {
    const range = document.createRange();
    range.selectNodeContents(element);
    const lines = [...range.getClientRects()];
    if (lines.some((l) => l.left < -0.5 || l.right > window.innerWidth + 0.5))
      return true;
    for (let el: Element | null = element; el; el = el.parentElement) {
      const { overflowX, overflowY } = getComputedStyle(el);
      const box = el.getBoundingClientRect();
      const cutAcross = (l: DOMRect) =>
        l.left < box.left - 0.5 || l.right > box.right + 0.5;
      const cutDown = (l: DOMRect) =>
        l.top < box.top - 0.5 || l.bottom > box.bottom + 0.5;
      if (overflowX !== "visible" && lines.some(cutAcross)) return true;
      // The page itself scrolls down, so only an inner box can cut a line off.
      const inner = el !== document.documentElement && el !== document.body;
      if (inner && overflowY !== "visible" && lines.some(cutDown)) return true;
    }
    return false;
  });
}

/** Wherever the name shows in the scope it is whole, and the page does not scroll sideways. */
async function expectFullyShown(
  page: Page,
  scope: Locator,
  name: string,
): Promise<void> {
  const shown = scope.getByText(name).filter({ visible: true });
  await expect(shown).not.toHaveCount(0);
  const cut = await Promise.all((await shown.all()).map(isCut));
  expect(cut, `"${name}" is cut off`).not.toContain(true);
  await expectNoHorizontalOverflow(page);
}

for (const width of WIDTHS) {
  test.describe(`Long team names at ${width}px`, () => {
    test.use({ viewport: { width, height: 844 } });
    // Width is the only thing under test, so one project is enough.
    test.beforeEach(async ({ page }, info) => {
      test.skip(info.project.name !== "phone-light", "sets its own width");
      await useLongNames(page);
    });

    test("are whole in Standings, This week and Moves", async ({ page }) => {
      await page.goto("/league/espn/mock-espn-1");
      const around = page.getByRole("region", { name: "Around the league" });
      const open = (name: string) =>
        around.getByRole("button", { name, exact: true }).click();

      await expectFullyShown(page, around.getByRole("list"), MINE);
      await expectFullyShown(page, around.getByRole("list"), THEIRS);

      await open("This week");
      await expect(around).toContainText("Week 9");
      await expectFullyShown(page, around, MINE);
      await expectFullyShown(page, around, THEIRS);

      await open("Moves");
      await expect(around.getByRole("heading", { level: 3 })).not.toHaveCount(
        0,
      );
      await expectFullyShown(page, around, MINE);
      await expectFullyShown(page, around, THEIRS);
    });

    test("are whole on the player page", async ({ page }) => {
      // m-101 is on the other team's roster; m-305 is on it too, and in its moves.
      await page.goto("/player?playerId=m-101");
      await expectFullyShown(page, page.getByRole("main"), THEIRS);
      await page.goto("/player?playerId=m-305");
      await expectFullyShown(page, page.getByRole("main"), THEIRS);
    });
  });
}
