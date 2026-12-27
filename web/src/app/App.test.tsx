import { describe, expect, it } from "vitest";
import { screen, within } from "@testing-library/react";
import { Route, Routes, useLocation } from "react-router-dom";
import App from "./App";
import { renderWithProviders } from "@/test/renderWithProviders";

function Where() {
  return <div data-testid="where">{useLocation().pathname}</div>;
}

function renderApp(route: string) {
  return renderWithProviders(
    <Routes>
      <Route path="/" element={<App />}>
        <Route path="*" element={<Where />} />
      </Route>
    </Routes>,
    route,
  );
}

const primary = () => screen.getByRole("navigation", { name: "Primary" });
const primaryLink = (name: string) =>
  within(primary()).getByRole("link", { name });

describe("App shell", () => {
  it("offers Home, Teams, Market and Players, and no brand or league list", () => {
    renderApp("/trending");
    expect(
      within(primary())
        .getAllByRole("link")
        .map((a) => [a.textContent, a.getAttribute("href")]),
    ).toEqual([
      ["Home", "/"],
      ["Teams", "/league"],
      ["Market", "/trending"],
      ["Players", "/player"],
    ]);
    expect(screen.getByRole("main")).toHaveTextContent("/trending");
    expect(screen.queryByText("Fantasy Tracker")).not.toBeInTheDocument();
    expect(
      screen.queryByRole("navigation", { name: "Leagues" }),
    ).not.toBeInTheDocument();
  });

  it("has the theme menu in the bar", () => {
    renderApp("/trending");
    expect(
      within(screen.getByRole("banner")).getByRole("button", { name: "Theme" }),
    ).toBeInTheDocument();
  });

  it("marks only the current destination with aria-current", () => {
    renderApp("/player");
    expect(primaryLink("Players")).toHaveAttribute("aria-current", "page");
    expect(primaryLink("Market")).not.toHaveAttribute("aria-current");
  });

  it("marks Home only on the first screen", () => {
    renderApp("/");
    expect(primaryLink("Home")).toHaveAttribute("aria-current", "page");
    expect(primaryLink("Teams")).not.toHaveAttribute("aria-current");
  });

  it("treats a league route as Teams", () => {
    renderApp("/league/espn/1");
    expect(primaryLink("Teams")).toHaveAttribute("aria-current", "page");
  });
});
