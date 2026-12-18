#!/usr/bin/env bash
# An isolated build on a standard GitHub runner. No local engine installation.
set -euo pipefail
[[ ${GITHUB_ACTIONS:-} == true && -n ${RUNNER_TEMP:-} && -n ${GITHUB_WORKSPACE:-} ]] || exit 2
cd "$GITHUB_WORKSPACE"
scratch="$RUNNER_TEMP/landscape"
mkdir -p "$scratch/legal" "$scratch/views"
base=https://github.com/godotengine/godot/releases/download/4.8-stable
legal=https://raw.githubusercontent.com/godotengine/godot/6b1d9928daae3867beddb1110a99468b4b09cf34
fetch() {
  curl --fail --silent --show-error --location --retry 3 --proto '=https' "$1" -o "$2"
}
verify() {
  printf '%s  %s\n' "$1" "$2" | shasum -a 256 -c -
}
check_log() {
  if grep -Ei 'SCRIPT ERROR:|SHADER ERROR:|ObjectDB instances were leaked|^ERROR:|Parse Error:' "$1"; then exit 1; fi
}
for notice in LICENSE.txt COPYRIGHT.txt; do
  fetch "$legal/$notice" "$scratch/legal/$notice"
done

case "$1" in
  linux)
    # Reuse the pinned Linux editor already verified by the control checks.
    engine="$RUNNER_TEMP/Godot_v4.8-stable_linux.x86_64"
    python3 tools/stage_landscape.py "$scratch/project" "$scratch/legal" --probes
    cd "$scratch/project"
    "$engine" --headless --editor --quit 2>&1 | tee ../import.log
    check_log ../import.log
    timeout 150 "$engine" --verbose --headless --fixed-fps 60 --script res://landscape_probe.gd 2>&1 | tee ../route.log
    grep -Fx ISLAND_PROBE_OK ../route.log
    check_log ../route.log
    timeout 170 "$engine" --headless --fixed-fps 60 --script res://landscape_probe.gd -- --outing 2>&1 | tee ../outing.log
    grep -Fx ISLAND_PROBE_OK ../outing.log
    check_log ../outing.log
    ;;
  render)
    engine="$RUNNER_TEMP/Godot_v4.8-stable_linux.x86_64"
    cd "$scratch/project"
    export VIEW_DIR="$scratch/views"
    if ! command -v xvfb-run >/dev/null || ! compgen -G '/usr/share/vulkan/icd.d/lvp*.json' >/dev/null; then
      sudo apt-get -qq update
      sudo apt-get -qq install -y xvfb xauth mesa-vulkan-drivers
    fi
    timeout 240 xvfb-run -a -s "-screen 0 1280x800x24" "$engine" --verbose --windowed --resolution 1280x800 --rendering-method forward_plus \
      --rendering-driver vulkan --audio-driver Dummy --script res://landscape_probe.gd -- --views 2>&1 | tee ../render.log
    grep -Fx ISLAND_PROBE_OK ../render.log
    grep -F 'MOUSE_CHECK hud pause sensitivity resume recapture guided manual focus' ../render.log
    grep -F 'RENDER_CHECK forward_plus vulkan' ../render.log
    check_log ../render.log
    ;;
  mac)
    [[ $RUNNER_OS == macOS && $(uname -m) == arm64 ]]
    [[ $(df -Pk "$RUNNER_TEMP" | awk 'END {print $4}') -ge 4194304 ]]
    out="$RUNNER_TEMP/build"
    templates="$HOME/Library/Application Support/Godot/export_templates/4.8.stable"
    mkdir -p "$templates" "$out"
    python3 tools/stage_landscape.py "$scratch/project" "$scratch/legal"
    fetch "$base/Godot_v4.8-stable_macos.arm64.zip" "$scratch/editor.zip"
    verify dfeed8673bc0795672fd895cec7ec0b0a7fe11185b1bff75cfe9883af6f1868a "$scratch/editor.zip"
    ditto -x -k "$scratch/editor.zip" "$scratch"
    engine="$scratch/Godot.app/Contents/MacOS/Godot"
    fetch "$base/Godot_v4.8-stable_export_templates.tpz" "$scratch/templates.tpz"
    verify b8469c093e25fab3b78c8e3e12474cd962550116ba363eac7bb83adc9c730c78 "$scratch/templates.tpz"
    unzip -p "$scratch/templates.tpz" templates/macos.zip > "$templates/macos.zip"
    "$engine" --headless --path "$scratch/project" --editor --quit 2>&1 | tee "$scratch/import.log"
    check_log "$scratch/import.log"
    "$engine" --headless --path "$scratch/project" --export-release macOS "$out/Скіфія.app" 2>&1 | tee "$scratch/export.log"
    check_log "$scratch/export.log"
    python3 tools/package_prototype.py "$out/Скіфія.app" "$out/Skifia-Prototype-A.zip" | tee "$out/package.json"
    "$out/Скіфія.app/Contents/MacOS/Скіфія" --verbose --headless --fixed-fps 60 --quit-after 100 2>&1 | tee "$scratch/smoke.log"
    grep -F 'ISLAND_A_READY seed=1701 fps_cap=30 physics_hz=60 tiles=64 trees=1800 rocks=240' "$scratch/smoke.log"
    check_log "$scratch/smoke.log"
    # The hosted Metal device times out even when drawing is disabled.
    # Use AppKit with OpenGL for window input only. Leave the app preset on Metal.
    # Inject the test script into the staging tree only after exporting the app.
    cp tests/engine/landscape_probe.gd "$scratch/project/"
    python3 -c 'import subprocess, sys; subprocess.run(sys.argv[1:], check=True, timeout=90)' \
      "$engine" --path "$scratch/project" --windowed --resolution 960x600 --disable-render-loop \
      --rendering-method gl_compatibility --rendering-driver opengl3 \
      --audio-driver Dummy --script res://landscape_probe.gd -- --mouse 2>&1 | tee "$scratch/mouse.log"
    grep -F 'MOUSE_CHECK hud pause sensitivity resume recapture guided manual focus' "$scratch/mouse.log"
    grep -Fx ISLAND_PROBE_OK "$scratch/mouse.log"
    check_log "$scratch/mouse.log"
    ;;
  *) exit 2 ;;
esac
