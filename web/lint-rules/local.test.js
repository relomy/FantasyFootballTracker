import { RuleTester } from "oxlint/plugins-dev";
import { describe, it } from "vitest";
import local from "./local.js";

// RuleTester drives its cases through the host runner's describe/it.
RuleTester.describe = describe;
RuleTester.it = it;
RuleTester.itOnly = it.only;

// oxlint's own tester and parser: the same engine `npm run lint` runs these rules under.
const tester = new RuleTester({
  languageOptions: {
    sourceType: "module",
    parserOptions: { lang: "tsx" },
  },
});

tester.run(
  "require-disable-description",
  local.rules["require-disable-description"],
  {
    valid: [
      "// eslint-disable-next-line no-console -- logging is the feature here\nconsole.log(1);",
      "/* eslint-disable no-console -- scratch file */\nconsole.log(1);",
      "const x = 1; // eslint-disable-line no-unused-vars -- kept for the docs example",
      "// just a comment about eslint\nconst x = 1;",
      "// eslint-enable-ish prose is not a directive\nconst x = 1;",
      "// oxlint-disable-next-line no-console -- logging is the feature here\nconsole.log(1);",
      "/* oxlint-disable no-console -- scratch file */\nconsole.log(1);",
    ],
    invalid: [
      {
        code: "// eslint-disable-next-line no-console\nconsole.log(1);",
        errors: [{ messageId: "missing" }],
      },
      {
        code: "/* eslint-disable no-console */\nconsole.log(1);",
        errors: [{ messageId: "missing" }],
      },
      {
        code: "const x = 1; // eslint-disable-line no-unused-vars",
        errors: [{ messageId: "missing" }],
      },
      {
        code: "// eslint-disable-next-line no-console --   \nconsole.log(1);",
        errors: [{ messageId: "missing" }],
      },
      {
        code: "// oxlint-disable-next-line no-console\nconsole.log(1);",
        errors: [{ messageId: "missing" }],
      },
      {
        code: "/* oxlint-disable no-console */\nconsole.log(1);",
        errors: [{ messageId: "missing" }],
      },
      {
        code: "const x = 1; // oxlint-disable-line no-unused-vars",
        errors: [{ messageId: "missing" }],
      },
    ],
  },
);

tester.run(
  "default-export-matches-file",
  local.rules["default-export-matches-file"],
  {
    valid: [
      { code: "export default function Foo() {}", filename: "src/Foo.tsx" },
      { code: "export default class Foo {}", filename: "src/Foo.tsx" },
      {
        code: "const Foo = () => null;\nexport default Foo;",
        filename: "src/Foo.tsx",
      },
      {
        code: "const Foo = () => null;\nexport { Foo as default };",
        filename: "src/Foo.tsx",
      },
      { code: "export { default } from './Other';", filename: "src/Foo.tsx" },
      {
        code: "const Bar = 1;\nexport { Bar };",
        filename: "src/Foo.tsx",
      },
      { code: "export default memo(Other);", filename: "src/Foo.tsx" },
    ],
    invalid: [
      {
        code: "export default function MarketPage() {}",
        filename: "src/TrendingPlayersPage.tsx",
        errors: [
          {
            messageId: "mismatch",
            data: { actual: "MarketPage", expected: "TrendingPlayersPage" },
          },
        ],
      },
      {
        code: "const Bar = 1;\nexport default Bar;",
        filename: "src/Foo.tsx",
        errors: [{ messageId: "mismatch" }],
      },
      {
        code: "export default class Bar {}",
        filename: "src/Foo.tsx",
        errors: [{ messageId: "mismatch" }],
      },
      {
        code: "const Bar = 1;\nexport { Bar as default };",
        filename: "src/Foo.tsx",
        errors: [
          { messageId: "mismatch", data: { actual: "Bar", expected: "Foo" } },
        ],
      },
      {
        code: "export default function () {}",
        filename: "src/Foo.tsx",
        errors: [{ messageId: "anonymous" }],
      },
      {
        code: "export default class {}",
        filename: "src/Foo.tsx",
        errors: [{ messageId: "anonymous" }],
      },
      {
        code: "export default () => null;",
        filename: "src/Foo.tsx",
        errors: [{ messageId: "anonymous" }],
      },
      {
        code: "export default (function () {});",
        filename: "src/Foo.tsx",
        errors: [{ messageId: "anonymous" }],
      },
    ],
  },
);

