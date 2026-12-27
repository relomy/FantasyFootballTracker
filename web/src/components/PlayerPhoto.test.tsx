import { afterEach, describe, expect, it, vi } from "vitest";
import { fireEvent, render, screen } from "@testing-library/react";
import { PlayerPhoto } from "./PlayerPhoto";

const receiver = {
  playerId: "4046",
  fullName: "Avery Stone",
  position: "WR",
  nflTeam: "KC",
};

const picture = (player = receiver) =>
  render(<PlayerPhoto player={player} />).container.querySelector("img");

afterEach(() => vi.unstubAllEnvs());

describe("PlayerPhoto", () => {
  it("shows the Sleeper headshot, lazily, with no referrer and no name of its own", () => {
    const img = picture();
    expect(img).toHaveAttribute(
      "src",
      "https://sleepercdn.com/content/nfl/players/thumb/4046.jpg",
    );
    expect(img).toHaveAttribute("loading", "lazy");
    expect(img).toHaveAttribute("referrerpolicy", "no-referrer");
    expect(img).toHaveAttribute("alt", "");
  });

  it.each(["DEF", "DST"])("shows the team logo for a %s", (position) => {
    expect(picture({ ...receiver, position, nflTeam: "WSH" })).toHaveAttribute(
      "src",
      "https://sleepercdn.com/images/team_logos/nfl/was.png",
    );
  });

  it("falls back to initials when the image fails", () => {
    const img = picture();
    fireEvent.error(img as HTMLImageElement);
    expect(screen.getByText("AS")).toBeInTheDocument();
  });

  it("shows initials with no image to ask for", () => {
    expect(picture({ ...receiver, playerId: "" })).toBeNull();
    expect(screen.getByText("AS")).toBeInTheDocument();
  });

  it("asks the network for nothing in mock-data mode", () => {
    vi.stubEnv("VITE_USE_MOCK", "true");
    expect(picture()).toBeNull();
    expect(screen.getByText("AS")).toBeInTheDocument();
  });
});
