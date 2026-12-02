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

The description for the item's page on Steam. It is kept here as plain text; `scripts/release-texts.mjs` turns it into Steam's markup (headings and lists) for the release zip, because plain text pasted on Steam loses its shape. Do not paste it into the game's Update dialog: that box keeps no line breaks, and takes the short description instead.

```text
Version 1.1.0 — Windows support. Precision Touchpad pan, pinch zoom, twist and Alt-orbit. The title no longer says "(macOS)".

Trackpad camera for Cities: Skylines I on macOS and Windows. Pan, pinch zoom, rotate and orbit from a laptop trackpad. A real mouse still works alongside (wheel zoom, middle-mouse orbit).

What you get
• Two-finger drag to pan, pinch to zoom, two-finger twist to rotate
• Orbit: Option (⌥) + two-finger drag on a Mac, Alt + two-finger drag on Windows
• While placing or relocating a building, twist turns the building instead of the camera
• Sensitivities and feel presets hot-editable in Options
• The game's own scroll-zoom is held back for trackpad scrolling while the mod is on (mouse wheel still zooms)

Requires
• Cities: Skylines I
• Cities Harmony
  https://steamcommunity.com/sharedfiles/filedetails/?id=2040656402
• macOS: any Mac trackpad
• Windows: Windows 10 or later and a Precision Touchpad (Settings → Bluetooth & devices → Touchpad shows the gesture options when you have one)

Getting started
1. Subscribe to Cities Harmony and enable it in Content Manager
2. Subscribe to this mod and enable it
3. Load a city, click the game window so it is focused
4. Two-finger drag to pan, pinch to zoom, twist to rotate, Option (⌥) or Alt + two-finger drag to orbit
5. Options → Trackpad Camera Control to change Sensitivity or Slow / Default / Fast

If gestures do nothing: keep the game focused. On a Mac, turn off Mission Control / three-finger swipes stealing the trackpad. On Windows, check the touchpad is a Precision Touchpad. The player guide has more.

Compatibility (tested platforms)
• We only claim what we (or you) have playtested.
• macOS: macOS 26.5.2 / Mac14,2 (M2 Air); macOS 26.6.2 / Mac17,6.
• Windows: Windows 11 on ARM with an Apple Magic Trackpad on a Precision Touchpad driver. Laptop touchpads are not yet tested by us — reports welcome.
• Windows inside Parallels on a Mac: the Mac's built-in trackpad reaches Windows as a mouse, so gestures do not work there. Play the Mac version, or use an external trackpad passed through to Windows.

Share your setup
• Leave a Workshop comment or open a GitHub issue with: OS version, computer model, which trackpad, and which gestures work (pan / pinch / orbit / rotate).
• That helps us expand the known-good list for everyone.

Not supported
• Linux — the mod says so when the game starts and offers to switch itself off. If you can help add Linux touchpad gesture support, please get in touch on GitHub.

Scope
• Trackpad gesture input only — not a full camera suite (saved views, zoom-limit overhaul, free-cam).

Conflicts
• macOS Mission Control / system gestures can steal multitouch — see the player guide if gestures do nothing

Known issues
• Windows is new and tested on one setup. If a gesture misbehaves on your touchpad, tick Diagnostic log in the debug panel, repeat it, and send the Copy report.
• Windows: a two-finger drag pans; it is not a right-button drag. Mods that rotate on one (Move It) need your touchpad's own right-button press, or a mouse.

Known issues (not caused by this mod)
• On Mac, Cities/Steam/Unity sometimes show the macOS arrow instead of (or on top of) the in-game cursor after launch, or after Shift-Tab to the Steam overlay and back. This is a Steam/launcher/Unity quirk on the Mac that the mod does not control.
• Workaround: Shift-Tab out of the Steam overlay back into the game (or Cmd-Tab once) so the in-game cursor returns. Gestures still work when the game window is focused.

A lot of work went into testing, but if you find a bug, please report it on GitHub (link below) with your mod list and the debug panel's Copy report (tick Include system info first). For a gesture that misbehaves, tick Diagnostic log in the debug panel, repeat the gesture, and attach the game's log file: Player.log in ~/Library/Logs/Unity on a Mac, output_log.txt in the game's Cities_Data folder on Windows.

Player guide: https://betsalel-williamson.github.io/CSL-TrackpadCameraControl/
Support on Discord, as best I can: https://discord.gg/HTav7ARPs2
Source and issues: https://github.com/betsalel-williamson/CSL-TrackpadCameraControl

Enjoying the mod? Please rate it, add it to your favorites and leave a comment: it helps other players find it.

Tags: trackpad · touchpad · mac · macos · macbook · windows · precision touchpad · camera · pinch · orbit · pan · zoom · gesture · laptop · multitouch
```

