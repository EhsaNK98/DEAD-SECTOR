#!/usr/bin/env python3
"""Produce bounded, evidence-only reports from emulator diagnosis artifacts.

The original diagnosis artifact remains the source of complete Logcat, screenshots,
and tombstones. This script writes a second artifact with readable extracts and OCR;
it does not infer a successful game render from non-black pixels alone.
"""
import json
import pathlib
import re
import shutil
import subprocess
import sys

ROOT = pathlib.Path(sys.argv[1] if len(sys.argv) > 1 else "diagnostics")
OUT = pathlib.Path("inspection")
OUT.mkdir(parents=True, exist_ok=True)
PACKAGE = "com.deadsector.game"


def read(name):
    path = ROOT / name
    return path.read_text(errors="replace") if path.exists() else ""


def write(name, value):
    (OUT / name).write_text(value, errors="replace")


def escape(value):
    value = value.replace("\x1b", "").replace("\x00", "")
    return value.replace("%", "%25").replace("\r", "%0D").replace("\n", "%0A")


def emit(title, value):
    """Keep annotations below GitHub's per-annotation truncation threshold."""
    value = value.strip()
    if not value:
        return
    chunks = []
    current = ""
    for line in value.splitlines() or [value]:
        if len(line) > 500:
            line = line[:500] + " ... [line truncated in annotation]"
        if len(current) + len(line) + 1 > 3000 and current:
            chunks.append(current)
            current = ""
        current += line + "\n"
    if current:
        chunks.append(current)
    # The full extract is in inspection/report.txt and the copied raw log files.
    for index, chunk in enumerate(chunks[:4], 1):
        suffix = " (%d/%d)" % (index, len(chunks)) if len(chunks) > 1 else ""
        print("::warning title=%s::%s" % (escape(title + suffix), escape(chunk)))


def bounded(lines, limit=1800, head=10, tail=10):
    lines = [line for line in lines if line.strip()]
    if not lines:
        return "(none captured)"
    value = "\n".join(lines)
    if len(value) <= limit:
        return value
    return "\n".join(lines[:head]) + "\n... truncated in annotation; full extract is preserved ...\n" + "\n".join(lines[-tail:])


def matching(lines, pattern):
    regex = re.compile(pattern, re.IGNORECASE)
    return [line for line in lines if regex.search(line)]


summary = read("diagnosis-summary.txt")
summary_values = {}
for line in summary.splitlines():
    if "=" in line:
        key, value = line.split("=", 1)
        summary_values[key] = value

all_lines = read("logcat.txt").splitlines()
live_lines = read("logcat-live.txt").splitlines()
app_lines = read("app-logcat.txt").splitlines()
unity_lines = read("unity-logcat.txt").splitlines()
crash_lines = read("crash-logcat.txt").splitlines()
activity_lines = read("activity-logcat.txt").splitlines()
process_monitor = read("process-monitor.csv")
launch = read("launch.txt")


def inventory_counts(inventory):
    if not isinstance(inventory, dict) or not isinstance(inventory.get("entries"), list):
        return {}
    counts = {}
    for entry in inventory["entries"]:
        if not isinstance(entry, dict) or not entry.get("itemId"):
            continue
        item_id = str(entry["itemId"])
        try:
            count = int(entry.get("count", 0))
        except (TypeError, ValueError):
            continue
        counts[item_id] = counts.get(item_id, 0) + count
    return counts


# Save snapshots are optional: release/debuggable Android packages may not
# permit run-as. Preserve the limitation and never infer state from a missing
# file. The payload is the Unity JSON string inside SaveEnvelope.
save_state_lines = []
for path in sorted(ROOT.glob("save-*.json")):
    label = path.stem[len("save-"):]
    status = read("save-" + label + ".status.txt").strip() or "unavailable"
    if status != "read":
        save_state_lines.append(label + ": save state " + status)
        continue
    try:
        envelope = json.loads(path.read_text(errors="replace"))
        payload = envelope["payload"]
        if isinstance(payload, str):
            payload = json.loads(payload)
        raid = payload.get("activeRaid")
        stash = inventory_counts(payload.get("stash"))
        carried = inventory_counts(raid.get("carried")) if isinstance(raid, dict) else {}
        lines = [
            label + ": save parsed",
            "  raidsStarted=" + str(payload.get("raidsStarted", "unknown")),
            "  activeRaid=" + ("present" if isinstance(raid, dict) else "absent"),
        ]
        if isinstance(raid, dict):
            for key in ("raidTime", "playerHealth", "playerX", "playerY", "playerZ", "weaponId", "magazine", "kills"):
                lines.append("  " + key + "=" + str(raid.get(key, "unknown")))
            lines.append("  carried=" + json.dumps(carried, sort_keys=True))
        lines.append("  stashLoadout=" + json.dumps({key: stash.get(key, 0) for key in ("pistol_ammo", "smg_ammo", "bandage")}, sort_keys=True))
        save_state_lines.extend(lines)
    except (ValueError, TypeError, KeyError, AttributeError) as error:
        save_state_lines.append(label + ": save parse failed: " + str(error))
