#!/usr/bin/env python3
"""Emit a small, credential-free Unity diagnostic summary to Actions annotations."""
from __future__ import annotations

import os
import re
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

PATTERN = re.compile(
    r"error CS\d+|error:|Build failed|Test run failed|Run failure|Exception|Failed to|"
    r"Assertion failed|Assert\..*failed|Assembly.*error|asmdef|link\.xml|license|"
    r"Licensing::|Shader.*(?:error|failed|missing|not found|unsupported)|native extension|not found|Unknown argument|invalid|unsupported|"
    r"fatal|curl:|wget:|tar:|chmod:|No such file|Permission denied|"
    r"Process completed with exit code [1-9]|Unexpected exit code",
    re.IGNORECASE,
)
ERROR_PATTERN = re.compile(
    r"error CS\d+|error:|Build failed|Test run failed|Run failure|failed test|Exception|Failed to|"
    r"Assertion failed|Assert\..*failed|fatal|Unknown argument|curl:|wget:|tar:|chmod:|"
    r"No such file|Permission denied|Process completed with exit code [1-9]|"
    r"Unexpected exit code|supplied log path|unable to read log",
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


def is_error(match: str) -> bool:
    if 'failed="0"' in match or 'result="Passed"' in match:
        return False
    if '[Licensing::' in match and not re.search(
        r'Failed to return|No available seats|No valid Unity Editor license found|License activation has failed',
        match,
        re.IGNORECASE,
    ):
        return False
    return bool(ERROR_PATTERN.search(match))


def xml_failures(path: Path, text: str) -> list[str]:
    """Extract concise failed-test messages without dumping a whole result XML."""
    try:
        root = ET.fromstring(text)
    except ET.ParseError:
        return []
    failures: list[str] = []
    for case in root.iter("test-case"):
        result = case.attrib.get("result", "")
        if "fail" not in result.lower() and "error" not in result.lower():
            continue
        name = case.attrib.get("fullname") or case.attrib.get("name") or "unnamed test"
        details: list[str] = []
        for tag in ("message", "stack-trace"):
            node = case.find(".//" + tag)
            if node is not None:
                value = " ".join("".join(node.itertext()).split())
                if value:
                    details.append(value)
        detail = " | ".join(details) or "no failure message was reported"
        if len(detail) > 700:
            detail = detail[:700] + "..."
        failures.append(f"{path}: failed test {name}: {detail}")
        if len(failures) >= 3:
            break
    return failures


def main() -> int:
    # Keep each log represented. A single global tail would hide activation
    # errors in the CLI log when test-result logs are processed afterwards.
    groups: list[list[str]] = []
    for path_text in sys.argv[1:]:
        paths = files_for(path_text)
        if not paths:
            groups.append([f"{path_text}: supplied log path does not exist or has no supported files"])
        for path in paths:
            try:
                # Bound memory use on a failed Unity import/build log.
                text = path.read_text(encoding="utf-8", errors="replace")[-2_000_000:]
            except OSError as exc:
                groups.append([f"{path}: unable to read log: {exc}"])
                continue
            lines = text.splitlines()
            selected = [
                (number, line.strip())
                for number, line in enumerate(lines, 1)
                if PATTERN.search(line) and line.strip()
                and 'failed="0"' not in line and 'result="Passed"' not in line
            ]
            if selected:
                # Alternate beginning and end so a bounded round-robin still
                # includes both early activation errors and final compiler errors.
                first = selected[:10]
                last = selected[-10:]
                chosen = []
                for index in range(10):
                    if index < len(first):
                        chosen.append(first[index])
                    if index < len(last):
                        chosen.append(last[index])
            elif path.suffix.lower() != ".xml":
                # A launcher can fail before Unity starts. Preserve a bounded
                # tail for logs, but never dump passing XML result files.
                chosen = list(enumerate(lines[-20:], max(1, len(lines) - 19)))
            else:
                chosen = []
            group: list[str] = xml_failures(path, text) if path.suffix.lower() == ".xml" else []
            seen: set[int] = set()
            for number, line in chosen:
                if number in seen or not line.strip():
                    continue
                seen.add(number)
                line = line.strip()
                if len(line) > 500:
                    line = line[:500] + "..."
                group.append(f"{path}:{number}: {line}")
            if group:
                groups.append(group)

    # Round-robin across files with a hard annotation cap.
    matches: list[str] = []
    index = 0
    while len(matches) < 40:
        added = False
        for group in groups:
            if index < len(group):
                matches.append(group[index])
                added = True
                if len(matches) >= 40:
                    break
        if not added:
            break
        index += 1

    for match in matches:
        level = "error" if is_error(match) else "warning"
        print(f"::{level} title=Unity diagnostic::" + escape(match))

    summary = "### Bounded Unity diagnostics\n\n" + (
        "\n".join(matches) if matches else "No matching Unity error lines were found in the supplied logs."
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
