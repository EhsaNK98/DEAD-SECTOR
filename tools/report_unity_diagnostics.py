#!/usr/bin/env python3
"""Emit a small, credential-free Unity diagnostic summary to Actions annotations."""
from __future__ import annotations

import os
import re
import sys
from pathlib import Path

PATTERN = re.compile(
    r"error CS\d+|error:|Build failed|Test run failed|Exception|Failed to|failed|"
    r"Assembly.*error|asmdef|link\.xml|license|docker|curl|wget|tar:|chmod|"
    r"No such file|not found|unknown|invalid|unsupported|fatal|404|403|"
    r"permission|denied|exit",
    re.IGNORECASE,
)


def files_for(path_text: str) -> list[Path]:
    path = Path(path_text)
    if path.is_dir():
        return sorted(
            item for item in path.rglob("*")
            if item.is_file() and item.suffix.lower() in {".log", ".xml", ".txt"}
        )
    return [path] if path.is_file() else []


def escape(value: str) -> str:
    return value.replace("%", "%25").replace("\r", "%0D").replace("\n", "%0A")


def main() -> int:
    matches: list[str] = []
    for path_text in sys.argv[1:]:
        paths = files_for(path_text)
        if not paths:
            matches.append(f"{path_text}: supplied log path does not exist or has no supported files")
        for path in paths:
            try:
                # Bound memory use on a failed Unity import/build log.
                text = path.read_text(encoding="utf-8", errors="replace")[-2_000_000:]
            except OSError as exc:
                matches.append(f"{path}: unable to read log: {exc}")
                continue
            lines = text.splitlines()
            selected = [
                (number, line.strip())
                for number, line in enumerate(lines, 1)
                if PATTERN.search(line) and line.strip()
            ]
            # Keep both the first and last diagnostics; compiler errors are often
            # separated from the final build failure by thousands of import lines.
            chosen = selected[:20] + selected[-20:]
            if not chosen:
                # A launcher can fail before Unity starts (for example while
                # downloading the CLI). Preserve a bounded tail in that case.
                chosen = list(enumerate(lines[-40:], max(1, len(lines) - 39)))
            seen: set[int] = set()
            for number, line in chosen:
                if number in seen or not line.strip():
                    continue
                seen.add(number)
                line = line.strip()
                if len(line) > 500:
                    line = line[:500] + "..."
                matches.append(f"{path}:{number}: {line}")

    # Newest useful diagnostics first, with a hard annotation cap.
    for match in matches[-40:]:
        print("::error title=Unity diagnostic::" + escape(match))

    summary = "### Bounded Unity diagnostics\n\n" + (
        "\n".join(matches[-40:]) if matches else "No matching Unity error lines were found in the supplied logs."
    )
    summary_path = os.environ.get("GITHUB_STEP_SUMMARY")
    if summary_path:
        with open(summary_path, "a", encoding="utf-8") as handle:
            handle.write(summary + "\n")
    else:
        print(summary)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