write("save-state-summary.txt", "\n".join(save_state_lines) + ("\n" if save_state_lines else ""))

interaction_lines = []
for path in sorted(ROOT.glob("interaction-*.txt")):
    interaction_lines.append("--- " + path.name + " ---")
    interaction_lines.append(bounded(path.read_text(errors="replace").splitlines(), limit=1800))
for pattern in ("input-*.txt", "save-*.status.txt", "save-*.error.txt", "boot-*.txt"):
    for path in sorted(ROOT.glob(pattern)):
        interaction_lines.append("--- " + path.name + " ---")
        interaction_lines.append(bounded(path.read_text(errors="replace").splitlines(), limit=800))
interaction_lines.append("--- save-state-summary.txt ---")
interaction_lines.extend(save_state_lines or ["(no save snapshots)"])
interaction_evidence = "\n".join(interaction_lines)
write("interaction-evidence.txt", interaction_evidence + "\n")

# Keep a small, high-signal summary for GitHub annotations. The full input,
# screenshot, and save extracts remain in the artifact; annotations are capped.
gameplay_save_lines = []
for name in ("interaction-status.txt", "interaction-coordinates.txt"):
    value = read(name).strip()
    gameplay_save_lines.append(name + "=" + (value or "not captured"))
save_access = read("save-access.txt").strip()
if save_access:
    gameplay_save_lines.append("save-access:\n" + save_access)
for line in read("timeline.txt").splitlines():
    if any(term in line for term in ("input:", "gameplay-interactions-complete", "main-menu-ready", "startup-timeout")):
        gameplay_save_lines.append(line)
for path in sorted(ROOT.glob("save-*.status.txt")):
    label = path.name[len("save-"):-len(".status.txt")]
    gameplay_save_lines.append("save-" + label + "=" + (path.read_text(errors="replace").strip() or "unavailable"))
for path in sorted(ROOT.glob("input-*.txt")):
    value = path.read_text(errors="replace").strip()
    if value:
        gameplay_save_lines.append(path.stem + ": " + value)
for path in sorted(ROOT.glob("save-*.error.txt")):
    value = path.read_text(errors="replace").strip()
    if value:
        gameplay_save_lines.append(path.stem + ": " + value[:800])
for path in sorted(ROOT.glob("save-*.json")):
    label = path.stem[len("save-"):]
    if read("save-" + label + ".status.txt").strip() != "read":
        value = path.read_text(errors="replace").strip()
        if value:
            gameplay_save_lines.append(path.stem + " response: " + value[:500])
gameplay_save_lines.extend(save_state_lines or ["save-state=not captured"])
gameplay_save_evidence = "\n".join(gameplay_save_lines)
write("gameplay-save-summary.txt", gameplay_save_evidence + "\n")

startup_lines = [line for line in all_lines if "DEAD-SECTOR" in line or "UnityPlayerActivity" in line]
engine_lines = matching(all_lines, r"\b[IDEWV]\s+Unity\s*:|IL2CPP")
engine_beyond_context = [line for line in engine_lines if "Context Type:" not in line and "JNI_OnLoad" not in line]
awak = any("DEAD-SECTOR startup: Awake" in line for line in all_lines)
bootstrap = any("DEAD-SECTOR startup: Bootstrap ready" in line for line in all_lines)
main_menu = any("DEAD-SECTOR startup: Main menu ready" in line for line in all_lines)
gameplay_error = matching(all_lines, r"DEAD-SECTOR gameplay initialization failed|DEAD-SECTOR camera initialization failed|DEAD-SECTOR UI initialization failed")
activity_ok = "Status: ok" in launch
process_seen = summary_values.get("PROCESS_WAS_SEEN") == "1"
process_exited = summary_values.get("PROCESS_EXITED_DURING_OBSERVATION") == "1"
if process_monitor.splitlines():
    rows = [line.split(",") for line in process_monitor.splitlines()[1:] if line.strip()]
    if any(len(row) > 3 and row[3] == "1" for row in rows):
        process_seen = True
    if rows and len(rows[-1]) > 3 and rows[-1][2] == "none" and process_seen:
        process_exited = True

