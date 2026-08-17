import { createBrowserRouter } from "react-router-dom";
import App from "./App";
import LeaguePage from "@/pages/LeaguePage";
import DefaultLeagueRedirect from "@/pages/DefaultLeagueRedirect";
import PlayerPage from "@/pages/PlayerPage";
import TrendingPlayersPage from "@/pages/TrendingPlayersPage";

export const router = createBrowserRouter([
  {
    path: "/",
    element: <App />,
    children: [
      // `/` and bare `/league` resolve the default league (last-selected else
      // first configured) and redirect to /league/:provider/:leagueId.
      { index: true, element: <DefaultLeagueRedirect /> },
      { path: "league", element: <DefaultLeagueRedirect /> },
      { path: "league/:provider/:leagueId", element: <LeaguePage /> },
      { path: "player", element: <PlayerPage /> },
      { path: "trending", element: <TrendingPlayersPage /> },
    ],
  },
]);
