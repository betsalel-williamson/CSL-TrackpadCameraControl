#!/usr/bin/env bash
# Runs scenarios inside the running game (needs a --dev build of the mod and a loaded city).
# Usage: scripts/game-ui-test.sh [--vm] [tests/game-ui/x.uitest ...]   (no argument: every scenario)
#   --vm  run against the Windows game in a Parallels VM (TCC_VM, default "Windows 11")
# Each scenario is copied to the mod's trigger file; the mod runs it and logs
# "uitest: PASS name" or "uitest: FAIL name step N 'line': why". Exit code 1 if any fail.
# Steps and how it works: docs/developer/game-tests.md
set -euo pipefail
DATA="${TCC_GAME_DATA:-$HOME/Library/Application Support/Colossal Order/Cities_Skylines}"
LOG="${TMPDIR:-/tmp}"
LOG="${LOG%/}/trackpad-camera-control.log"
TIMEOUT="${TCC_UITEST_TIMEOUT:-60}"
VM=""
cd "$(dirname "$0")/.."
if [ "${1:-}" = "--vm" ]; then
  VM="${TCC_VM:-Windows 11}"
  shift
fi
if [ "$#" -eq 0 ]; then
  set -- tests/game-ui/*.uitest
fi

# Windows game in a Parallels VM: hand the scenario over and wait for its result there.
# Prints every "uitest: " line the mod logged for it.
run_in_vm() {
  local scenario_b64 script encoded out attempt
  scenario_b64=$(base64 <"$1" | tr -d '\n')
  script="\$ProgressPreference='SilentlyContinue'
\$log = Join-Path \$env:TEMP 'trackpad-camera-control.log'
if (-not (Test-Path \$log)) { Write-Output 'NOLOG'; exit 0 }
\$start = (Get-Content \$log).Count
\$trigger = Join-Path \$env:LOCALAPPDATA 'Colossal Order\\Cities_Skylines\\TrackpadCameraControl.uitest'
[IO.File]::WriteAllBytes(\$trigger, [Convert]::FromBase64String('${scenario_b64}'))
for (\$i = 0; \$i -lt ${TIMEOUT}; \$i++) {
  Start-Sleep -Seconds 1
  \$new = Get-Content \$log | Select-Object -Skip \$start
  if (\$new | Select-String 'uitest: (PASS|FAIL)') { break }
}
if (-not (\$new | Select-String 'uitest: (PASS|FAIL)')) { Remove-Item \$trigger -ErrorAction SilentlyContinue }
\$new | Select-String 'uitest: ' | ForEach-Object { \$_.Line }"
  encoded=$(printf '%s' "$script" | iconv -t UTF-16LE | base64 | tr -d '\n')
  for attempt in 1 2 3; do
    if out=$(prlctl exec "$VM" --current-user powershell -NoProfile -EncodedCommand "$encoded" 2>&1) &&
      [[ "$out" != *PrlJob_* ]]; then
      printf '%s\n' "$out" | tr -d '\r'
      return 0
    fi
    sleep 2
  done
  return 1
}

report() { # scenario, lines logged for it
  local scenario="$1" lines="$2" result
  result=$(printf '%s\n' "$lines" | grep -E "uitest: (PASS|FAIL)" | head -1 || true)
  printf '%s\n' "$lines" | grep "uitest: " | grep -vE "uitest: (PASS|FAIL)" | sed 's/^.*uitest: /    /' || true
  if [[ "$result" == *"uitest: PASS"* ]]; then
    echo "PASS  $scenario"
    return 0
  fi
  echo "FAIL  $scenario  ${result#*uitest: FAIL }"
  if [ -z "$result" ]; then
    echo "      (no result after ${TIMEOUT}s: is the --dev build loaded and switched on?)"
  fi
  return 1
}

failed=0
if [ -n "$VM" ]; then
  for scenario in "$@"; do
    lines=$(run_in_vm "$scenario") || lines=""
    if [ "$lines" = "NOLOG" ]; then
      echo "No mod log in the VM. Is the game running with a dev build (scripts/install-mod-vm.sh)?"
      exit 2
    fi
    report "$scenario" "$lines" || failed=1
  done
  exit "$failed"
fi

[ -f "$LOG" ] || {
  echo "No mod log at $LOG. Is the game running with a --dev build (scripts/install-mod-local.sh --dev)?"
  exit 2
}

for scenario in "$@"; do
  start=$(wc -c <"$LOG" | tr -d ' ')
  cp "$scenario" "$DATA/TrackpadCameraControl.uitest"
  lines=""
  end=$((SECONDS + TIMEOUT))
  while [ "$SECONDS" -lt "$end" ]; do
    lines=$(tail -c "+$((start + 1))" "$LOG")
    printf '%s\n' "$lines" | grep -qE "uitest: (PASS|FAIL)" && break
    sleep 1
  done
  if ! report "$scenario" "$lines"; then
    printf '%s\n' "$lines" | grep -qE "uitest: (PASS|FAIL)" || rm -f "$DATA/TrackpadCameraControl.uitest"
    failed=1
  fi
done
exit "$failed"
