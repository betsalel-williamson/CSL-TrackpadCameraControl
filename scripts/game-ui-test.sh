#!/usr/bin/env bash
# Runs scenarios inside the running game (needs a --dev build of the mod and a loaded city).
# Usage: scripts/game-ui-test.sh [tests/game-ui/x.uitest ...]   (no argument: every scenario)
# Each scenario is copied to the mod's trigger file; the mod runs it and logs
# "uitest: PASS name" or "uitest: FAIL name step N 'line': why". Exit code 1 if any fail.
# Steps and how it works: docs/developer/game-tests.md
set -euo pipefail
DATA="${TCC_GAME_DATA:-$HOME/Library/Application Support/Colossal Order/Cities_Skylines}"
LOG="${TMPDIR:-/tmp}"
LOG="${LOG%/}/trackpad-camera-control.log"
TIMEOUT="${TCC_UITEST_TIMEOUT:-60}"
cd "$(dirname "$0")/.."
if [ "$#" -eq 0 ]; then
  set -- tests/game-ui/*.uitest
fi
[ -f "$LOG" ] || {
  echo "No mod log at $LOG. Is the game running with a --dev build (scripts/install-mod-local.sh --dev)?"
  exit 2
}

failed=0
for scenario in "$@"; do
  start=$(wc -c <"$LOG" | tr -d ' ')
  cp "$scenario" "$DATA/TrackpadCameraControl.uitest"
  result=""
  end=$((SECONDS + TIMEOUT))
  while [ "$SECONDS" -lt "$end" ]; do
    result=$(tail -c "+$((start + 1))" "$LOG" | grep -E "uitest: (PASS|FAIL)" | head -1 || true)
    [ -n "$result" ] && break
    sleep 1
  done
  tail -c "+$((start + 1))" "$LOG" | grep "uitest: " | grep -vE "uitest: (PASS|FAIL)" | sed 's/^.*uitest: /    /' || true
  if [[ "$result" == *"uitest: PASS"* ]]; then
    echo "PASS  $scenario"
  else
    echo "FAIL  $scenario  ${result#*uitest: FAIL }"
    if [ -z "$result" ]; then
      echo "      (no result after ${TIMEOUT}s: is the --dev build loaded and switched on?)"
      rm -f "$DATA/TrackpadCameraControl.uitest"
    fi
    failed=1
  fi
done
exit "$failed"
