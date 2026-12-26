#!/usr/bin/env bash
# Install and launch an APK in the emulator started by android-emulator-runner.
# This script is diagnostic: it never changes the APK or the game project.
set -u

APK_DIR="${1:-apk}"
OUT_DIR="${2:-emulator-diagnostics}"
BUILD_RUN_ID="${3:-unknown}"
PACKAGE="com.deadsector.game"
# SwiftShader can take longer than 90 seconds to initialize on a busy runner.
# Keep the observation window explicit; this changes diagnostics, not the game.
MAX_STARTUP_SECONDS="${MAX_STARTUP_SECONDS:-180}"
POLL_SECONDS="${POLL_SECONDS:-3}"
mkdir -p "$OUT_DIR/screenshots"
APK="$(find "$APK_DIR" -type f -name '*.apk' -print -quit 2>/dev/null)"
STATUS=0
LOGCAT_PID=""
CAPTURED=0
APP_PID=""
PROCESS_WAS_SEEN=0
PROCESS_EXITED=0
PROCESS_RESTARTED=0
STARTUP_OK=0
CRASH_SEEN=0
ACTIVITY_OK=0

now() {
    date -u +%Y-%m-%dT%H:%M:%SZ
}

record() {
    printf '%s %s\n' "$(now)" "$*" >> "$OUT_DIR/timeline.txt"
}

stop_logcat() {
    if [ -n "$LOGCAT_PID" ]; then
        kill "$LOGCAT_PID" >/dev/null 2>&1 || true
        wait "$LOGCAT_PID" >/dev/null 2>&1 || true
        LOGCAT_PID=""
    fi
}

capture_state() {
    local label="$1"
    record "state:$label"
    timeout 10 adb shell pidof "$PACKAGE" > "$OUT_DIR/pid-$label.txt" 2>&1 || true
    timeout 10 adb shell ps -A > "$OUT_DIR/processes-$label.txt" 2>&1 || true
    timeout 15 adb shell dumpsys activity activities > "$OUT_DIR/activity-$label.txt" 2>&1 || true
    timeout 15 adb shell dumpsys activity process > "$OUT_DIR/activity-process-$label.txt" 2>&1 || true
    timeout 15 adb shell dumpsys window > "$OUT_DIR/window-$label.txt" 2>&1 || true
}

capture_screenshot() {
    local label="$1"
    local destination="$OUT_DIR/screenshots/$label.png"
    timeout 20 adb exec-out screencap -p > "$destination" 2> "$OUT_DIR/screenshots/$label.error.txt" || true
    if [ -s "$destination" ]; then
        cp "$destination" "$OUT_DIR/$label.png" 2>/dev/null || true
        record "screenshot:$label"
    else
        record "screenshot-failed:$label"
    fi
}

# Keep the original filenames used by the inspection workflow as aliases.
write_legacy_state_aliases() {
    for pair in "processes-final.txt:processes.txt" "activity-final.txt:activity.txt" "window-final.txt:window.txt"; do
        source_name="${pair%%:*}"
        destination_name="${pair##*:}"
        if [ -f "$OUT_DIR/$source_name" ]; then
            cp "$OUT_DIR/$source_name" "$OUT_DIR/$destination_name"
        fi
    done
}

capture_logcat_buffers() {
    local buffer
    for buffer in all main system crash events radio; do
        timeout 20 adb logcat -b "$buffer" -d -v threadtime > "$OUT_DIR/logcat-$buffer-final.txt" 2> "$OUT_DIR/logcat-$buffer-error.txt" || true
    done
}

