#!/usr/bin/env bash
# Build the release (non-dev) mod and zip it for the GitHub Release, with everything the Steam
# Workshop update needs:
#   TrackpadCameraControl/   the mod (what goes into the Workshop item's Content/ folder)
#   Steam/                   preview image and the paste-ready text (title, descriptions,
#                            change note, tags)
#   Guide/                   the player guide (docs/client) as Markdown, with its pictures
#   RELEASE-NOTES.md         this version's CHANGELOG.md section and the known issues
# Usage: scripts/package-release.sh     -> dist/TrackpadCameraControl-<package.json version>.zip
# Then:  gh release upload v<version> dist/TrackpadCameraControl-<version>.zip
#        (the Release workflow has already made the tag and the release)
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
VERSION="$(node -p "require('$ROOT/package.json').version")"
OUT="$ROOT/dist"
STAGE="$(mktemp -d)"
trap 'rm -rf "$STAGE"' EXIT

# Release build (no --dev), deployed into a scratch Mods folder: a copy in the game's own Mods
# folder shows as a local mod with Share, and Share publishes a second Workshop item.
CITIES_MODS="$STAGE/mods" bash "$ROOT/scripts/install-mod-local.sh" >/dev/null

BUILT="$STAGE/mods/TrackpadCameraControl"
mkdir -p "$STAGE/TrackpadCameraControl" "$OUT"
for f in TrackpadCameraControl.dll TrackpadCameraControl.Core.dll \
  TrackpadCameraControl.Gestures.dll CitiesHarmony.API.dll PreviewImage.png; do
  [[ -f "$BUILT/$f" ]] || { echo "The build did not produce $f" >&2; exit 1; }
  cp "$BUILT/$f" "$STAGE/TrackpadCameraControl/"
done

node "$ROOT/scripts/release-texts.mjs" "$VERSION" "$STAGE"
mkdir -p "$STAGE/Guide"
cp "$ROOT/mod/PreviewImage.png" "$STAGE/Steam/"
cp "$ROOT"/docs/client/*.md "$STAGE/Guide/"
cp -R "$ROOT/docs/client/img" "$STAGE/Guide/img"

ZIP="$OUT/TrackpadCameraControl-$VERSION.zip"
rm -f "$ZIP"
(cd "$STAGE" && zip -qr "$ZIP" TrackpadCameraControl Steam Guide RELEASE-NOTES.md)
echo "Packaged $ZIP"
unzip -l "$ZIP"
