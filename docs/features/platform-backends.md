# Platform backends

## Intent

Keep product language and Options **platform-neutral**. Isolate OS capture behind one shared primitive/frame contract in the [gesture library](../glossary/gesture-library.md). The [mod surface](../glossary/mod-surface.md) only selects and connects an `IGestureSource` — it does not own AppKit P/Invoke ([ADR 0006](./adr/0006-gesture-library-vs-mod-surface.md)).

## Policy

| Layer                                      | Stance                                         |
| ------------------------------------------ | ---------------------------------------------- |
| Features, client Outcomes, settings schema | No required OS brand in the capability story   |
| v1 shipping backend                        | **macOS AppKit** — only validated Capture path |
| Windows                                    | **Direct Manipulation** + recogniser — preview |
| Linux                                      | Stub; not supported                            |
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
- **When a rotation counts:** fingers turn a little in any pinch or pan. Rotation is passed on once it has added up to about 8°, never after Windows has called the gesture a pan, and never while a flick coasts — the hold-back AppKit applies before it sends rotate events.
- **Vanilla wheel:** once the contact is taken Windows sends no wheel messages for the gesture, and the trackpad-scroll suppress is raised only while a gesture runs. A real mouse wheel stays vanilla.
- **In-process, managed only:** Direct Manipulation is called through its COM vtables directly (the game's Mono runtime has no dependable COM interop), on the game window's own thread. No native helper, no Accessibility-style permission.
- **Gesture library version:** the library's assembly version changes every build. The game keeps every assembly it has loaded and resolves the mod's reference by name and version, so a fixed version binds a reloaded mod to a stale copy.
- **Validated on:** a Magic Trackpad passed through to Windows 11 on ARM in a virtual machine. A laptop's built-in Precision Touchpad is expected to behave the same and is not yet checked.

## Linux (stub)

- Runtime **noop** `IGestureSource` when no capture exists (or Connect fails). Detect Mac via OS / AppKit **framework directory** — do not use `File.Exists` on the AppKit binary (dyld shared cache makes that path a broken symlink). The mod **stays enabled**: Options and Debug open; gestures no-op; vanilla mouse wheel and middle-mouse orbit remain. Do **not** crash Content Manager / city load — never retry AppKit construction in the enable catch.
- Future: a Linux backend mapped to the same primitives.

## Acceptance

- High-level feature shards describe trackpads and feel presets, not “Mac-only product.”
- README and client install state which backends ship today without rewriting the capability contract.
- Durable docs do not treat a C helper binary or socket host as the Capture path.
- v1: AppKit (+ inject harness) live in the gesture library; the mod wires the source only.