capture_diagnostics() {
    if [ "$CAPTURED" -eq 1 ]; then
        return
    fi
    CAPTURED=1
    record "capture-start"
    stop_logcat

    capture_logcat_buffers
    if [ -s "$OUT_DIR/logcat-live.txt" ]; then
        cat "$OUT_DIR/logcat-live.txt" "$OUT_DIR/logcat-all-final.txt" > "$OUT_DIR/logcat.txt" 2>/dev/null || true
    else
        cp "$OUT_DIR/logcat-all-final.txt" "$OUT_DIR/logcat.txt" 2>/dev/null || true
    fi

    capture_state final
    write_legacy_state_aliases
    timeout 15 adb shell dumpsys package "$PACKAGE" > "$OUT_DIR/package.txt" 2>&1 || true
    timeout 10 adb shell pm path "$PACKAGE" > "$OUT_DIR/package-path.txt" 2>&1 || true
    {
        echo '--- shell identity ---'
        timeout 10 adb shell id 2>&1 || true
        echo '--- root identity ---'
        timeout 10 adb shell su 0 id 2>&1 || true
        echo '--- package build properties ---'
        timeout 10 adb shell getprop ro.debuggable 2>&1 || true
        timeout 10 adb shell getprop ro.build.type 2>&1 || true
        timeout 10 adb shell getprop ro.secure 2>&1 || true
    } > "$OUT_DIR/save-access.txt" 2>&1 || true
    {
        timeout 10 adb shell getprop ro.product.cpu.abi
        timeout 10 adb shell getprop ro.product.cpu.abilist
        timeout 10 adb shell getprop ro.dalvik.vm.native.bridge
        timeout 10 adb shell getprop ro.build.version.release
        timeout 10 adb shell getprop ro.hardware
    } > "$OUT_DIR/device-abi.txt" 2>&1 || true

    # Keep tombstones and crash-buffer evidence even when the app process is gone.
    {
        echo '--- tombstone directory ---'
        timeout 10 adb shell ls -la /data/tombstones 2>&1 || true
        echo '--- tombstone contents ---'
        timeout 10 adb shell 'cat /data/tombstones/tombstone_*' 2>&1 || true
        echo '--- dumpsys crash ---'
        timeout 10 adb shell dumpsys crash 2>&1 || true
    } > "$OUT_DIR/tombstones.txt"

    # Extract logs without discarding the raw, complete Logcat files.
    python3 - "$OUT_DIR" "$PACKAGE" <<'PY'
import pathlib
import re
import sys

root = pathlib.Path(sys.argv[1])
package = sys.argv[2]

def read(name):
    path = root / name
    return path.read_text(errors="replace") if path.exists() else ""

pid_text = read("app-pid.txt").strip().split()
pid = pid_text[0] if pid_text else ""
lines = (read("logcat-live.txt") + "\n" + read("logcat-all-final.txt")).splitlines()

def has_pid(line):
    if not pid:
        return False
    fields = line.split()
    return len(fields) > 2 and fields[2] == pid

def has_package(line):
    return package in line or "deadsector.game" in line

app_lines = [line for line in lines if has_pid(line) or has_package(line)]
unity_lines = [line for line in lines if re.search(r"\bUnity\s*:|IL2CPP|Graphics|URP|Shader|shader|Scene|scene", line)]
crash_lines = [line for line in lines if re.search(
    r"FATAL EXCEPTION|AndroidRuntime|\bF DEBUG\b|\bE CRASH\b|UnityMain|SigSegv|SIGSEGV|signal \d+|backtrace:|tombstone|"
    r"UnsatisfiedLinkError|NoClassDefFoundError|Unable to initialize|dlopen|wrong ELF|libunity|libil2cpp|libmain",
    line, re.IGNORECASE)]
lifecycle_lines = [line for line in lines if re.search(
    r"ActivityTaskManager|ActivityManager|am_|Starting:|Resume|Paused|Destroyed|destroy|kill|ANR|"
    r"com\.deadsector\.game|deadsector\.game", line)]
for name, selected in (
    ("app-logcat.txt", app_lines),
    ("unity-logcat.txt", unity_lines),
    ("crash-logcat.txt", crash_lines),
    ("activity-logcat.txt", lifecycle_lines),
):
    (root / name).write_text("\n".join(selected) + ("\n" if selected else ""))
(root / "app-pid.txt").write_text(pid + "\n" if pid else "")
PY
    # Preserve the startup image when interaction captures have already run;
    # otherwise retain the original startup fallback for early failures.
    if [ -s "$OUT_DIR/startup.png" ]; then
        capture_screenshot final
    else
        capture_screenshot startup
    fi
    record "capture-end"
}
trap 'capture_diagnostics' EXIT

sample_process() {
    local label="$1"
    local raw=""
    raw="$(timeout 5 adb shell pidof "$PACKAGE" 2>/dev/null | tr -d '\r' | awk 'NR == 1 {print $1}')"
    if [ -n "$raw" ]; then
        if [ -n "$APP_PID" ] && [ "$APP_PID" != "$raw" ]; then
            PROCESS_RESTARTED=1
            record "process-restarted:$APP_PID->$raw"
        fi
        APP_PID="$raw"
        PROCESS_WAS_SEEN=1
        printf '%s\n' "$raw" > "$OUT_DIR/app-pid.txt"
    elif [ -n "$APP_PID" ]; then
        PROCESS_EXITED=1
        record "process-exited:$APP_PID"
    fi
    printf '%s,%s,%s,%s,%s\n' "$(now)" "$label" "${raw:-none}" "$PROCESS_WAS_SEEN" "$PROCESS_EXITED" >> "$OUT_DIR/process-monitor.csv"
}

