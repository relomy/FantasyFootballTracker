// Standalone ESLint config used only by the complexity ratchet
// (.github/complexity-ratchet-web). Lowers the 'complexity' rule threshold to 1 so every
// function's real complexity is reported, not just floor violations (mirrors the backend
// ratchet's SonarLint.xml threshold override). Intentionally excludes every other rule so
// the ratchet never fails on unrelated lint issues in historical revisions.
import tseslint from "typescript-eslint";

export default [
  {
    files: ["**/*.{ts,tsx}"],
    languageOptions: {
      parser: tseslint.parser,
      parserOptions: {
        ecmaFeatures: { jsx: true },
        sourceType: "module",
      },
    },
    rules: {
      complexity: ["warn", 1],
    },
  },
];
