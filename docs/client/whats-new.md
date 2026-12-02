# What's new in 1.1.0

Trackpad Camera Control now works on Windows as well as on the Mac. Your settings and feel presets carry over: nothing to do but update.

## New

- **Windows support:** on Windows 10 or later with a Precision Touchpad, two-finger drag pans, pinch zooms, two-finger twist rotates, and Alt + two-finger drag orbits. Windows recognises the gestures itself, so they follow your Windows touchpad settings. [Install and first run](./install-and-first-run.md) lists what you need.
- **Two copies switched on:** when two copies of the mod are on at once (the Workshop copy and a local one, say), the game asks which to keep, so gestures are no longer counted twice.
- **Diagnostic log:** a tick box in the debug panel, off by default, that writes every gesture to the game's log when you need to report a problem. [Options](./options.md) has the details.

## Changed

- **The name:** the mod is now "Trackpad Camera Control" in Content Manager, without "(macOS)".
- **Gestures over a window:** a window you have not pressed on no longer takes your gestures; the camera moves under it. Press on a window and two fingers scroll it as before; press on the city to let it go. See [Camera controls](./camera-controls.md).
- **Linux:** the gestures cannot work there yet. The mod now says so when the game starts and offers to switch itself off.

## Fixed

- The debug panel no longer opens in the main menu when the mod is switched on; it belongs to a loaded city.
- Key labels in Options refresh after "Reset key mapping" and after clearing a binding.
- Problems the mod recovers from are written to the game's log once each, so a report can show what went wrong.

The full list is in the [changelog](https://github.com/betsalel-williamson/CSL-TrackpadCameraControl/blob/main/CHANGELOG.md).

## Known issues

- **Windows in a virtual machine on a Mac:** the Mac's own trackpad reaches Windows as a mouse, so the gestures do not work there. Play the Mac version, or hand a separate trackpad to the virtual machine. [Install and first run](./install-and-first-run.md) has the details.
- **Windows is new:** it has been tested on one setup, Windows 11 with an Apple Magic Trackpad. If a gesture misbehaves on your touchpad, tick Diagnostic log in the debug panel, repeat the gesture, and send the Copy report with your comment.
- **Windows, right-button drags:** a two-finger drag pans the camera; it does not act as a right-button drag. Mods that rotate on one, such as Move It, need your touchpad's own right-button press, or a mouse.
- **Linux:** not supported yet. The mod says so and offers to switch itself off.
- **Mac pointer:** after launch, or after the Steam overlay, the macOS arrow can show instead of the game's pointer. This comes from the game and Steam, not the mod. Shift-Tab into the overlay and back brings the game's pointer back.

## Enjoying the mod?

Please rate it, add it to your favorites and leave a comment on the [Workshop page](https://steamcommunity.com/sharedfiles/filedetails/?id=3796575080): it helps other players find it.