## Tags and SEO keywords

The Workshop page carries these as a `Tags:` line at the end of its description, because the game's Update dialog resets the item's Steam tags to `Mod` on every upload. That line and the Discord support link are part of the long description above: keep them there, or the next release drops them from the page.

Primary (Workshop tags + description body + README):

`trackpad` · `touchpad` · `mac` · `macos` · `macbook` · `windows` · `precision touchpad` · `camera` · `pinch` · `orbit` · `pan` · `zoom` · `gesture` · `laptop` · `multitouch`

Secondary (description / README; Workshop tag limits may not fit all):

`middle mouse` · `mmb` · `Cities Skylines` · `CSL`

Do **not** add `linux` as a capability tag until that backend ships.

## Share dialog (not description body)

Set these in Content Manager **Share** / **Update** ([Release process](./release-process.md)):

| Field          | Value                                                                                                                                                               |
| -------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Required items | [Cities Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=2040656402) only                                                                            |
| Preview        | Staging root `PreviewImage.png` beside `Content/` (512×512; ≤644×644). The title is drawn on by `scripts/preview-image.py` from `scripts/assets/preview-source.png` |
| Visibility     | Hidden or friends-only until splash readiness, then public                                                                                                          |

Do not put `PreviewImage.png` inside `Content/`. Sync staging from the live Mods install with `./scripts/stage-workshop-update.sh` ([Release process](./release-process.md)).

Do not mark [Skyve](https://steamcommunity.com/sharedfiles/filedetails/?id=2881031511) as required.

## Tested platforms (public claim)

Keep the Workshop **Compatibility** blurb honest: claim only setups a maintainer or a player report has confirmed. Two maintainer Macs and one Windows 11 on ARM setup (Magic Trackpad on a Precision Touchpad driver) are **Pass** for 1.1; refresh Workshop copy when the claim changes.

Invite players (Workshop comments or GitHub issues) to report:

- OS version (name + number)
- Computer model or chip
- Which trackpad (built-in, Magic Trackpad, other)
- Which of pan / pinch / orbit / two-finger rotate worked

Fold solid reports into the QA known-good table and refresh the Workshop description when the claim changes.

## Change notes

One per release, pasted into the Update dialog's change note. `scripts/release-texts.mjs` reads the block under the version being packaged.

### 1.1.0

```text
1.1.0 — Windows support: Precision Touchpad pan, pinch zoom, twist and Alt-orbit. Title no longer says (macOS). Asks which copy to keep when two are switched on. Gestures over a window you have not pressed on move the camera. Diagnostic log switch for troubleshooting.
```

## Updating the Workshop item for 1.1

Done once, with the Update that carries 1.1, on the same Workshop item:

1. Retitle the item to `Trackpad Camera Control` (drop `(macOS)`); the in-game title already has no tag.
2. Replace the short and long descriptions with the text in this shard.
3. Add the `windows` tag.
4. Paste the 1.1.0 change note.

The release zip carries all of these as text files under `Steam/` ([Release process](./release-process.md)).

## Player guide site

The [client guide](../client/index.md) is published to GitHub Pages at `betsalel-williamson.github.io/CSL-TrackpadCameraControl` by `.github/workflows/pages.yml` (Astro Starlight in `site/`). Pages stay in `docs/client` and are written for players only: no build steps, flags, code names or links into the rest of `docs/`; `site/scripts/sync-docs.mjs` copies them in at build time. Preview locally with `npm --prefix site ci` then `npm --prefix site run dev` (Node 22.23.4 or newer).
