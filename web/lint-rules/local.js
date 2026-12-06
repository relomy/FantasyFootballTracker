// Project-local lint rules (issues #114, #167), loaded by oxlint as a JS plugin named `local`
// (web/.oxlintrc.json `jsPlugins`). They use the ESLint rule API, which oxlint implements.
// Tested by local.test.js (run by `npm run test:run`). Policy: docs/TESTING.md "Frontend lint rules".
import path from "node:path";

function ruleMeta(messages) {
  return { type: "problem", messages, schema: [] };
}

// ---------------------------------------------------------------- require-disable-description

// oxlint honours both spellings, so both must carry a reason.
const DISABLE_DIRECTIVE =
  /^\s*(?:eslint|oxlint)-disable(?:-next-line|-line)?(?=\s|$)/;
const REASON_SEPARATOR = /\s--(?:\s|$)/;

/** Every eslint-disable or oxlint-disable directive must say why, after ` -- `. */
const requireDisableDescription = {
  meta: ruleMeta({
    missing:
      "A lint-disable directive needs a reason: append ` -- <why>` to the directive.",
  }),
  create(context) {
    return {
      Program() {
        for (const comment of context.sourceCode.getAllComments()) {
          if (!DISABLE_DIRECTIVE.test(comment.value)) continue;
          const [, reason = ""] = comment.value.split(REASON_SEPARATOR);
          if (reason.trim() === "") {
            context.report({ loc: comment.loc, messageId: "missing" });
          }
        }
      },
    };
  },
};

// ---------------------------------------------------------------- default-export-matches-file

const ANONYMOUS_DEFAULTS = new Set([
  "FunctionDeclaration",
  "ClassDeclaration",
  "FunctionExpression",
  "ArrowFunctionExpression",
]);

/**
 * A component file's default export must be named after the file. Wrapped defaults such as
 * `export default memo(Foo)` are out of scope: the wrapped name is not the export's name.
 */
const defaultExportMatchesFile = {
  meta: ruleMeta({
    mismatch:
      "Default export `{{actual}}` must match the file name `{{expected}}`.",
    anonymous:
      "Default export must be named `{{expected}}` after its file, not anonymous.",
  }),
  create(context) {
    const expected = path.basename(context.filename).replace(/\.[^.]+$/, "");

    function checkName(node, actual) {
      if (actual !== expected) {
        context.report({
          node,
          messageId: "mismatch",
          data: { actual, expected },
        });
      }
    }

    return {
      ExportDefaultDeclaration(node) {
        const exported = node.declaration;
        if (exported.type === "Identifier") {
          checkName(node, exported.name);
        } else if (exported.id) {
          checkName(node, exported.id.name);
        } else if (ANONYMOUS_DEFAULTS.has(exported.type)) {
          context.report({ node, messageId: "anonymous", data: { expected } });
        }
      },
      ExportNamedDeclaration(node) {
        if (node.source) return; // re-export: the local name belongs to another module
        for (const specifier of node.specifiers) {
          if (specifier.exported.name === "default") {
            checkName(specifier, specifier.local.name);
          }
        }
      },
    };
  },
};

// ---------------------------------------------------------------- no-raw-colour

const COLOUR_UTILITIES = [
  "bg",
  "text",
  "border",
  ...["t", "r", "b", "l", "x", "y", "s", "e"].map((side) => `border-${side}`),
  "ring",
  "ring-offset",
  "inset-ring",
  "outline",
  "divide",
  "from",
  "via",
  "to",
  "fill",
  "stroke",
  "shadow",
  "inset-shadow",
  "drop-shadow",
  "decoration",
  "accent",
  "caret",
  "placeholder",
];
const PALETTE_COLOURS = [
  "slate",
  "gray",
  "zinc",
  "neutral",
  "stone",
  "red",
  "orange",
  "amber",
  "yellow",
  "lime",
  "green",
  "emerald",
  "teal",
  "cyan",
  "sky",
  "blue",
  "indigo",
  "violet",
  "purple",
  "fuchsia",
  "pink",
  "rose",
  "white",
  "black",
];

const utilities = COLOUR_UTILITIES.join("|");
const colours = PALETTE_COLOURS.join("|");
// One whitespace-free class token: `[variants:]` `!`? utility-colour[-shade] `/alpha`? `!`?
// (`!` leads in Tailwind v3 and trails in v4; alpha is `/50` or `/[0.5]`.)
const PALETTE_CLASS = new RegExp(
  `^(?:.*:)?!?(?:${utilities})-(?:${colours})(?:-\\d{2,3})?(?:/(?:\\d+|\\[[^\\]]+\\]))?!?$`,
);
const HEX = "#(?:[0-9a-fA-F]{8}|[0-9a-fA-F]{6}|[0-9a-fA-F]{3,4})";
// A utility with a hex inside its arbitrary value, e.g. `bg-[#fff]` or `shadow-[0_0_#ff0000]`.
const HEX_ARBITRARY_CLASS = new RegExp(
  `^(?:.*:)?!?(?:${utilities})-\\[[^\\]]*${HEX}\\b[^\\]]*\\]`,
);
// A whole string that is one hex colour. Only 6 and 8 digits: "#123" and "#add" read as text.
const HEX_STRING = /^#(?:[0-9a-fA-F]{8}|[0-9a-fA-F]{6})$/;

// The same, any digit count: only used where the string is plainly a colour value (see below).
const HEX_ANY_STRING = new RegExp(`^${HEX}$`);

/** Returns the offending part of `text` and which message applies, or null. */
function findRawColour(text, isColourValue) {
  const whole = isColourValue ? HEX_ANY_STRING : HEX_STRING;
  if (whole.test(text.trim())) {
    return { messageId: "hex", offender: text.trim() };
  }
  for (const classToken of text.split(/\s+/)) {
    if (HEX_ARBITRARY_CLASS.test(classToken)) {
      return { messageId: "hex", offender: classToken };
    }
    if (PALETTE_CLASS.test(classToken)) {
      return { messageId: "palette", offender: classToken };
    }
  }
  return null;
}

/** A JSX attribute value or object property value (e.g. `fill="#fff"`, `{ color: "#fff" }`). */
function isColourValuePosition(literal) {
  const { parent } = literal;
  return (
    parent.type === "JSXAttribute" ||
    (parent.type === "Property" && parent.value === literal)
  );
}

/** Components use semantic tokens, never raw hex or Tailwind palette shades. */
const noRawColour = {
  meta: ruleMeta({
    hex: "Raw hex colour `{{offender}}`: use a semantic token (docs/design-system.md).",
    palette:
      "Tailwind palette class `{{offender}}`: use a semantic token such as bg-card or text-positive (docs/design-system.md).",
  }),
  create(context) {
    function reportRawColour(node, text, isColourValue = false) {
      const found = findRawColour(text, isColourValue);
      if (found) {
        context.report({
          node,
          messageId: found.messageId,
          data: { offender: found.offender },
        });
      }
    }
    return {
      Literal(node) {
        if (typeof node.value === "string") {
          reportRawColour(node, node.value, isColourValuePosition(node));
        }
      },
      TemplateElement(node) {
        reportRawColour(node, node.value.raw);
      },
    };
  },
};

export default {
  meta: { name: "local" },
  rules: {
    "require-disable-description": requireDisableDescription,
    "default-export-matches-file": defaultExportMatchesFile,
    "no-raw-colour": noRawColour,
  },
};
