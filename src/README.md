# Gesture library (`TrackpadCameraControl.Gestures`)

Unity-reusable middle stack layer: `GestureFrame`, `IGestureSource`, AppKit backend, inject seam.

- No `ICities` / Colossal / Harmony / Feel / Maps+ types
- CSL mod references this project and wires an `IGestureSource`
- See features _Under the hood_ and ADR 0006

## Core library (`TrackpadCameraControl.Core`)

Everything in the mod that needs no game type: policy, feel and settings, camera math, logging, and the models behind the Options page and Debug panel.

- No `ICities` / Colossal / Unity / Harmony references; `npm run sa:rewrite:layer-import` enforces it
- Reaches the game only through `GameServices` hooks that the mod fills in
- The unit tests reference this project