capture_save_state() {
    local label="$1"
    local save_path="/data/user/0/$PACKAGE/files/dead-sector-save.json"
    timeout 10 adb exec-out run-as "$PACKAGE" cat "$save_path" > "$OUT_DIR/save-$label.json" 2> "$OUT_DIR/save-$label.error.txt" || true
    # A non-debuggable APK rejects run-as. Try the emulator's shell and su
    # before declaring the state unavailable; retain every raw response.
    if ! grep -q '"payload"' "$OUT_DIR/save-$label.json"; then
        timeout 10 adb shell cat "$save_path" > "$OUT_DIR/save-$label.json" 2>> "$OUT_DIR/save-$label.error.txt" || true
    fi
    if ! grep -q '"payload"' "$OUT_DIR/save-$label.json"; then
        # AOSP su accepts `su [UID] [COMMAND]`; it does not accept `-c`.
        timeout 10 adb shell su 0 cat "$save_path" > "$OUT_DIR/save-$label.json" 2>> "$OUT_DIR/save-$label.error.txt" || true
    fi
    if grep -q '"payload"' "$OUT_DIR/save-$label.json"; then
        printf 'read\n' > "$OUT_DIR/save-$label.status.txt"
    else
        printf 'unavailable\n' > "$OUT_DIR/save-$label.status.txt"
    fi
}

gameplay_tap() {
    local label="$1"
    local x="$2"
    local y="$3"
    record "input:$label:$x,$y"
    timeout 10 adb shell input tap "$x" "$y" > "$OUT_DIR/input-$label.txt" 2>&1 || true
}

capture_gameplay_interactions() {
    if [ "$STARTUP_OK" -ne 1 ]; then
        printf 'not-run: main menu was not ready\n' > "$OUT_DIR/interaction-status.txt"
        return
    fi

    local size width height coords
    size="$(timeout 10 adb shell wm size 2>/dev/null | tr -d '\r' | grep -oE '[0-9]+x[0-9]+' | tail -1)"
    if [ -z "$size" ]; then
        size="1080x2400"
    fi
    width="${size%x*}"
    height="${size#*x}"
    coords="$(python3 - "$width" "$height" <<'PY'
import sys
width, height = (int(value) for value in sys.argv[1:3])
scale = min(1.5, max(0.60, width / 1080.0))
design_width = width / scale
design_height = height / scale

def point(x, y):
    return int(round(x * scale)), int(round(y * scale))

# GameUI uses design-space, top-left GUI rectangles. ADB input uses the
# same top-left screen coordinates; Unity converts touches internally.
points = [
    point(design_width / 2.0, 362),                 # START RAID
    point(design_width - 110, design_height - 120), # FIRE
    point(112, design_height - 112),               # joystick origin
    point(212, design_height - 112),               # joystick drag
    point(design_width - 275, design_height - 164),# RELOAD
]
print(" ".join(str(value) for pair in points for value in pair))
PY
)"
    local start_x start_y fire_x fire_y move_x move_y move_end_x move_end_y reload_x reload_y
    read -r start_x start_y fire_x fire_y move_x move_y move_end_x move_end_y reload_x reload_y <<< "$coords"
    printf 'width=%s height=%s coordinates=%s\n' "$width" "$height" "$coords" > "$OUT_DIR/interaction-coordinates.txt"
    printf 'run\n' > "$OUT_DIR/interaction-status.txt"

    gameplay_tap start-raid "$start_x" "$start_y"
    sleep 3
    sample_process raid-enter
    capture_state raid-enter
    capture_screenshot raid-enter
    capture_save_state raid-enter

    gameplay_tap fire "$fire_x" "$fire_y"
    sleep 1
    sample_process raid-fire
    capture_screenshot raid-fire

    record "input:move:$move_x,$move_y->$move_end_x,$move_end_y"
    timeout 10 adb shell input swipe "$move_x" "$move_y" "$move_end_x" "$move_end_y" 700 > "$OUT_DIR/input-move.txt" 2>&1 || true
    sleep 1
    sample_process raid-moved
    capture_screenshot raid-moved

    gameplay_tap reload "$reload_x" "$reload_y"
    sleep 3
    sample_process raid-reloaded
    capture_screenshot raid-reloaded
    capture_save_state raid-reloaded
    record "gameplay-interactions-complete"
}

