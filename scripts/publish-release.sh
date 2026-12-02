#!/usr/bin/env bash
# Finish the GitHub Release the Release workflow made for this version: give it the mod's name
# as its title, the player-readable notes, and the release zip.
# Usage: scripts/publish-release.sh     (after scripts/package-release.sh, on the released commit)
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
VERSION="$(node -p "require('$ROOT/package.json').version")"
ZIP="$ROOT/dist/TrackpadCameraControl-$VERSION.zip"
WORK="$(mktemp -d)"
trap 'rm -rf "$WORK"' EXIT

[[ -f "$ZIP" ]] || { echo "No $ZIP: run scripts/package-release.sh first." >&2; exit 1; }
gh release view "v$VERSION" >/dev/null || { echo "No v$VERSION release yet: merge to main first." >&2; exit 1; }
unzip -q "$ZIP" RELEASE-NOTES.md -d "$WORK"
gh release upload "v$VERSION" "$ZIP" --clobber
gh release edit "v$VERSION" --title "Trackpad Camera Control $VERSION" --notes-file "$WORK/RELEASE-NOTES.md"
gh release view "v$VERSION" --json name,url,assets -q '.name + "  " + .url + "  " + ([.assets[].name] | join(", "))'
