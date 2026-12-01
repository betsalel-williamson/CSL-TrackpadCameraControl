# Workshop storefront

Paste-ready **Steam Workshop** and **Content Manager** title, description, and search keywords for Trackpad Camera Control. How to ship a Release and Share from a Mac: [Release process](./release-process.md). Announcement sequencing stays in [Community and marketing](./community-and-marketing.md). Naming identity: [Repository layout](./repository-layout.md).

## Naming policy

| Layer                                | Value                                                                             |
| ------------------------------------ | --------------------------------------------------------------------------------- |
| **Core display name** (durable)      | Trackpad Camera Control                                                           |
| **Workshop / Content Manager title** | Trackpad Camera Control                                                           |
| **Folder / assembly / repo**         | `TrackpadCameraControl` / `CSL-TrackpadCameraControl` — never rename for platform |

The title carried a `(macOS)` discoverability tag while macOS was the only platform with capture. Windows capture shipped, so the tag is gone: **update the same Workshop item**, retitle it, and keep the Workshop ID. Do not publish a second item. Copies installed from before still show the tag; the duplicate-copy alert recognises both.

## Workshop item

| Field                 | Value                                                             |
| --------------------- | ----------------------------------------------------------------- |
| **Published file ID** | `3796575080`                                                      |
| **URL**               | https://steamcommunity.com/sharedfiles/filedetails/?id=3796575080 |

Keep this ID for every Update. Never create a second Workshop item for another OS.

## Title

```text
Trackpad Camera Control
```

In-game `IUserMod.Name` / Options title is the same name, then the version:

```text
Trackpad Camera Control 1.1.0
```

## Short description

Use for `IUserMod.Description` and as the Workshop subtitle / first skim line:

```text
Trackpad camera — pan, pinch zoom, orbit. Middle-mouse orbit still works. macOS and Windows; Linux not supported yet.
```

## Workshop long description

Paste into the Workshop description field (adjust version notes as needed):

```text
Version 1.0.1 — fix Options/Content Manager showing 0.0.0 after rewrite cutover; product semver only on default builds.

macOS-only multitouch camera for Cities: Skylines I. Pan, pinch zoom, rotate, and Option-orbit from a laptop trackpad. A real mouse still works alongside (wheel zoom, middle-mouse orbit).

What you get
• Maps+ gestures: two-finger pan, pinch zoom, Option (⌥) + two-finger orbit, two-finger rotate for yaw / selection
• Sensitivities and feel presets hot-editable in Options
• Vanilla scroll-zoom suppressed on the precise trackpad path while enabled (mouse wheel still zooms)

Requires
• Cities: Skylines I
• Cities Harmony (required for vanilla camera suppress)
  https://steamcommunity.com/sharedfiles/filedetails/?id=2040656402
• macOS trackpad (AppKit capture)

Getting started
1. Subscribe to Cities Harmony and enable it in Content Manager
2. Subscribe to this mod and enable it
3. Load a city, click the game window so it is focused
4. Two-finger drag to pan, pinch to zoom, Option (⌥)+two-finger to orbit
5. Options → Trackpad Camera Control to change Sensitivity or Slow / Default / Fast

If gestures do nothing: keep the game focused; turn off Mission Control / three-finger swipes stealing the trackpad (player guide on GitHub).

Compatibility (tested platforms)
• AppKit gesture APIs are old; we only claim what we (or you) have playtested.
• Maintainer Pass: macOS 26.5.2 / Mac14,2 (M2 Air); macOS 26.6.2 / Mac17,6 — see GitHub QA checklist.
• Not yet a full OS matrix — older macOS that still runs CS1 may work but is unproven until reported.

Share your setup
• Leave a Workshop comment or open a GitHub issue with: macOS version, Mac model (or chip), built-in vs Magic Trackpad, and which gestures work (pan / pinch / orbit / rotate).
• That helps us expand the known-good list for everyone.

Not supported
• Windows and Linux in this release — the mod may appear in Content Manager, but trackpad gestures will not work. No “coming soon” promise here.

Scope
• Trackpad gesture input only — not a full camera suite (saved views, zoom-limit overhaul, free-cam).

Conflicts
• macOS Mission Control / system gestures can steal multitouch — see the player guide OS conflict notes on GitHub if gestures do nothing

Known issues (not caused by this mod)
• On Mac, Cities/Steam/Unity sometimes show the macOS arrow instead of (or on top of) the in-game cursor after launch, or after Shift-Tab to the Steam overlay and back. That handoff is a pre-existing Steam/Paradox launcher/Unity Mac quirk — this mod does not own or fix it in v1.
• Workaround: Shift-Tab out of the Steam overlay back into the game (or Cmd-Tab once) so the in-game cursor returns. Gestures still work when the game window is focused.

Source / issues
https://github.com/betsalel-williamson/CSL-TrackpadCameraControl
```

## Tags and SEO keywords

Primary (Workshop tags + description body + README):

`trackpad` · `touchpad` · `mac` · `macos` · `macbook` · `camera` · `pinch` · `orbit` · `pan` · `zoom` · `gesture` · `laptop` · `multitouch`

Secondary (description / README; Workshop tag limits may not fit all):

`middle mouse` · `mmb` · `Cities Skylines` · `CSL`

Do **not** add `windows` or `linux` as capability tags until those backends ship.

## Share dialog (not description body)

Set these in Content Manager **Share** / **Update** ([Release process](./release-process.md)):

| Field          | v1                                                                                                                                                                  |
| -------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Required items | [Cities Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=2040656402) only                                                                            |
| Preview        | Staging root `PreviewImage.png` beside `Content/` (512×512; ≤644×644). The title is drawn on by `scripts/preview-image.py` from `scripts/assets/preview-source.png` |
| Visibility     | Hidden or friends-only until splash readiness, then public                                                                                                          |

Do not put `PreviewImage.png` inside `Content/`. Sync staging from the live Mods install with `./scripts/stage-workshop-update.sh` ([Release process](./release-process.md)).

Do not mark [Skyve](https://steamcommunity.com/sharedfiles/filedetails/?id=2881031511) as required.

## Tested platforms (public claim)

Keep the Workshop **Compatibility** blurb honest: claim only rows that appear in [QA checklist — Known good platforms](./qa-checklist.md). Two maintainer Macs are **Pass** for v1; refresh Workshop copy when the claim changes.

Invite players (Workshop comments or GitHub issues) to report:

- macOS version (name + number)
- Mac model or chip (Apple silicon / Intel)
- Built-in trackpad vs Magic Trackpad
- Which of pan / pinch / Option-orbit / two-finger rotate worked

Fold solid reports into the QA known-good table and refresh the Workshop description when the claim changes.

## Rename (same Workshop item)

A second OS (Windows) has shipped. With the release that carries it:

1. Retitle the Workshop item to `Trackpad Camera Control` (drop `(macOS)`); the in-game title already has no tag.
2. Rewrite the short description first line for the new platforms.
3. Update this shard and `IUserMod` strings in the same release.
4. Change note example: `Title no longer macOS-only — <platform> trackpad now supported.`
5. Keep the existing Workshop ID; never create a duplicate item.

## Player guide site

The [client guide](../client/index.md) is published to GitHub Pages at `betsalel-williamson.github.io/CSL-TrackpadCameraControl` by `.github/workflows/pages.yml` (Astro Starlight in `site/`). Pages stay in `docs/client` and are written for players only: no build steps, flags, code names or links into the rest of `docs/`; `site/scripts/sync-docs.mjs` copies them in at build time. Preview locally with `npm --prefix site ci` then `npm --prefix site run dev` (Node 22.23.4 or newer).
