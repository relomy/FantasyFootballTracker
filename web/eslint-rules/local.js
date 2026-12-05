// Project-local ESLint rules (issue #114). Dependency-free so `npm run lint` needs no plugin.
import path from "node:path";

const DIRECTIVE = /^\s*eslint-disable(?:-next-line|-line)?(?=\s|$)/;

/** Every eslint-disable directive must say why, after ` -- `. */
const requireDisableDescription = {
  meta: {
    type: "problem",
    messages: {
      missing:
        "eslint-disable needs a reason: append ` -- <why>` to the directive.",
    },
    schema: [],
  },
  create(context) {
    return {
      Program() {
        for (const comment of context.sourceCode.getAllComments()) {
          if (!DIRECTIVE.test(comment.value)) continue;
          const reason = comment.value.split(/\s--\s/)[1];
          if (!reason || reason.trim() === "") {
            context.report({ loc: comment.loc, messageId: "missing" });
          }
        }
      },
    };
  },
};

/** A component file's default export must be named after the file. */
const defaultExportMatchesFile = {
  meta: {
    type: "problem",
    messages: {
      mismatch:
        "Default export `{{actual}}` must match the file name `{{expected}}`.",
    },
    schema: [],
  },
  create(context) {
    const expected = path.basename(context.filename).replace(/\.[^.]+$/, "");
    return {
      ExportDefaultDeclaration(node) {
        const d = node.declaration;
        const actual =
          d.type === "Identifier" ? d.name : (d.id?.name ?? "<anonymous>");
        if (actual !== expected) {
          context.report({
            node,
            messageId: "mismatch",
            data: { actual, expected },
          });
        }
      },
    };
  },
};

const COLOURS =
  "slate|gray|zinc|neutral|stone|red|orange|amber|yellow|lime|green|emerald|teal|cyan|sky|blue|indigo|violet|purple|fuchsia|pink|rose|white|black";
const UTILITIES =
  "bg|text|border|ring|from|to|via|fill|stroke|divide|outline|shadow|decoration|accent|caret|placeholder";
const RAW_HEX = /(^|[^\w&])#[0-9a-fA-F]{3,8}\b/;
const PALETTE_CLASS = new RegExp(
  `(^|[\\s:!\\-\\[])(${UTILITIES})-(${COLOURS})(-[0-9]{2,3})?(/[0-9]+)?($|[\\s\\]])`,
);

/** Components use semantic tokens, never raw hex or Tailwind palette shades. */
const noRawColour = {
  meta: {
    type: "problem",
    messages: {
      hex: "Raw hex colour `{{text}}`: use a semantic token (docs/design-system.md).",
      palette:
        "Tailwind palette class in `{{text}}`: use a semantic token such as bg-card or text-positive (docs/design-system.md).",
    },
    schema: [],
  },
  create(context) {
    function check(node, text) {
      if (RAW_HEX.test(text)) {
        context.report({ node, messageId: "hex", data: { text } });
      } else if (PALETTE_CLASS.test(text)) {
        context.report({ node, messageId: "palette", data: { text } });
      }
    }
    return {
      Literal(node) {
        if (typeof node.value === "string") check(node, node.value);
      },
      TemplateElement(node) {
        check(node, node.value.raw);
      },
    };
  },
};

export default {
  rules: {
    "require-disable-description": requireDisableDescription,
    "default-export-matches-file": defaultExportMatchesFile,
    "no-raw-colour": noRawColour,
  },
};
