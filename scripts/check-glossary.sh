#!/bin/sh
# Fail when a GLOSSARY.md term heading holds a code span, such as **Player detail (`PlayerDetail`)**.
# A term heading is the bold **Term** that opens an entry: at the start of a paragraph or of a
# "- " list item. The glossary names domain concepts; code names belong in the body, if anywhere.
# Checks the repo's GLOSSARY.md, or the file given as the only argument.
set -u

glossary=${1:-}
if [ -z "$glossary" ]; then
  repo_root=$(git rev-parse --show-toplevel 2>/dev/null) || {
    echo "Run this checker from inside a Git repository." >&2
    exit 2
  }
  cd "$repo_root" || exit 2
  glossary=GLOSSARY.md
fi
[ -f "$glossary" ] || {
  echo "$glossary: file not found." >&2
  exit 2
}

awk -v file="$glossary" '
  BEGIN { prev_blank = 1 }
  {
    rest = ""
    if (prev_blank && $0 ~ /^\*\*/) rest = substr($0, 3)
    else if ($0 ~ /^- \*\*/) rest = substr($0, 5)
    if (rest != "") {
      end = index(rest, "**")
      if (end == 0) {
        printf "%s:%d: term heading does not close on its line; keep **Term** on one line.\n", file, NR
        bad = 1
      } else if (index(substr(rest, 1, end - 1), "`")) {
        printf "%s:%d: term heading holds a code span: **%s**\n", file, NR, substr(rest, 1, end - 1)
        bad = 1
      }
    }
    prev_blank = ($0 ~ /^[ \t]*$/)
  }
  END { exit bad }
' "$glossary" >&2