emit_annotations() {
    python3 - "$OUT_DIR" "$APK" "$PACKAGE" "$BUILD_RUN_ID" "$STATUS" <<'PY'
import json
import pathlib
import sys

out = pathlib.Path(sys.argv[1])
apk, package, run_id, status = sys.argv[2:6]

def read(name):
    path = out / name
    return path.read_text(errors="replace") if path.exists() else ""

stats = read("screenshot-stats.json").strip() or "unavailable"
summary = read("diagnosis-summary.txt").strip() or "summary unavailable"
interesting = [line for line in read("logcat.txt").splitlines() if any(term in line.lower() for term in (
    "unity", "androidruntime", "fatal exception", "deadsector", "com.deadsector",
    "gfx", "urp", "shader", "f debug", "e crash", "signal", "backtrace"))]
report = [summary, "APK=%s package=%s run=%s status=%s screenshot=%s logcat_lines=%d" % (
    apk, package, run_id, status, stats, len(read("logcat.txt").splitlines()))]
report.extend(read("launch.txt").splitlines()[-8:])
report.extend(read("process-monitor.csv").splitlines()[-8:])
if interesting:
    report.append("--- targeted logcat (last 18) ---")
    report.extend(line[:300] for line in interesting[-18:])

def escape(value):
    value = value.replace("\x1b", "").replace("\x00", "")
    return value.replace("%", "%25").replace("\r", "%0D").replace("\n", "%0A")

print("::warning title=Android emulator diagnosis::" + escape("\n".join(report)))
PY
}

if [ -z "$APK" ]; then
    echo "::error::No APK found in $APK_DIR"
    exit 1
fi

unzip -Z1 "$APK" 2>/dev/null | grep -E '^(lib/|classes[0-9]*\.dex$|assets/bin/)' > "$OUT_DIR/apk-native-contents.txt" || true
for required_library in lib/arm64-v8a/libunity.so lib/x86_64/libunity.so; do
    if ! grep -Fqx "$required_library" "$OUT_DIR/apk-native-contents.txt"; then
        echo "::error::APK is missing $required_library; emulator ABI check failed"
        STATUS=1
    fi
done

printf 'elapsed_utc,label,pid,process_was_seen,process_exited\n' > "$OUT_DIR/process-monitor.csv"
record "diagnostic-start:run=$BUILD_RUN_ID:max_startup_seconds=$MAX_STARTUP_SECONDS"
if ! timeout 60 adb wait-for-device; then
    echo "::error::adb could not connect to the emulator"
    exit 1
fi
# adb wait-for-device can return before Android has finished booting. In that
# state the launcher can ANR and hide the Unity activity behind a system dialog.
if ! timeout 180 adb shell 'while [ "$(getprop sys.boot_completed)" != "1" ]; do sleep 2; done' > "$OUT_DIR/boot-wait.txt" 2>&1; then
    echo "::error::Android did not report sys.boot_completed"
    exit 1
fi
timeout 30 adb shell input keyevent KEYCODE_WAKEUP > "$OUT_DIR/boot-wake.txt" 2>&1 || true
timeout 30 adb shell am broadcast -a android.intent.action.CLOSE_SYSTEM_DIALOGS > "$OUT_DIR/boot-dialogs.txt" 2>&1 || true
record "boot-completed"
if ! timeout 120 adb install -r "$APK"; then
    echo "::error::APK installation failed"
    STATUS=1
