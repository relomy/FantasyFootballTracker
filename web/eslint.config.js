import js from "@eslint/js";
import globals from "globals";
import reactHooks from "eslint-plugin-react-hooks";
import reactRefresh from "eslint-plugin-react-refresh";
import tseslint from "typescript-eslint";
import eslintConfigPrettier from "eslint-config-prettier";
import local from "./eslint-rules/local.js";
import { defineConfig, globalIgnores } from "eslint/config";

export default defineConfig([
  globalIgnores(["dist"]),
  {
    files: ["**/*.{ts,tsx}"],
    extends: [
      js.configs.recommended,
      tseslint.configs.recommended,
      reactHooks.configs["recommended-latest"],
      reactRefresh.configs.vite,
      eslintConfigPrettier,
    ],
    languageOptions: {
      ecmaVersion: 2020,
      globals: globals.browser,
    },
    rules: {
      // Whole-codebase complexity floor (radon-D-grade equivalent): fail only above 20,
      // matching the backend's SonarAnalyzer S1541 threshold. See .github/complexity-ratchet-web
      // for the touched-code ratchet, which holds new code to a stricter bar (<= 10).
      complexity: ["error", 20],
      // Casts hide type errors; narrow, validate or annotate instead. `as const` stays allowed.
      "@typescript-eslint/consistent-type-assertions": [
        "error",
        { assertionStyle: "never" },
      ],
    },
  },
  {
    files: ["**/*.{ts,tsx}"],
    plugins: { local },
    rules: {
      "local/require-disable-description": "error",
      "local/no-raw-colour": "error",
    },
  },
  {
    files: ["src/**/*.tsx"],
    ignores: ["src/main.tsx", "**/*.test.tsx", "src/test/**"],
    plugins: { local },
    rules: { "local/default-export-matches-file": "error" },
  },
  {
    // Tests build fixtures and mocks with casts; the bans target shipped code.
    files: ["**/*.test.{ts,tsx}", "src/test/**"],
    rules: {
      "@typescript-eslint/consistent-type-assertions": "off",
      "local/no-raw-colour": "off",
    },
  },
]);
