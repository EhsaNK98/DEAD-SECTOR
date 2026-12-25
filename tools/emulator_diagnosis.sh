#!/usr/bin/env bash
# Install and launch an APK in the emulator started by android-emulator-runner.
# Diagnostics are deliberately captured even when installation or launch fails.
set -u

APK_DIR="${1:-apk}"
OUT_DIR="${2:-emulator-diagnostics}"
PACKAGE="com.deadsector.game"
mkdir -p "$OUT_DIR"
APK="$(find "$APK_DIR" -type f -name '*.apk' -print -quit 2>/dev/null)"
STATUS=0

capture_diagnostics() {
    adb logcat -d -v threadtime > "$OUT_DIR/logcat.txt" 2>/dev/null || true
    adb exec-out screencap -p > "$OUT_DIR/startup.png" 2>/dev/null || true
    adb shell dumpsys window > "$OUT_DIR/window.txt" 2>/dev/null || true
    adb shell dumpsys activity activities > "$OUT_DIR/activity.txt" 2>/dev/null || true
    adb shell ps -A > "$OUT_DIR/processes.txt" 2>/dev/null || true
    adb shell dumpsys package "$PACKAGE" > "$OUT_DIR/package.txt" 2>/dev/null || true
}
trap capture_diagnostics EXIT

emit_annotations() {
    python3 - "$OUT_DIR" "$APK" "$PACKAGE" "$STATUS" <<'PY'
import json
import pathlib
import sys

out = pathlib.Path(sys.argv[1])
apk, package, status = sys.argv[2], sys.argv[3], sys.argv[4]
stats = "unavailable"
stats_path = out / "screenshot-stats.json"
if stats_path.exists():
    stats = stats_path.read_text(errors="replace").strip()
log_path = out / "logcat.txt"
lines = log_path.read_text(errors="replace").splitlines() if log_path.exists() else []
interesting = [line for line in lines if any(term in line.lower() for term in (
    "unity", "androidruntime", "fatal exception", "deadsector", "com.deadsector",
    "gfx", "urp", "shader"))]
summary = "APK=%s package=%s status=%s screenshot=%s logcat_lines=%d" % (
    apk, package, status, stats, len(lines))

def escape(value):
    return value.replace("%", "%25").replace("\r", "%0D").replace("\n", "%0A")

print("::warning title=Android emulator diagnosis::" + escape(summary))
for line in interesting[-100:]:
    print("::warning::" + escape(line))
for filename, title in (("window.txt", "Android window focus"), ("activity.txt", "Android resumed activity"), ("package.txt", "APK package diagnostics"), ("resolved-activity.txt", "APK resolved launch activity"), ("launch.txt", "APK launch command"), ("processes.txt", "APK process")):
    path = out / filename
    if not path.exists():
        continue
    selected = [line for line in path.read_text(errors="replace").splitlines()
                if any(term in line.lower() for term in (
                    "mcurrentfocus", "mfocusedapp", "topresumedactivity",
                    "realtopactivity", "deadsector", "com.deadsector",
                    "launchableactivity", "mainactivity", "error", "exception",
                    "starting:", "status:", "warning:", "no activities"))]
    if filename in ("launch.txt", "package.txt"):
        selected = path.read_text(errors="replace").splitlines()[-80:]
    for line in selected[-30:]:
        print("::warning title=" + title + "::" + escape(line))
PY
}

if [ -z "$APK" ]; then
    echo "::error::No APK found in $APK_DIR"
    exit 1
fi

if ! adb wait-for-device; then
    echo "::error::adb could not connect to the emulator"
    exit 1
fi
if ! adb install -r "$APK"; then
    echo "::error::APK installation failed"
    STATUS=1
else
    adb shell am force-stop "$PACKAGE" >/dev/null 2>&1 || true
    adb logcat -c >/dev/null 2>&1 || true
    adb shell cmd package resolve-activity --brief -a android.intent.action.MAIN -c android.intent.category.LAUNCHER "$PACKAGE" > "$OUT_DIR/resolved-activity.txt" 2>&1 || true
    if ! adb shell am start -W -a android.intent.action.MAIN -c android.intent.category.LAUNCHER -p "$PACKAGE" > "$OUT_DIR/launch.txt" 2>&1; then
        echo "::error::Android could not launch $PACKAGE with am start"
        adb shell monkey -p "$PACKAGE" -c android.intent.category.LAUNCHER 1 > "$OUT_DIR/launch.txt" 2>&1 || true
        STATUS=1
    fi
    sleep 20
fi

capture_diagnostics
if [ -s "$OUT_DIR/startup.png" ]; then
    if ! python3 tools/png_stats.py "$OUT_DIR/startup.png" > "$OUT_DIR/screenshot-stats.json" 2> "$OUT_DIR/png-error.txt"; then
        echo "::error::Could not analyze the emulator screenshot"
        STATUS=1
    else
        cat "$OUT_DIR/screenshot-stats.json"
        if python3 - "$OUT_DIR/screenshot-stats.json" <<'PY'
import json
import sys
stats = json.load(open(sys.argv[1]))
raise SystemExit(0 if stats.get("nonblack_pixels", 0) > 0 else 1)
PY
        then
            echo "::warning::Screenshot contains non-black pixels; visual inspection is still required."
        else
            echo "::error::Screenshot is entirely black; the app did not render visible content."
            STATUS=1
        fi
    fi
else
    echo "::error::No screenshot could be captured"
    STATUS=1
fi

if [ -f "$OUT_DIR/logcat.txt" ] && grep -Eqi 'FATAL EXCEPTION|AndroidRuntime.*(Exception|Error)|NullReferenceException|Unable to initialize the Unity Engine Gfx API' "$OUT_DIR/logcat.txt"; then
    echo "::error::Logcat contains a fatal Unity or Android runtime error."
    STATUS=1
fi

# Keep a compact, annotation-visible copy of relevant runtime errors.
grep -Ei 'unity|androidruntime|fatal exception|deadsector|com\.deadsector|gfx|urp|shader' "$OUT_DIR/logcat.txt" 2>/dev/null | tail -100 > "$OUT_DIR/relevant-logcat.txt" || true
emit_annotations
exit "$STATUS"
