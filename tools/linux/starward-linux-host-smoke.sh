#!/usr/bin/env bash
set -euo pipefail
repo_root=$(git rev-parse --show-toplevel)
cd "$repo_root"
rtk dotnet build src/Starward/Starward.csproj -c Release --no-restore -p:Optimize=false >/dev/null
scratch=$(mktemp -d "${TMPDIR:-/tmp}/starward-linux.XXXXXX")
trap 'status=$?; if (( status == 0 )); then rm -rf -- "$scratch"; else printf "Smoke failed; artifacts retained at %s\n" "$scratch" >&2; for log in "$scratch"/*.log; do [[ -f "$log" ]] || continue; printf "%s\n" "--- $log ---" >&2; cat "$log" >&2; done; fi' EXIT
binary="$repo_root/src/Starward/bin/Release/net11.0-desktop/Starward.Linux.dll"
root="$scratch/data"
export WAYLAND_DISPLAY='' XDG_SESSION_TYPE=x11
export HTTP_PROXY=http://127.0.0.1:1 HTTPS_PROXY=http://127.0.0.1:1 http_proxy=http://127.0.0.1:1 https_proxy=http://127.0.0.1:1 NO_PROXY=localhost,127.0.0.1
xvfb-run -a -s '-screen 0 1600x900x24' bash -eu -c '
  scratch=$1; root=$2; binary=$3
  openbox --sm-disable >"$scratch/openbox.log" 2>&1 & WM_PID=$!
  trap '"'"'kill "$WM_PID" 2>/dev/null || true'"'"' EXIT
  sleep .5
  kill -0 "$WM_PID"
  launch() { local log=$1; shift; dotnet "$binary" "$@" >"$log" 2>&1 & APP_PID=$!; }
  stop_app() { if [[ -n "${APP_PID:-}" ]] && kill -0 "$APP_PID" 2>/dev/null; then kill "$APP_PID"; wait "$APP_PID" 2>/dev/null || true; fi; APP_PID=; }
  wait_log() { for _ in {1..150}; do grep -Fq -- "$2" "$1" && return 0; [[ -n "${APP_PID:-}" ]] && ! kill -0 "$APP_PID" 2>/dev/null && { cat "$1" >&2; return 1; }; sleep .1; done; cat "$1" >&2; return 1; }
  wait_window() { for _ in {1..150}; do for id in $(xdotool search --onlyvisible --name ".*" 2>/dev/null || true); do [[ "$(xdotool getwindowname "$id" 2>/dev/null || true)" == *"Starward"* ]] && { printf "%s\n" "$id"; return 0; }; done; sleep .1; done; return 1; }
  wait_main_window() { for _ in {1..150}; do for id in $(xdotool search --onlyvisible --name "^Starward$" 2>/dev/null || true); do [[ "$(xdotool getwindowname "$id" 2>/dev/null || true)" == "Starward" ]] && { printf "%s\n" "$id"; return 0; }; done; sleep .1; done; return 1; }
  launch "$scratch/first.log" --data-dir "$root"
  first_pid=$APP_PID
  wait_log "$scratch/first.log" "Starward.Linux ready"
  sleep 2
  window=$(wait_main_window); kill -0 "$first_pid"; ! grep -Fq "Starward.Linux startup failed:" "$scratch/first.log"; xdotool getwindowgeometry "$window"; import -window "$window" "$scratch/first.png"; test -s "$scratch/first.png"
  if xdotool search --onlyvisible --name "^Starward · Update$" >/dev/null 2>&1; then
    echo "Unsupported post-update WebView window blocked the main UI" >&2
    exit 1
  fi
  # Click between the two real launcher provider tabs and compare rendered states.
  xdotool mousemove --window "$window" 200 641 click 1
  sleep .5
  import -window "$window" "$scratch/hoyoverse.png"
  if magick compare -metric AE "$scratch/first.png" "$scratch/hoyoverse.png" null: 2>/dev/null; then
    echo "HoYoverse provider click did not change the rendered selection" >&2
    exit 1
  fi
  # With no selected game the back button must not hide the only usable surface.
  xdotool mousemove --window "$window" 28 30 click 1
  sleep .5
  import -window "$window" "$scratch/back.png"
  heading_mean=$(magick "$scratch/back.png" -crop 520x96+48+52 +repage -colorspace Gray -format "%[fx:mean]" info:)
  if ! awk -v mean="$heading_mean" "BEGIN { exit !(mean > 0.015) }"; then
    echo "Back click hid the launcher selection surface with no game selected" >&2
    exit 1
  fi
  kill -0 "$first_pid"
  printf "main UI interaction: provider tab switch and safe no-game back navigation passed\\n"
  test "$(sqlite3 "$root/StarwardDatabase.db" "PRAGMA user_version;")" = 24
  test "$(sqlite3 "$root/GameFile.db" "PRAGMA user_version;")" = 1
  test "$(sqlite3 "$root/StarwardDatabase.db" "SELECT count(*) FROM sqlite_master WHERE type='"'"'table'"'"' AND name='"'"'GameEntry'"'"';")" = 1
  launch "$scratch/second.log" --data-dir "$root"
  wait "$APP_PID" || true
  grep -Fq "Forwarded to existing Starward.Linux instance" "$scratch/second.log"
  kill -0 "$first_pid"
  APP_PID=$first_pid
  stop_app
  printf "same data root: activation forwarded while primary remained alive\n"
  launch "$scratch/restart.log" --data-dir "$root"
   wait_log "$scratch/restart.log" "Starward.Linux ready"; wait_main_window >/dev/null; stop_app
  printf "restart: existing isolated database reopened at schema v24\n"
  mkdir "$scratch/foreign"; printf "keep me\n" > "$scratch/foreign/keep.txt"
  launch "$scratch/foreign.log" --data-dir "$scratch/foreign"
  wait_log "$scratch/foreign.log" "Refusing to initialize a non-empty directory not owned by this Linux host."
  wait_window >/dev/null
  stop_app; test "$(cat "$scratch/foreign/keep.txt")" = "keep me"
  printf "foreign non-empty directory: rejected and contents preserved\n"
' _ "$scratch" "$root" "$binary"
printf 'All formal Starward.Linux smoke checks passed; disposable data removed.\n'
