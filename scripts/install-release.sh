#!/usr/bin/env bash
# Replace the local (dev) mod with the published GitHub Release build, ready to Update on the
# Steam Workshop. The existing install is moved to a backup outside the Mods folder.
# Usage: scripts/install-release.sh [tag | path/to/TrackpadCameraControl-x.y.z.zip]
#        (default: the latest release; a zip path installs a package built locally)
set -euo pipefail
REPO="betsalel-williamson/CSL-TrackpadCameraControl"
ARG="${1:-}"
CITIES="${CITIES_USER_DIR:-$HOME/Library/Application Support/Colossal Order/Cities_Skylines}"
MODS="$CITIES/Addons/Mods"
DEST="$MODS/TrackpadCameraControl"
BACKUPS="$CITIES/TrackpadCameraControl-backups"
WORK="$(mktemp -d)"
trap 'rm -rf "$WORK"' EXIT

if [[ -f "$ARG" ]]; then
  ZIP="$ARG"
else
  command -v gh >/dev/null || { echo "Needs the GitHub CLI (gh)." >&2; exit 1; }
  echo "Downloading ${ARG:-latest} release from $REPO…"
  if [[ -n "$ARG" ]]; then
    gh release download "$ARG" --repo "$REPO" --pattern 'TrackpadCameraControl-*.zip' --dir "$WORK"
  else
    gh release download --repo "$REPO" --pattern 'TrackpadCameraControl-*.zip' --dir "$WORK"
  fi
  ZIP="$(ls "$WORK"/TrackpadCameraControl-*.zip | head -1)"
fi

unzip -q "$ZIP" -d "$WORK/x"
for f in TrackpadCameraControl.dll TrackpadCameraControl.Core.dll \
  TrackpadCameraControl.Gestures.dll CitiesHarmony.API.dll PreviewImage.png; do
  [[ -f "$WORK/x/TrackpadCameraControl/$f" ]] || { echo "The release zip is missing $f" >&2; exit 1; }
done

if [[ -d "$DEST" ]]; then
  mkdir -p "$BACKUPS"
  BACKUP="$BACKUPS/TrackpadCameraControl-$(date +%Y%m%d-%H%M%S)"
  mv "$DEST" "$BACKUP"
  echo "Moved the existing install to $BACKUP"
fi

mkdir -p "$MODS"
cp -R "$WORK/x/TrackpadCameraControl" "$DEST"
echo "Installed $(basename "$ZIP") into $DEST:"
ls -1 "$DEST"
cat <<NEXT

Next (see docs/developer/release-process.md):
  Update the existing Workshop item from this folder. Never Share it: that makes a second item.
To go back to the dev build: scripts/install-mod-local.sh --dev
NEXT