else
    adb shell am force-stop "$PACKAGE" >/dev/null 2>&1 || true
    # Clear before launch and retain every buffer, including crash and system logs.
    timeout 20 adb logcat -b all -c > "$OUT_DIR/logcat-clear.txt" 2>&1 || true
    rm -f "$OUT_DIR/logcat-live.txt" "$OUT_DIR/logcat-error.txt" "$OUT_DIR/logcat.txt"
    # This is a continuous stream, not a bounded dump. stop_logcat() owns its
    # lifetime; wrapping it in `timeout 20` hides later Unity initialization.
    adb logcat -b all -v threadtime > "$OUT_DIR/logcat-live.txt" 2> "$OUT_DIR/logcat-error.txt" &
    LOGCAT_PID=$!
    printf '%s\n' "$LOGCAT_PID" > "$OUT_DIR/logcat-process.pid"
    record "logcat-started:pid=$LOGCAT_PID"
    capture_state pre-launch
    capture_screenshot pre-launch
    timeout 15 adb shell cmd package resolve-activity --brief -a android.intent.action.MAIN -c android.intent.category.LAUNCHER "$PACKAGE" > "$OUT_DIR/resolved-activity.txt" 2>&1 || true
    timeout 30 adb shell am start -W -n "$PACKAGE/com.unity3d.player.UnityPlayerActivity" > "$OUT_DIR/launch.txt" 2>&1 || true
    if grep -q 'Status: ok' "$OUT_DIR/launch.txt"; then
        ACTIVITY_OK=1
    else
        # Retry through the launcher only when the explicit activity start did not succeed.
        timeout 30 adb shell am start -W -a android.intent.action.MAIN -c android.intent.category.LAUNCHER -p "$PACKAGE" >> "$OUT_DIR/launch.txt" 2>&1 || true
        if grep -q 'Status: ok' "$OUT_DIR/launch.txt"; then
            ACTIVITY_OK=1
        fi
    fi
    # This is intentionally the first process sample after the launch command.
    sample_process launch
    capture_state launch
    capture_screenshot launch

    elapsed=0
    sample=0
    while [ "$elapsed" -le "$MAX_STARTUP_SECONDS" ]; do
        sample=$((sample + 1))
        sample_process "poll-$sample"
        if grep -q 'DEAD-SECTOR startup: Main menu ready' "$OUT_DIR/logcat-live.txt" 2>/dev/null; then
            STARTUP_OK=1
            record "main-menu-ready"
            break
        fi
        if grep -Eq 'F DEBUG.*com\.deadsector\.game|E CRASH.*com\.deadsector\.game|FATAL EXCEPTION.*com\.deadsector\.game' "$OUT_DIR/logcat-live.txt" 2>/dev/null; then
            CRASH_SEEN=1
            record "startup-crash-or-exception"
            break
        fi
        if [ "$PROCESS_EXITED" -eq 1 ]; then
            record "process-exited-before-startup"
            break
        fi
        if [ "$elapsed" -ge "$MAX_STARTUP_SECONDS" ]; then
            record "startup-timeout"
            break
        fi
        sleep "$POLL_SECONDS"
        elapsed=$((elapsed + POLL_SECONDS))
        if [ $((sample % 10)) -eq 0 ]; then
            capture_screenshot "startup-$elapsed"
        fi
    done

    # Give a successfully initialized process a short survival observation window.
    if [ "$STARTUP_OK" -eq 1 ]; then
        sleep 3
        sample_process post-startup
    fi
    capture_state before-dismiss
    capture_screenshot startup-with-dialog
    cp "$OUT_DIR/screenshots/startup-with-dialog.png" "$OUT_DIR/startup-with-dialog.png" 2>/dev/null || true

    # Never send Back to a launcher or an uninitialized activity.
    if [ "$STARTUP_OK" -eq 1 ] && grep -q 'ImmersiveModeConfirmation' "$OUT_DIR/window-before-dismiss.txt" 2>/dev/null; then
        timeout 10 adb shell input keyevent KEYCODE_BACK > "$OUT_DIR/dismiss.txt" 2>&1 || true
        sleep 3
        capture_state after-dismiss
        if grep -q 'ImmersiveModeConfirmation' "$OUT_DIR/window-after-dismiss.txt" 2>/dev/null; then
            timeout 10 adb shell input tap 540 2100 >> "$OUT_DIR/dismiss.txt" 2>&1 || true
            sleep 2
        fi
        sample_process after-dismiss
        capture_screenshot after-dismiss
    fi
    # Keep the menu image separate from the later gameplay images.
    capture_screenshot startup
    capture_gameplay_interactions
    stop_logcat
fi

capture_diagnostics
# A final dump can recover a marker if the continuous stream failed. Keep both
# the marker and any stream error visible rather than treating either as success.
if [ -f "$OUT_DIR/logcat.txt" ] && grep -q 'DEAD-SECTOR startup: Main menu ready' "$OUT_DIR/logcat.txt"; then
    STARTUP_OK=1
