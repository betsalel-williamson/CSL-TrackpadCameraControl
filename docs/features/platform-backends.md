# Platform backends

## Intent

New to this? Read [how gestures reach the camera](./how-gestures-reach-the-camera.md) first: it explains what each backend does and why. This shard is the contract a backend must keep.

Keep product language and Options **platform-neutral**. Isolate OS capture behind one shared primitive/frame contract in the [gesture library](../glossary/gesture-library.md). The [mod surface](../glossary/mod-surface.md) only selects and connects an `IGestureSource` — it does not own AppKit P/Invoke ([ADR 0006](./adr/0006-gesture-library-vs-mod-surface.md)).

## Policy

| Layer                                      | Stance                                         |
| ------------------------------------------ | ---------------------------------------------- |
| Features, client Outcomes, settings schema | No required OS brand in the capability story   |
| v1 shipping backend                        | **macOS AppKit** — only validated Capture path |
| Windows                                    | **Direct Manipulation** + recogniser — preview |
| Linux                                      | None yet; the mod offers to switch itself off  |
| Contacts / IPC / socket bridge             | **Removed** from v1 — not in the ship tree     |

## Backend contract

A backend in the gesture library must:

- Emit the shared Capture primitive contract while the game is focused (when configured).
- Emit an **honest finger count** for the active contact set (lesson L4).
- Avoid deciding pan vs orbit vs zoom (Policy style resolve owns that).
- Fail soft when unsupported or disconnected (do not crash the game). Precise trackpad scroll suppress applies while the mod is on; mouse wheel and middle-mouse orbit remain vanilla — see [vanilla camera suppress](./vanilla-camera-suppress.md).

## macOS (v1)

- **AppKit (ship):** in-process AppKit local monitor (scroll / magnify / rotate) → the same primitives, implemented in the gesture library under `src/`. No Accessibility. Precise scroll deltas drive pan; non-precise (mouse wheel) are not mapped to pan. This is the **only** path playtested for v1.
- **Finger count:** AppKit reports two-finger contact for scroll/magnify/rotate events on the ship path. Maps+ seed chords use two-finger rows only.
- Maps+ orbit modifier defaults to Option (`⌥`).
- Maintainer E2E inject (`InjectGestureSource`) is a test seam only — not a player backend.

## Windows (preview)