# Restrict crash classification to app/Unity signatures, not unrelated system
# services that happen to contain the word signal.
app_crash_lines = matching(
    crash_lines,
    r"F DEBUG.*com\.deadsector\.game|E CRASH.*com\.deadsector\.game|UnityMain|"
    r"com\.deadsector\.game.*(?:SIGSEGV|signal 11|backtrace)|"
    r"(?:SIGSEGV|signal 11|backtrace).*com\.deadsector\.game",
)
java_crash_lines = matching(all_lines, r"FATAL EXCEPTION|AndroidRuntime.*(?:Exception|Error)|NullReferenceException|UnsatisfiedLinkError|NoClassDefFoundError")
unity_error_lines = matching(all_lines, r"Can't add component|Unity.*(?:error|failed|missing)|Shader.*(?:error|failed|missing)|DEAD-SECTOR.*failed")
native_crash = bool(app_crash_lines) or any("UnityMain" in line for line in crash_lines)
shader_errors = matching(all_lines, r"DEAD-SECTOR could not find a supported shader")

try:
    stats = json.loads(read("screenshot-stats.json"))
except (ValueError, TypeError):
    stats = {}
nonblack = stats.get("nonblack_percent")

if not activity_ok:
    classification = "Activity launch did not report success; application launch is not established."
elif native_crash and (process_exited or app_crash_lines):
    classification = "App crashed or exited during startup; native/app exception evidence is present."
elif java_crash_lines:
    classification = "A fatal Java/Android exception was logged during startup; process and crash evidence must be correlated."
elif process_exited:
    classification = "App exited during startup; crash cause requires the preserved crash log and tombstones."
elif awak and not main_menu:
    if gameplay_error:
        classification = "The first scene reached Awake, but gameplay initialization reported an error before Main menu ready."
    else:
        classification = "The first scene reached Awake; startup did not reach Main menu ready within the timeout."
elif main_menu and nonblack == 0:
    classification = "Main menu initialized, but the final screenshot is black; rendering/capture remains unresolved."
elif main_menu and shader_errors:
    classification = "Main menu initialized, but shader-preservation errors remain; visual verification is unresolved."
elif main_menu:
    classification = "Main menu initialized; non-black pixels and OCR require visual verification of actual game content."
elif engine_beyond_context:
    classification = "Unity engine initialization was logged, but the first scene did not reach GameRuntime.Awake."
elif process_seen:
    classification = "Activity/process launched, but no Unity Awake marker was captured within the timeout."
else:
    classification = "Activity launch was reported, but no app PID or Unity initialization evidence was captured; instrumentation/capture is inconclusive."

classification_lines = [
    "CLASSIFICATION=" + classification,
    "ACTIVITY_START_REPORTED=" + ("yes" if activity_ok else "no"),
    "APP_PID_SEEN=" + ("yes" if process_seen else "no"),
    "APP_PROCESS_EXITED=" + ("yes" if process_exited else "no"),
    "UNITY_AWAKE_MARKER=" + ("yes" if awak else "no"),
    "BOOTSTRAP_MARKER=" + ("yes" if bootstrap else "no"),
    "MAIN_MENU_READY_MARKER=" + ("yes" if main_menu else "no"),
    "UNITY_ENGINE_LINES_BEYOND_CONTEXT=" + str(len(engine_beyond_context)),
    "APP_CRASH_SIGNATURE_LINES=" + str(len(app_crash_lines)),
    "JAVA_EXCEPTION_LINES=" + str(len(java_crash_lines)),
    "SHADER_PRESERVATION_ERROR_LINES=" + str(len(shader_errors)),
    "VISUAL_GAME_CONTENT_VERIFIED=no-automated-proof",
    "ROOT_CAUSE=requires-correlation-of-the-preserved-logs-and-screenshots",
]
write("classification.txt", "\n".join(classification_lines) + "\n")

# Copy extracted logs so the inspection artifact retains complete app-specific
# evidence even when GitHub annotations are truncated.
for name in ("app-logcat.txt", "unity-logcat.txt", "crash-logcat.txt", "activity-logcat.txt", "process-monitor.csv", "tombstones.txt", "dismiss.txt", "window-before-dismiss.txt", "window-after-dismiss.txt"):
    if (ROOT / name).exists():
        shutil.copyfile(ROOT / name, OUT / name)