tester.run("no-raw-colour", local.rules["no-raw-colour"], {
  valid: [
    'const c = "bg-card text-muted-foreground hover:bg-accent";',
    "const c = `flex bg-card ${x} text-positive`;",
    'const c = "bg-scrim/50 border-border ring-offset-background";',
    'const text = "Rank #123";',
    'const text = "#add";',
    'const text = "Pick #1 overall in round #12";',
    'const label = "red text, white background";',
    'const c = "text-sm text-xs bg-none";',
    'const c = "border-t-2 outline-offset-2";',
    'const view = <div title="Rank #12" label="Add player" />;',
    'const row = { label: "Add", rank: "#12" };',
    'const c = <div className="bg-card" fill={x} />;',
  ],
  invalid: [
    {
      code: 'const c = "bg-zinc-900";',
      errors: [{ messageId: "palette", data: { offender: "bg-zinc-900" } }],
    },
    {
      code: 'const c = "flex hover:text-emerald-600";',
      errors: [
        { messageId: "palette", data: { offender: "hover:text-emerald-600" } },
      ],
    },
    { code: 'const c = "bg-black/50";', errors: [{ messageId: "palette" }] },
    { code: 'const c = "text-white";', errors: [{ messageId: "palette" }] },
    {
      code: 'const c = "border-t-red-500";',
      errors: [{ messageId: "palette" }],
    },
    {
      code: 'const c = "border-x-blue-500 border-s-pink-200";',
      errors: [{ messageId: "palette" }],
    },
    {
      code: 'const c = "ring-offset-slate-100";',
      errors: [{ messageId: "palette" }],
    },
    {
      code: 'const c = "inset-ring-sky-300";',
      errors: [{ messageId: "palette" }],
    },
    {
      code: 'const c = "bg-red-500/[0.5]";',
      errors: [{ messageId: "palette" }],
    },
    { code: 'const c = "!bg-red-500";', errors: [{ messageId: "palette" }] },
    { code: 'const c = "bg-red-500!";', errors: [{ messageId: "palette" }] },
    {
      code: 'const c = "md:dark:!text-lime-400/[.3]!";',
      errors: [{ messageId: "palette" }],
    },
    {
      code: "const c = `flex ${x} bg-zinc-900`;",
      errors: [{ messageId: "palette" }],
    },
    {
      code: 'const c = "#f3f5ef";',
      errors: [{ messageId: "hex", data: { offender: "#f3f5ef" } }],
    },
    { code: 'const c = "#0b100dff";', errors: [{ messageId: "hex" }] },
    {
      code: 'const c = "text-[#fff]";',
      errors: [{ messageId: "hex", data: { offender: "text-[#fff]" } }],
    },
    {
      code: 'const c = "flex hover:bg-[#12345678]";',
      errors: [{ messageId: "hex" }],
    },
    {
      code: 'const v = <path fill="#fff" />;',
      errors: [{ messageId: "hex", data: { offender: "#fff" } }],
    },
    {
      code: 'const v = <path fill="#ff0000" stroke="#ff000080" />;',
      errors: [{ messageId: "hex" }, { messageId: "hex" }],
    },
    {
      code: 'const s = { color: "#abcd" };',
      errors: [{ messageId: "hex", data: { offender: "#abcd" } }],
    },
    {
      code: 'const s = { color: "#ff0000", background: "#12345678" };',
      errors: [{ messageId: "hex" }, { messageId: "hex" }],
    },
    {
      code: 'const c = "shadow-[0_0_4px_#ff0000]";',
      errors: [{ messageId: "hex" }],
    },
    { code: "const c = `p-2 bg-[#abc]`;", errors: [{ messageId: "hex" }] },
  ],
});