- **Direct Manipulation:** Windows recognises two-finger pan and pinch on a Precision Touchpad and asks each window who takes the contact (`DM_POINTERHITTEST`). The gesture library answers for the game window, hands the contact to a Direct Manipulation viewport, and maps the transform Windows reports to the same primitives — the counterpart of the AppKit monitor and mapper. The library recognises nothing itself.
- **What a plain window gets instead:** without that answer Windows falls back to mouse-wheel messages (pan) and Ctrl+wheel (pinch). Windows Touch gestures (`WM_GESTURE`) and pointer contacts (`WM_POINTER`) are **not** delivered for a touchpad; they are touchscreen paths.
- **Twist:** Windows reports no two-finger rotate from a touchpad through any gesture message, and Direct Manipulation has no rotation. Windows' manipulation recogniser (Interaction Context) does recognise rotation from finger contacts, so the gesture library reads the touchpad's contacts from its raw HID reports and hands them to that recogniser; the rotation it reports becomes rotate frames. The library still recognises nothing itself.
- **Pinch or twist, not both:** Windows' recogniser reports scale and rotation together from the first movement, so a hard zoom would turn the camera and a twist would zoom. One of them owns each gesture until the fingers lift: a twist once the rotation adds up to about 8° and outweighs the pinch so far (the fingertips have travelled further around each other than apart or together), a pinch once the spread has changed by about 3% and outweighs the rotation. A gesture Windows calls a pan never rotates. On macOS AppKit makes this call before it sends its events.
- **Even zoom:** pinch is reported as the logarithm of the change in spread, so pinching in and out by the same finger travel zooms by the same amount.
- **Resting fingers:** a touchpad reports resting fingers wobbling by a fraction of a pixel, and one pixel of pan is a visible jump of the camera. From rest, pan starts only once the fingers have clearly moved about 2 pixels; movement short of that fades, so wobble never adds up to it. After a pan, a short run of near-still updates puts it back to rest. AppKit rejects this movement itself on macOS.
- **Lifting fingers:** fingers shift a pixel or two as they lift. A pan that starts from rest with less than about 6 pixels is held until the fingers keep moving, and dropped if they lift instead.
- **Smoothing:** Windows hands a gesture over in steps a rendered frame apart or more, far coarser than AppKit's events. Pan and pinch are not passed on as they arrive: each frame releases a share of what is still owed, so the camera glides through a step. Nothing is lost; the rest is released when the gesture ends.
- **Once per frame:** the mod asks Direct Manipulation for the gesture's movement once per rendered frame, from the game's main thread. A Windows timer is served only when the window has nothing else to do, which during a gesture was about twenty times a second and made pan and zoom step.
- **Vanilla wheel:** once the contact is taken Windows sends no wheel messages for the gesture, and the trackpad-scroll suppress is raised only while a gesture runs. A real mouse wheel stays vanilla.
- **In-process, managed only:** Direct Manipulation is called through its COM vtables directly (the game's Mono runtime has no dependable COM interop), on the game window's own thread. No native helper, no Accessibility-style permission.
- **Gesture library version:** the library's assembly version changes every build. The game keeps every assembly it has loaded and resolves the mod's reference by name and version, so a fixed version binds a reloaded mod to a stale copy.
- **Validated on:** a Magic Trackpad passed through to Windows 11 on ARM in a virtual machine. A laptop's built-in Precision Touchpad is expected to behave the same and is not yet checked.

### Known issue: a Mac's built-in trackpad under Parallels

- Parallels Desktop presents a Mac's built-in trackpad to a Windows guest as a mouse (its own absolute-pointer digitizer, HID usage `0D/01`), not as a touchpad. Windows has no Precision Touchpad to recognise gestures from, sends no `DM_POINTERHITTEST`, and the guest receives only wheel messages that Parallels synthesises on the Mac side. The Windows capture path therefore never starts; the game's own wheel zoom is what moves.
- No Parallels setting was found that exposes the built-in trackpad as a touchpad. The built-in trackpad is not a USB device, so it cannot be passed through.
- **Workaround used for development:** a Magic Trackpad on a cable, assigned to the VM as a USB device, with a Precision Touchpad driver installed in Windows (the trackpad's inbox driver exposes it as a mouse only). The VM's mouse must be in "optimise for games" mode or Parallels' pointer sync fights the trackpad's cursor.
- Not addressed: a wheel-message fallback for this case would give pan and zoom only, and cannot tell the trackpad from a real mouse wheel.

### Known limit: a button drag made with two fingers

Some mods act on a held mouse button plus pointer movement; Move It rotates its selection on a right-button drag. On macOS a two-finger click and drag is a real right-button drag, so this works without the mod. On Windows the mod does not turn a two-finger drag into one: where the touchpad reports a two-finger press and drag only as a pan, the camera pans and Move It does not rotate. Seen with a Magic Trackpad on a Precision Touchpad driver in a Parallels VM; a laptop's own touchpad, which usually gives a right-button drag from a press in its lower right corner, is not yet checked. Relocating with the game's own tool is not affected: a two-finger twist turns the building.

## Linux (none yet)

- No capture source: runtime **noop** `IGestureSource`. The mod stays loadable: Options and Debug open; gestures do nothing; vanilla mouse wheel and middle-mouse orbit remain. Do **not** crash Content Manager / city load.
- **The player is told.** Once the game's UI is up, the game's own Yes / No dialog says trackpad gestures work on macOS and Windows only, asks anyone who can help add Linux touchpad support to get in touch, and offers to switch the mod off. "No" leaves it on and is remembered, so the question is asked once. Wording: `UnsupportedPlatform` in the core library; dialog: `mod/Host/UnsupportedPlatformAlert.cs`.
- Future: a Linux backend mapped to the same primitives, reusing the conditioning layer.

## Layers in the gesture library

One shipped DLL carries every platform's code. Native calls live only under `Apple/` and `Windows/`; mappers and `Conditioning/` are plain code; `HostPlatform` in the core library is the one place that asks which system this is: it picks one platform object (`MacPlatform`, `WindowsPlatform` or `OtherPlatform`) when first asked, and everything that differs by system (the capture source, key names, the QA report's hardware and device lines, whether there is capture at all) is a member of that object. No other code branches on the system; a new difference is a new member. `npm run sa:rewrite:layer-import` enforces it. The reasons, with diagrams and sources, are in [how gestures reach the camera](./how-gestures-reach-the-camera.md).

## Acceptance

- High-level feature shards describe trackpads and feel presets, not “Mac-only product.”
- README and client install state which backends ship today without rewriting the capability contract.
- Durable docs do not treat a C helper binary or socket host as the Capture path.
- v1: AppKit (+ inject harness) live in the gesture library; the mod wires the source only.
