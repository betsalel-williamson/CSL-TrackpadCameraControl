# Install and first run

## What you need

- Cities: Skylines (the first game) on a Mac with a trackpad, or on Windows 10 or later with a Precision Touchpad.
- The **Harmony** mod, subscribed and enabled. Without it, a two-finger drag also zooms the camera.

On Windows, Alt takes the place of Option (`⌥`). On Linux the gestures do nothing yet: the mod says so when the game starts and offers to switch itself off. If you can help add Linux touchpad support, the project would like to hear from you at `github.com/betsalel-williamson/CSL-TrackpadCameraControl`.

Updating from 1.0? See [What's new](./whats-new.md).

## Install

1. Subscribe to Harmony on the Steam Workshop and enable it in Content Manager.
2. [Subscribe to Trackpad Camera Control](https://steamcommunity.com/sharedfiles/filedetails/?id=3796575080) and enable it in Content Manager.
3. Load a city. The gestures work in a city, not in the main menu.

## Try the gestures

Click the city once so the game has your input, then:

| Gesture                        | Camera                |
| ------------------------------ | --------------------- |
| Two-finger drag                | Pan                   |
| Pinch                          | Zoom                  |
| Two-finger twist               | Rotate                |
| Option (`⌥`) + two-finger drag | Orbit (turn and tilt) |

The gestures work straight away. To change how fast the camera moves, see [Options](./options.md).

While you are placing or moving a building, a two-finger twist turns the building, not the camera.

## The game's own controls still work

The mod only takes over two-finger trackpad scrolling. Everything else stays as it was:

- A mouse wheel still zooms.
- A middle-button drag still orbits.
- Edge scrolling, the keyboard camera keys (`W` `A` `S` `D`, `Q` `E`, `R` `F`, `Z` `X`) and a gamepad still move the camera. [Camera controls](./camera-controls.md) lists them beside the gestures.
- One-finger clicks and drags still use tools and windows.

## If the gestures do nothing

1. Wait a few seconds after the city loads, then try again.
2. Click the city so the game window has your input.
3. Check that both Harmony and Trackpad Camera Control are enabled in Content Manager.
4. If the pointer is over a window you have pressed on, your gestures scroll that window. Press on the city to give them back to the camera.

## Windows in a virtual machine on a Mac

If you run the Windows version of the game on a Mac through Parallels, the Mac's own trackpad does not work with this mod. Parallels passes it to Windows as a mouse, so Windows never sees a touchpad and the gestures arrive as plain wheel scrolling. No setting we have found changes this.

A separate Apple Magic Trackpad connected by cable and handed to the virtual machine does work, once Windows has a Precision Touchpad driver for it.

## If a two-finger drag also zooms

Harmony is missing or disabled. Enable it in Content Manager and restart the game.

## If the game says the mod is switched on twice

This happens when two copies are on at once, for example the Workshop copy and one you put in the Mods folder by hand. Each would move the camera, so every gesture would count twice. The game asks which copy to keep:

- **Yes** keeps the newer copy and switches the other off.
- **No** keeps the other copy.
- Closing the question changes nothing, and it comes back the next time a city loads.

## Turning the mod off

Disable Trackpad Camera Control in Content Manager. The game's camera goes back to how it was. There is no on/off switch in Options.
