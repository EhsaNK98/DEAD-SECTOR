#!/usr/bin/env python3
"""License-free structural checks for the DEAD-SECTOR Unity source tree."""
from __future__ import annotations

import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
ERRORS: list[str] = []


def require(condition: bool, message: str) -> None:
    if not condition:
        ERRORS.append(message)


def check_braces(path: Path) -> None:
    text = path.read_text(encoding="utf-8")
    # Remove comments and quoted literals before checking delimiter balance.
    text = re.sub(r"/\*.*?\*/", "", text, flags=re.S)
    text = re.sub(r"//[^\n]*", "", text)
    text = re.sub(r'"(?:\\.|[^"\\])*"', '""', text)
    text = re.sub(r"'(?:\\.|[^'\\])*'", "''", text)
    pairs = {")": "(", "]": "[", "}": "{"}
    stack: list[str] = []
    for char in text:
        if char in "([{":
            stack.append(char)
        elif char in pairs:
            if not stack or stack.pop() != pairs[char]:
                ERRORS.append(f"Unbalanced delimiter in {path.relative_to(ROOT)}")
                return
    require(not stack, f"Unclosed delimiter in {path.relative_to(ROOT)}")


def main() -> int:
    required = [
        "Packages/manifest.json",
        "ProjectSettings/ProjectVersion.txt",
        "ProjectSettings/ProjectSettings.asset",
        "ProjectSettings/TagManager.asset",
        "ProjectSettings/EditorBuildSettings.asset",
        "Assets/Scenes/Main.unity",
        "Assets/Scripts/GameRuntime.cs",
        "Assets/Scripts/GameUI.cs",
        "Assets/Scripts/SaveSystem.cs",
    ]
    for relative in required:
        require((ROOT / relative).is_file(), f"Missing required file: {relative}")

    manifest_path = ROOT / "Packages/manifest.json"
    if manifest_path.is_file():
        try:
            manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
            require("com.unity.render-pipelines.universal" in manifest.get("dependencies", {}), "URP package is not declared")
        except (OSError, json.JSONDecodeError) as exc:
            ERRORS.append(f"Invalid package manifest: {exc}")

    scripts = sorted((ROOT / "Assets").rglob("*.cs"))
    require(bool(scripts), "No C# scripts found")
    for script in scripts:
        check_braces(script)
        meta = script.with_suffix(script.suffix + ".meta")
        require(meta.is_file(), f"Missing Unity meta file: {meta.relative_to(ROOT)}")

    scene = ROOT / "Assets/Scenes/Main.unity"
    runtime_meta = ROOT / "Assets/Scripts/GameRuntime.cs.meta"
    if scene.is_file() and runtime_meta.is_file():
        scene_text = scene.read_text(encoding="utf-8")
        guid_match = re.search(r"guid: ([0-9a-f]{32})", runtime_meta.read_text(encoding="utf-8"))
        require(guid_match is not None, "GameRuntime meta has no valid GUID")
        if guid_match:
            require(guid_match.group(1) in scene_text, "Main scene does not reference GameRuntime.cs")

    forbidden = re.compile(r"\b(UnityWebRequest|HttpClient|WebSocket|TcpClient|GooglePlayGames|Firebase|PlayFab)\b")
    for script in (ROOT / "Assets/Scripts").glob("*.cs"):
        match = forbidden.search(script.read_text(encoding="utf-8"))
        require(match is None, f"Online API reference in {script.relative_to(ROOT)}: {match.group(0) if match else ''}")

    version = (ROOT / "ProjectSettings/ProjectVersion.txt").read_text(encoding="utf-8") if (ROOT / "ProjectSettings/ProjectVersion.txt").is_file() else ""
    require(version.startswith("m_EditorVersion: 6000."), "Project is not configured for Unity 6")

    tag_manager_path = ROOT / "ProjectSettings/TagManager.asset"
    if tag_manager_path.is_file():
        layers: list[str] = []
        in_layers = False
        for line in tag_manager_path.read_text(encoding="utf-8").splitlines():
            if line.strip() == "layers:":
                in_layers = True
                continue
            if not in_layers:
                continue
            if line.startswith("  -"):
                layers.append(line[3:].strip())
            elif line.startswith("  "):
                break
        expected_layers = {0: "Default", 9: "Player", 10: "Infected"}
        for index, name in expected_layers.items():
            require(len(layers) > index and layers[index] == name,
                    f"TagManager layer {index} must be {name}; found {layers[index] if len(layers) > index else '<missing>'}")

    if ERRORS:
        print("DEAD-SECTOR source validation failed:", file=sys.stderr)
        for error in ERRORS:
            print(f"- {error}", file=sys.stderr)
        return 1
    print(f"DEAD-SECTOR source validation passed ({len(scripts)} C# scripts checked).")
    print("This is a structural check, not a Unity compilation or device test.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
