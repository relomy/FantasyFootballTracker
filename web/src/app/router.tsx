import { createBrowserRouter, Navigate } from "react-router-dom";
import App from "./App";
import LeaguePage from "@/pages/LeaguePage";
import PlayerPage from "@/pages/PlayerPage";

// Placeholder default-league target. Real default-league resolution lands in
// the League page ticket (#27 children).
const DEFAULT_LEAGUE_PATH = "/league/sleeper/placeholder";

export const router = createBrowserRouter([
  {
    path: "/",
    element: <App />,
    children: [
      { index: true, element: <Navigate to={DEFAULT_LEAGUE_PATH} replace /> },
      {
        path: "league",
        element: <Navigate to={DEFAULT_LEAGUE_PATH} replace />,
      },
      { path: "league/:provider/:leagueId", element: <LeaguePage /> },
      { path: "player", element: <PlayerPage /> },
    ],
  },
]);
