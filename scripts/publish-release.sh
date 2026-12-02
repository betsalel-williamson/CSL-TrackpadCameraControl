#!/usr/bin/env bash
# Publish this version's GitHub Release from this Mac: the tag, the mod's name as the title, the
# player-readable notes, and the release zip. CI does not do this: the mod needs the game to
# build. Run on the released commit of main, after scripts/package-release.sh.
# If the release already exists, its zip, title and notes are replaced.
# Usage: scripts/publish-release.sh
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
cd "$ROOT"
VERSION="$(node -p "require('$ROOT/package.json').version")"
TAG="v$VERSION"
ZIP="$ROOT/dist/TrackpadCameraControl-$VERSION.zip"
WORK="$(mktemp -d)"
trap 'rm -rf "$WORK"' EXIT

command -v gh >/dev/null || { echo "Needs the GitHub CLI (gh)." >&2; exit 1; }
[[ -f "$ZIP" ]] || { echo "No $ZIP: run scripts/package-release.sh first." >&2; exit 1; }
[[ -z "$(git status --porcelain)" ]] || { echo "Uncommitted changes: the zip would not match any commit." >&2; exit 1; }
[[ -z "$(ls .changeset/*.md 2>/dev/null | grep -v README.md)" ]] \
  || { echo "Changesets are still pending: merge the version PR first." >&2; exit 1; }
git fetch -q origin main
[[ "$(git rev-parse 'HEAD^{tree}')" == "$(git rev-parse 'origin/main^{tree}')" ]] \
  || { echo "This checkout is not what is on main: release from main." >&2; exit 1; }
[[ "$ZIP" -nt "$ROOT/package.json" ]] || { echo "The zip is older than package.json: package again." >&2; exit 1; }

unzip -q "$ZIP" RELEASE-NOTES.md -d "$WORK"
TITLE="Trackpad Camera Control $VERSION"
if gh release view "$TAG" >/dev/null 2>&1; then
  gh release upload "$TAG" "$ZIP" --clobber
  gh release edit "$TAG" --title "$TITLE" --notes-file "$WORK/RELEASE-NOTES.md"
else
  gh release create "$TAG" "$ZIP" --target "$(git rev-parse origin/main)" --title "$TITLE" \
    --notes-file "$WORK/RELEASE-NOTES.md"
fi
gh release view "$TAG" --json name,url,assets -q '.name + "  " + .url + "  " + ([.assets[].name] | join(", "))'