report = []
report.append("DEAD-SECTOR emulator evidence report")
report.append("====================================")
report.append("Original artifact: DEAD-SECTOR-Emulator-Diagnostics")
report.append("Complete raw Logcat, screenshots, and tombstones remain in that artifact.")
report.append("")
report.append("SUMMARY")
report.append(summary or "(no diagnosis-summary.txt; inspect raw evidence)")
report.append("")
report.append("GAMEPLAY INTERACTION EVIDENCE")
report.append("Input/screenshot captures are evidence of attempted interactions, not standalone gameplay acceptance.")
report.append(bounded(interaction_evidence.splitlines(), limit=12000, head=80, tail=80))
report.append("")
report.append("GAMEPLAY AND SAVE SUMMARY")
report.append(gameplay_save_evidence or "(no interaction or save evidence)")
report.append("")
report.append("CLASSIFICATION")
report.extend(classification_lines)
report.append("")
report.append("PROCESS MONITOR")
report.append(process_monitor or "(none captured)")
report.append("PID files: " + ", ".join(path.name for path in sorted(ROOT.glob("pid-*.txt"))))
report.append("")
report.append("UNITY INITIALIZATION AND STARTUP")
report.append(bounded(startup_lines + engine_lines, limit=12000, head=40, tail=40))
report.append("")
report.append("UNITY INITIALIZATION ERRORS")
report.append(bounded(unity_error_lines, limit=12000, head=40, tail=40))
report.append("")
report.append("APP-SPECIFIC LOGCAT")
report.append("Complete extract: inspection/app-logcat.txt")
report.append(bounded(app_lines, limit=12000, head=40, tail=40))
report.append("")
report.append("JAVA/KOTLIN EXCEPTIONS")
report.append(bounded(java_crash_lines, limit=12000, head=30, tail=30))
report.append("")
report.append("NATIVE CRASH AND TOMBSTONES")
report.append(bounded(app_crash_lines + crash_lines, limit=12000, head=30, tail=30))
report.append(read("tombstones.txt")[:12000] or "(none captured)")
report.append("")
report.append("ACTIVITY AND PROCESS LIFECYCLE")
report.append(bounded(activity_lines, limit=12000, head=40, tail=40))
for name in ("activity-launch.txt", "activity-final.txt", "window-launch.txt", "window-final.txt", "processes-launch.txt", "processes-final.txt", "window-before-dismiss.txt", "window-after-dismiss.txt"):
    selected = matching(read(name).splitlines(), r"com\.deadsector|UnityPlayerActivity|Status:|Resume|Pause|Destroy|kill|ANR|ImmersiveModeConfirmation|mCurrentFocus|mFocusedApp|mIsVisible|Visibility|Surface")
    if selected:
        report.append("--- " + name + " ---")
        report.append(bounded(selected, limit=5000, head=20, tail=20))
if read("dismiss.txt").strip():
    report.append("--- dismiss.txt ---")
    report.append(read("dismiss.txt"))
report.append("")
report.append("LOGCAPTURE INTEGRITY")
report.append("live_logcat_lines=%d" % len(live_lines))
report.append("final_all_buffer_lines=%d" % len(read("logcat-all-final.txt").splitlines()))
report.append("combined_logcat_lines=%d" % len(all_lines))
report.append("live_stream_error=" + (read("logcat-error.txt").strip() or "none"))
report.append("")
report.append("APK AND DEVICE ABI")
report.append(read("apk-native-contents.txt"))
report.append(read("device-abi.txt"))
report.append(read("package-path.txt"))
write("report.txt", "\n".join(report) + "\n")

# Screenshot statistics, ASCII previews, and OCR are separate from the pixel test.
screenshot_labels = [
    "pre-launch", "launch", "startup-with-dialog", "after-dismiss", "startup",
    "raid-enter", "raid-fire", "raid-moved", "raid-reloaded", "final",
]
for path in sorted((ROOT / "screenshots").glob("startup-*.png")):
    screenshot_labels.append("screenshots/" + path.stem)
