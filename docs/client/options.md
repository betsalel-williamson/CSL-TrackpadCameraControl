# Options

Open **Options → Trackpad Camera Control** to change how fast the camera moves. A change takes effect at once and is saved for you: there is nothing to apply, and no restart.

The title of the page shows the mod's name and version. Quote that version when you report a problem.

## What is on the page

The page has five sections, in this order.

| Section | What you can change                                                         |
| ------- | --------------------------------------------------------------------------- |
| General | Show debug panel, the feel preset list, **Save as…**, **Delete**, **Reset** |
| Zoom    | Sensitivity of the pinch                                                    |
| Pan     | Sensitivity of the two-finger drag, across and up-down separately           |
| Rotate  | Sensitivity of the two-finger twist                                         |
| Orbit   | Sensitivity of Option (`⌥`) + two-finger drag, turn and tilt separately     |

Under each of the four camera sections, two lines remind you how to make that move:

- **Gesture(s):** the trackpad gesture.
- **Keymapping(s):** the game's own keys and mouse buttons for the same move, as set in the game's Options. It reads **none** when the game has no key set.

## Sensitivity

A higher Sensitivity moves the camera further for the same finger movement. Each slider runs from about a tenth of the default to about twice the default, with the default in the middle.

How far the camera can tilt is set by the game, not by the mod.

**Reset** puts every Sensitivity back to the default.

## Feel presets

The list in General switches all the Sensitivity sliders at once: **Slow**, **Default**, **Fast**, or a preset you saved. See [Feel presets](./feel-presets.md).

## The debug panel

Tick **Show debug panel** to get a small floating window while a city is loaded. It has the same presets and Sensitivity settings as the Options page, so you can change a value and try the gesture without leaving the city.

If a slider in Options looks out of date after you changed it in the debug panel, close Options and open it again.

At the bottom of the debug panel:

- **Copy** puts the mod's version on the clipboard, to paste into a bug report. Tick **Include system info** to add your system and the mod versions.
- **Diagnostic log** is off unless you tick it, and is best left off for normal play. Ticked, the mod writes a line for every gesture to the game's log file, which helps work out why a gesture misbehaves on a particular trackpad. Untick it when you have what you need.

## When a menu or window is open

- While Options or another full-screen menu is open, the camera does not move. Two-finger scrolling belongs to the menu.
- Over a window you have pressed on, a two-finger drag scrolls that window.
- Over a window you have not pressed on, the camera moves as usual.
- Press on the city to give your gestures back to the camera.

## Try it out

1. Load a city and tick **Show debug panel**.
2. Pick **Slow** or **Fast** from the preset list, or drag a Sensitivity slider.
3. Make the gesture. The new value is already in use.
4. When it feels right, choose **Save as…** to keep it under a name of your own.
