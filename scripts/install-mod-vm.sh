#!/usr/bin/env bash
# Build the mod on the Mac and install it into Cities: Skylines inside a Parallels
# Windows VM. Nothing is compiled in Windows: the net35 DLLs built here load there as-is.
#
# Usage: scripts/install-mod-vm.sh [--launch] [--log] [--no-build] [--release]
#   --launch    start the game afterwards (directly, skipping the Paradox launcher,
#               which does not open a window on Windows-on-ARM)
#   --log       print the tail of the mod's dev log from the VM and exit
#   --no-build  install what is already in mod/bin
#   --release   build as it ships: no dev tools, no dev log, product version in the title
#               (the in-game scenarios need a dev build, the default)
# Env: TCC_VM (default "Windows 11"), CitiesManaged (Mac game's Managed folder).
#
# First run adds one read-only Parallels shared folder ("tcc-stage") pointing at
# .tmp/vm-stage in this checkout; Windows sees it as \\Mac\tcc-stage.
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
export PATH="${HOME}/.dotnet:${PATH}"
VM="${TCC_VM:-Windows 11}"
SHARE="tcc-stage"
STAGE="${ROOT}/.tmp/vm-stage"
MANAGED="${CitiesManaged:-${HOME}/Library/Application Support/Steam/steamapps/common/Cities_Skylines/Cities.app/Contents/Resources/Data/Managed}"
GAME_DIR='C:\Program Files (x86)\Steam\steamapps\common\Cities_Skylines'
STEAM_APP_ID=255710

LAUNCH=0
LOG_ONLY=0
BUILD=1
DEV_IDENTITY=true
for arg in "$@"; do
  case "$arg" in
    --launch) LAUNCH=1 ;;
    --log) LOG_ONLY=1 ;;
    --no-build) BUILD=0 ;;
    --release) DEV_IDENTITY=false ;;
    -h | --help)
      sed -n '2,15p' "$0" | sed 's/^# \{0,1\}//'
      exit 0
      ;;
    *)
      echo "Unknown option: $arg" >&2
      exit 1
      ;;
  esac
done

# Run PowerShell in the VM's logged-in desktop session. The script is passed base64
# encoded so quotes, ampersands and parentheses survive prlctl's argument handling.
vm_ps() {
  local encoded out attempt
  encoded=$(printf '%s' "\$ProgressPreference='SilentlyContinue'; $1" | iconv -t UTF-16LE | base64 | tr -d '\n')
  # prlctl now and then fails a call with a "PrlJob_..." error before running anything.
  for attempt in 1 2 3; do
    if out=$(prlctl exec "$VM" --current-user powershell -NoProfile -EncodedCommand "$encoded" 2>&1) &&
      [[ "$out" != *PrlJob_* ]]; then
      printf '%s\n' "$out" | tr -d '\r'
      return 0
    fi
    sleep 2
  done
  printf '%s\n' "$out" >&2
  return 1
}

if ! prlctl list --no-header -o status "$VM" 2>/dev/null | grep -q running; then
  echo "VM \"$VM\" is not running (set TCC_VM to pick another)." >&2
  exit 2
fi

if [[ "$LOG_ONLY" == "1" ]]; then
  vm_ps 'Get-Content (Join-Path $env:TEMP "trackpad-camera-control.log") -Tail 60'
  exit 0
fi

if [[ "$BUILD" == "1" ]]; then
  if [[ ! -f "${MANAGED}/ICities.dll" ]]; then
    echo "ICities.dll not found at: ${MANAGED} (set CitiesManaged)." >&2
    exit 1
  fi
  # SkipModDeploy: do not also overwrite the Mac game's copy of the mod.
  dotnet build "${ROOT}/mod/TrackpadCameraControl.Rewrite.csproj" -c Release \
    "-p:CitiesManaged=${MANAGED}" -p:SkipModDeploy=true "-p:DevBuildIdentity=${DEV_IDENTITY}"
fi

OUT="${ROOT}/mod/bin/Release/net35"
rm -rf "$STAGE"
mkdir -p "$STAGE"
cp "${OUT}/TrackpadCameraControl.Rewrite.dll" "${STAGE}/TrackpadCameraControl.dll"
cp "${OUT}/TrackpadCameraControl.Core.dll" "${OUT}/TrackpadCameraControl.Gestures.dll" \
  "${OUT}/CitiesHarmony.API.dll" "$STAGE/"
cp "${ROOT}/mod/PreviewImage.png" "$STAGE/"

if ! prlctl list -i "$VM" | grep -q "^  ${SHARE} "; then
  echo "Adding read-only Parallels shared folder ${SHARE} -> ${STAGE}"
  prlctl set "$VM" --shf-host-add "$SHARE" --path "$STAGE" --mode ro >/dev/null
else
  prlctl set "$VM" --shf-host-set "$SHARE" --path "$STAGE" --mode ro >/dev/null
fi

vm_ps "
\$src = '\\\\Mac\\${SHARE}'
\$dst = Join-Path \$env:LOCALAPPDATA 'Colossal Order\\Cities_Skylines\\Addons\\Mods\\TrackpadCameraControl'
if (-not (Test-Path \$src)) { Write-Output \"Share \$src is not visible in Windows yet.\"; exit 3 }
New-Item -ItemType Directory -Force \$dst | Out-Null
# A running game reloads the mod when DLLs appear, not when they are overwritten in place.
Remove-Item (Join-Path \$dst '*.dll') -Force -ErrorAction SilentlyContinue
Start-Sleep -Seconds 2
Copy-Item (Join-Path \$src '*') \$dst -Force
Get-ChildItem \$dst | ForEach-Object { '  ' + \$_.Name + '  ' + \$_.Length + '  ' + \$_.LastWriteTime.ToString('HH:mm:ss') }
Write-Output \"Installed -> \$dst\"
"

if [[ "$LAUNCH" == "1" ]]; then
  vm_ps "
if (Get-Process Cities -ErrorAction SilentlyContinue) { Write-Output 'Cities is already running.'; exit 0 }
Get-Process 'Paradox Launcher' -ErrorAction SilentlyContinue | Stop-Process -Force
\$env:SteamAppId = '${STEAM_APP_ID}'; \$env:SteamGameId = '${STEAM_APP_ID}'
Start-Process (Join-Path '${GAME_DIR}' 'Cities.exe') -WorkingDirectory '${GAME_DIR}'
Write-Output 'Started Cities.exe (Steam must already be running in the VM).'
"
fi

echo "Mod log:  scripts/install-mod-vm.sh --log"
echo "A running game reloads the mod when the DLL changes; otherwise restart it."
