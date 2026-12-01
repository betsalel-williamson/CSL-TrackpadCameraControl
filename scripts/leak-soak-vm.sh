#!/usr/bin/env bash
# Runtime leak soak for the Windows capture code, in the Parallels VM.
#
# Takes the capture source down and brings it up again many times (the "rearm" game-test
# step), and reports how the game process's handles, window-manager objects and memory moved.
# Every native resource the source holds is released and acquired on each cycle, so a leak in
# setup or teardown shows as a count that climbs with the cycles.
#
# It does not exercise gestures: those need fingers on a touchpad. Needs a dev build of the
# mod running with a city loaded (scripts/install-mod-vm.sh).
#
# Usage: scripts/leak-soak-vm.sh [--control] [cycles]      (default 200)
#   --control  the same waits with no re-arming: what the game does by itself in that time.
#              Memory that climbs as fast in the control is the game's, not the mod's.
set -euo pipefail
cd "$(dirname "$0")/.."
VM="${TCC_VM:-Windows 11}"
STEP="rearm"
if [ "${1:-}" = "--control" ]; then
  STEP=""
  shift
fi
CYCLES="${1:-200}"
BATCH=25

measure() {
  local script encoded
  script='$ProgressPreference="SilentlyContinue"
Add-Type -Namespace Tcc -Name Gui -MemberDefinition "[DllImport(`"user32.dll`")] public static extern uint GetGuiResources(IntPtr process, uint flags);"
$p = Get-Process Cities -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $p) { "NOGAME"; exit }
[GC]::Collect()
"{0} {1} {2} {3} {4}" -f $p.HandleCount, [Tcc.Gui]::GetGuiResources($p.Handle, 1), [Tcc.Gui]::GetGuiResources($p.Handle, 0), [int]($p.PrivateMemorySize64 / 1MB), $p.Threads.Count'
  encoded=$(printf '%s' "$script" | iconv -t UTF-16LE | base64 | tr -d '\n')
  # prlctl now and then returns nothing for a call; ask again.
  local out attempt
  for attempt in 1 2 3 4; do
    out=$(prlctl exec "$VM" --current-user powershell -NoProfile -EncodedCommand "$encoded" 2>/dev/null | tr -d '\r' | tail -1)
    case "$out" in
      NOGAME | [0-9]*\ [0-9]*\ [0-9]*\ [0-9]*\ [0-9]*) printf '%s\n' "$out"; return 0 ;;
    esac
    sleep 2
  done
  echo "0 0 0 0 0"
}

show() { # label, "handles user gdi mb threads"
  # shellcheck disable=SC2086
  set -- "$1" $2
  printf '%-22s handles=%-6s USER objects=%-5s GDI objects=%-5s private=%s MB  threads=%s\n' "$1" "$2" "$3" "$4" "$5" "$6"
}

before=$(measure)
[ "$before" = "NOGAME" ] && { echo "Cities is not running in the VM."; exit 2; }
show "before" "$before"

scenario=".tmp/leak-soak.uitest"
mkdir -p .tmp
{
  echo "name leak soak batch of $BATCH"
  for _ in $(seq "$BATCH"); do
    [ -n "$STEP" ] && echo "$STEP"
    echo "wait 0.4"
  done
  echo "expect-no-log-ever failed (reported once)"
} >"$scenario"

done_cycles=0
while [ "$done_cycles" -lt "$CYCLES" ]; do
  if ! TCC_UITEST_TIMEOUT=120 scripts/game-ui-test.sh --vm "$scenario" | grep -q '^PASS'; then
    echo "The rearm scenario failed after $done_cycles cycles (did the game crash?)."
    show "at failure" "$(measure)"
    exit 1
  fi
  done_cycles=$((done_cycles + BATCH))
  show "after $done_cycles cycles" "$(measure)"
done
