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
LOGCAT_PID=""

stop_logcat() {
    if [ -n "$LOGCAT_PID" ]; then
        kill "$LOGCAT_PID" >/dev/null 2>&1 || true
        wait "$LOGCAT_PID" >/dev/null 2>&1 || true
        LOGCAT_PID=""
    fi
}

capture_diagnostics() {
    stop_logcat
    adb logcat -d -v threadtime > "$OUT_DIR/logcat-dump.txt" 2>/dev/null || true
    if [ -s "$OUT_DIR/logcat-live.txt" ]; then
        cat "$OUT_DIR/logcat-live.txt" "$OUT_DIR/logcat-dump.txt" > "$OUT_DIR/logcat.txt"
    else
        cp "$OUT_DIR/logcat-dump.txt" "$OUT_DIR/logcat.txt" 2>/dev/null || true
    fi
    adb exec-out screencap -p > "$OUT_DIR/startup.png" 2>/dev/null || true
    adb shell dumpsys window > "$OUT_DIR/window.txt" 2>/dev/null || true
    adb shell dumpsys activity activities > "$OUT_DIR/activity.txt" 2>/dev/null || true
    adb shell ps -A > "$OUT_DIR/processes.txt" 2>/dev/null || true
    adb shell dumpsys package "$PACKAGE" > "$OUT_DIR/package.txt" 2>/dev/null || true
    adb shell pm path "$PACKAGE" > "$OUT_DIR/package-path.txt" 2>/dev/null || true
    {
        adb shell getprop ro.product.cpu.abi
        adb shell getprop ro.product.cpu.abilist
        adb shell getprop ro.dalvik.vm.native.bridge
    } > "$OUT_DIR/device-abi.txt" 2>/dev/null || true
    # Keep the app process lines separate from the much noisier system log.
    APP_PID="$(awk -v package="$PACKAGE" '$NF == package { print $2; exit }' "$OUT_DIR/processes.txt" 2>/dev/null)"
    if [ -n "$APP_PID" ]; then
        awk -v pid="$APP_PID" 'index($0, " " pid " ") { print }' "$OUT_DIR/logcat.txt" > "$OUT_DIR/app-logcat.txt" 2>/dev/null || true
    fi
}
trap 'capture_diagnostics' EXIT

if [ -n "$APK" ]; then
    unzip -Z1 "$APK" 2>/dev/null | grep -E '^(lib/|classes[0-9]*\.dex$|assets/bin/)' > "$OUT_DIR/apk-native-contents.txt" || true
    for required_library in lib/arm64-v8a/libunity.so lib/x86_64/libunity.so; do
        if ! grep -Fqx "$required_library" "$OUT_DIR/apk-native-contents.txt"; then
            echo "::error::APK is missing $required_library; emulator ABI check failed"
            STATUS=1
        fi
    done
fi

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
    value = value.replace("\x1b", "").replace("\x00", "")
    return value.replace("%", "%25").replace("\r", "%0D").replace("\n", "%0A")

report = [summary]
for filename in ("launch.txt", "resolved-activity.txt", "package.txt", "window.txt", "activity.txt", "processes.txt"):
    path = out / filename
    if path.exists():
        report.append("--- " + filename + " ---\n" + path.read_text(errors="replace")[-1500:])
if interesting:
    report.append("--- targeted logcat ---\n" + "\n".join(interesting[-50:]))
print("::warning title=Android emulator diagnosis::" + escape("\n".join(report)))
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
    rm -f "$OUT_DIR/logcat-live.txt" "$OUT_DIR/logcat-dump.txt" "$OUT_DIR/logcat.txt"
    # Record from process start; a post-launch ring-buffer dump can lose early Unity errors.
    adb logcat -v threadtime > "$OUT_DIR/logcat-live.txt" 2> "$OUT_DIR/logcat-error.txt" &
    LOGCAT_PID=$!
    adb shell cmd package resolve-activity --brief -a android.intent.action.MAIN -c android.intent.category.LAUNCHER "$PACKAGE" > "$OUT_DIR/resolved-activity.txt" 2>&1 || true
    adb shell am start -W -n "$PACKAGE/com.unity3d.player.UnityPlayerActivity" > "$OUT_DIR/launch.txt" 2>&1 || true
    if ! grep -q 'Status: ok' "$OUT_DIR/launch.txt"; then
        adb shell am start -W -a android.intent.action.MAIN -c android.intent.category.LAUNCHER -p "$PACKAGE" >> "$OUT_DIR/launch.txt" 2>&1 || true
    fi
    # SwiftShader can take longer to compile the first URP shader. Wait for evidence,
    # not a fixed short delay, and never send Back to an uninitialized/launcher screen.
    for attempt in $(seq 1 18); do
        if grep -q 'DEAD-SECTOR startup: Main menu ready' "$OUT_DIR/logcat-live.txt" 2>/dev/null; then
            break
        fi
        if grep -Eq 'F DEBUG.*com\.deadsector\.game|E CRASH.*com\.deadsector\.game' "$OUT_DIR/logcat-live.txt" 2>/dev/null; then
            break
        fi
        sleep 5
    done
    # Android 14 can show a fullscreen confirmation over an otherwise working Unity UI.
    adb shell dumpsys window > "$OUT_DIR/window-before-dismiss.txt" 2>/dev/null || true
    adb exec-out screencap -p > "$OUT_DIR/startup-with-dialog.png" 2>/dev/null || true
    if grep -q 'DEAD-SECTOR startup: Main menu ready' "$OUT_DIR/logcat-live.txt" 2>/dev/null && grep -q 'ImmersiveModeConfirmation' "$OUT_DIR/window-before-dismiss.txt"; then
        adb shell input keyevent KEYCODE_BACK > "$OUT_DIR/dismiss.txt" 2>&1 || true
        sleep 3
        adb shell dumpsys window > "$OUT_DIR/window-after-dismiss.txt" 2>/dev/null || true
        if grep -q 'ImmersiveModeConfirmation' "$OUT_DIR/window-after-dismiss.txt"; then
            # Fallback for builds where Back does not dismiss the confirmation.
            adb shell input tap 540 2100 >> "$OUT_DIR/dismiss.txt" 2>&1 || true
            sleep 2
        fi
    fi
    stop_logcat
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
if [ -f "$OUT_DIR/logcat.txt" ] && ! grep -q 'DEAD-SECTOR startup: Main menu ready' "$OUT_DIR/logcat.txt"; then
    echo "::error::Unity did not report that the main menu finished initializing."
    STATUS=1
fi
if [ -f "$OUT_DIR/logcat.txt" ] && grep -q 'DEAD-SECTOR could not find a supported shader' "$OUT_DIR/logcat.txt"; then
    echo "::error::Unity could not preserve/find a runtime shader."
    STATUS=1
fi
if [ -f "$OUT_DIR/logcat.txt" ] && grep -Eq 'F DEBUG.*com\.deadsector\.game|E CRASH.*com\.deadsector\.game' "$OUT_DIR/logcat.txt"; then
    echo "::error::Logcat contains a Unity native crash."
    STATUS=1
fi

# Keep a compact, annotation-visible copy of relevant runtime errors.
grep -Ei 'unity|androidruntime|fatal exception|deadsector|com\.deadsector|gfx|urp|shader' "$OUT_DIR/logcat.txt" 2>/dev/null | tail -100 > "$OUT_DIR/relevant-logcat.txt" || true
emit_annotations
exit "$STATUS"