fi
if [ -f "$OUT_DIR/logcat.txt" ] && grep -Eq 'F DEBUG.*com\.deadsector\.game|E CRASH.*com\.deadsector\.game' "$OUT_DIR/logcat.txt"; then
    CRASH_SEEN=1
fi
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
            echo "::warning::Screenshot contains non-black pixels; this is not proof of visible game content."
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
if [ "$STARTUP_OK" -ne 1 ]; then
    echo "::error::Unity did not report that the main menu finished initializing."
    STATUS=1
fi
if [ -f "$OUT_DIR/logcat.txt" ] && grep -q 'DEAD-SECTOR could not find a supported shader' "$OUT_DIR/logcat.txt"; then
    echo "::error::Unity could not preserve/find a runtime shader."
    STATUS=1
fi
if [ "$CRASH_SEEN" -eq 1 ] || { [ -f "$OUT_DIR/logcat.txt" ] && grep -Eq 'F DEBUG.*com\.deadsector\.game|E CRASH.*com\.deadsector\.game' "$OUT_DIR/logcat.txt"; }; then
    echo "::error::Logcat contains a Unity native crash or app exception."
    STATUS=1
fi
if [ "$PROCESS_EXITED" -eq 1 ]; then
    echo "::error::The app process exited during the diagnostic observation window."
    STATUS=1
fi

# Write an explicit, non-speculative classification for the comparison report.
python3 - "$OUT_DIR" "$APK" "$PACKAGE" "$BUILD_RUN_ID" "$STATUS" "$ACTIVITY_OK" "$STARTUP_OK" "$PROCESS_WAS_SEEN" "$PROCESS_EXITED" "$PROCESS_RESTARTED" "$CRASH_SEEN" "$APP_PID" <<'PY'
import json
import pathlib
import re
import sys

root = pathlib.Path(sys.argv[1])
(apk, package, run_id, status, activity_ok, startup_ok, process_seen, process_exited, process_restarted, crash_seen, app_pid) = sys.argv[2:]

def read(name):
    path = root / name
    return path.read_text(errors="replace") if path.exists() else ""

lines = read("logcat.txt").splitlines()
def count(pattern):
    return sum(1 for line in lines if re.search(pattern, line, re.IGNORECASE))

stats = {}
try:
    stats = json.loads(read("screenshot-stats.json"))
except (ValueError, TypeError):
    pass
values = [
    "BUILD_RUN_ID=" + run_id,
    "APK=" + apk,
    "PACKAGE=" + package,
    "HARNESS_EXIT_STATUS=" + status,
    "ACTIVITY_START_OK=" + activity_ok,
    "APP_PID_LAST_SEEN=" + (app_pid or "none"),
    "PROCESS_WAS_SEEN=" + process_seen,
    "PROCESS_EXITED_DURING_OBSERVATION=" + process_exited,
    "PROCESS_RESTARTED=" + process_restarted,
    "UNITY_AWAKE_MARKER=" + ("yes" if any("DEAD-SECTOR startup: Awake" in line for line in lines) else "no"),
    "MAIN_MENU_READY_MARKER=" + ("yes" if any("DEAD-SECTOR startup: Main menu ready" in line for line in lines) else "no"),
    "SHADER_PRESERVATION_ERRORS=" + str(count(r"could not find a supported shader")),
    "FATAL_OR_JAVA_EXCEPTION_LINES=" + str(count(r"FATAL EXCEPTION|AndroidRuntime.*(?:Exception|Error)|NullReferenceException")),
    "NATIVE_CRASH_OR_APP_EXCEPTION_LINES=" + str(count(r"F DEBUG.*com\.deadsector\.game|E CRASH.*com\.deadsector\.game|UnityMain|SigSegv|backtrace:")),
    "SCREENSHOT_NONBLACK_PERCENT=" + str(stats.get("nonblack_percent", "unavailable")),
    "VISUAL_GAME_CONTENT_VERIFIED=no-automated-proof",
]
(root / "diagnosis-summary.txt").write_text("\n".join(values) + "\n")
PY

grep -Ei 'unity|androidruntime|fatal exception|deadsector|com\.deadsector|gfx|urp|shader|f debug|e crash|signal|backtrace' "$OUT_DIR/logcat.txt" 2>/dev/null | tail -100 > "$OUT_DIR/relevant-logcat.txt" || true
emit_annotations
exit "$STATUS"