screenshot_report = []
ocr_report = []
for label in screenshot_labels:
    path = ROOT / (label + ".png")
    if not path.exists() and (ROOT / "screenshots" / (label + ".png")).exists():
        path = ROOT / "screenshots" / (label + ".png")
    if not path.exists():
        continue
    safe_name = label.replace("/", "-")
    stats_result = subprocess.run(
        ["python3", str(pathlib.Path(__file__).with_name("png_stats.py")), str(path), "--ascii"],
        capture_output=True, text=True, timeout=60,
    )
    if stats_result.returncode == 0:
        data = json.loads(stats_result.stdout)
        art = data.pop("ascii_art", [])
        write(safe_name + "-stats.json", json.dumps(data, sort_keys=True) + "\n")
        write(safe_name + "-ascii.txt", "\n".join(art) + "\n")
        screenshot_report.append("--- %s ---\n%s\n%s" % (label, json.dumps(data, sort_keys=True), "\n".join(art)))
    else:
        screenshot_report.append("--- %s: PNG analysis failed ---\n%s" % (label, stats_result.stderr or stats_result.stdout))
    if shutil.which("tesseract"):
        try:
            ocr = subprocess.run(["tesseract", str(path), "stdout"], capture_output=True, text=True, timeout=45)
            text = ocr.stdout or ocr.stderr or "(no text recognized)"
        except subprocess.TimeoutExpired:
            text = "OCR timed out"
        write(safe_name + "-ocr.txt", text + "\n")
        ocr_report.append("--- %s ---\n%s" % (label, text))
    else:
        ocr_report.append("--- %s: OCR unavailable; tesseract is not installed ---" % label)
write("screenshots.txt", "\n".join(screenshot_report + ocr_report) + "\n")
ocr_text = "\n".join(ocr_report)
overlay_terms = ("Viewing full screen", "To exit, swipe down from the top", "Got it")
menu_terms = ("OFFLINE", "SINGLE PLAYER", "Vertical slice", "QUIT GAME")
overlay_evidence = [
    "OVERLAY_TEXT_STILL_PRESENT=" + ("yes" if any(term in ocr_text for term in overlay_terms) else "no"),
    "GAME_MENU_TEXT_OCR_OBSERVED=" + ("yes" if any(term in ocr_text for term in menu_terms) else "no"),
    "NOTE=OCR text is evidence of rendered text, not proof of interactive gameplay or overlay dismissal.",
    "--- OCR lines matching confirmation/menu markers ---",
]
overlay_evidence.extend(line for line in ocr_text.splitlines() if any(term.lower() in line.lower() for term in overlay_terms + menu_terms))
overlay_evidence.append("--- dismiss command output ---")
overlay_evidence.append(read("dismiss.txt") or "(none captured)")
for name in ("window-before-dismiss.txt", "window-after-dismiss.txt"):
    overlay_evidence.append("--- " + name + " ---")
    overlay_evidence.append(bounded(matching(read(name).splitlines(), r"ImmersiveModeConfirmation|com\.deadsector|UnityPlayerActivity|mCurrentFocus|mFocusedApp|mIsVisible|Visibility"), limit=5000, head=20, tail=20))
write("overlay-evidence.txt", "\n".join(overlay_evidence) + "\n")

# GitHub exposes a bounded number of warning annotations. Put interaction and
# save evidence first; the complete report remains in the uploaded artifact.
emit("Gameplay and save evidence", bounded(gameplay_save_evidence.splitlines(), limit=3000, head=30, tail=30))
emit("Screenshot OCR", bounded(ocr_report, limit=1800, head=20, tail=20))
emit("Diagnosis summary", summary + "\n" + "\n".join(classification_lines))
emit("Overlay and dismissal evidence", "\n".join(overlay_evidence))
emit("App logcat tail", bounded(app_lines[-120:], limit=2500, head=20, tail=20))
emit("App logcat startup", bounded(app_lines[:120], limit=2500, head=20, tail=20))
emit("APK and device ABI", bounded([read("apk-native-contents.txt"), read("device-abi.txt"), read("package-path.txt")], limit=3000))
emit("Gameplay interaction evidence", interaction_evidence)
emit("Unity initialization", bounded(startup_lines + engine_lines, limit=3000))
emit("Unity initialization errors", bounded(unity_error_lines, limit=3000))
emit("App exceptions and native crashes", bounded(java_crash_lines + app_crash_lines, limit=3000))
emit("Process monitor", process_monitor + "\n" + read("app-pid.txt"))
emit("Activity and process lifecycle", bounded(activity_lines, limit=3000))
emit("Screenshot pixels and ASCII", bounded(screenshot_report, limit=3000))
print("::notice title=Inspection complete::Reports written to inspection/; original diagnostics remain in DEAD-SECTOR-Emulator-Diagnostics.")
