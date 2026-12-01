# Repository layout

Primary ship tree after the greenfield cutover. Stack layers: glossary _gesture library_ vs _mod surface_ (features ADR 0006).

## Tree

| Path         | Role                                                                      |
| ------------ | ------------------------------------------------------------------------- |
| `docs/`      | MDCP contracts (this docs tree)                                           |
| `src/`       | Two libraries with no Cities types: gestures and core                     |
| `mod/`       | The part that touches the game: adapters, UI windows, patches, `IUserMod` |
| `tests/`     | Behavior fixtures, capture-session coverage, static-analysis gates        |
| `scripts/`   | Install, format, SA gates, CI helpers                                     |
| `bootstrap/` | Historical pre-cutover prototype (reference / optional A/B install only)  |

There is no separate `rewrite/` tree — that work was promoted to the paths above.

## What builds without the game

| Project                              | Holds                                                                     | Needs the game |
| ------------------------------------ | ------------------------------------------------------------------------- | -------------- |
| `src/TrackpadCameraControl.Gestures` | Frame contract, AppKit capture, inject seam                               | No             |
| `src/TrackpadCameraControl.Core`     | Policy, feel and settings, camera math, logging, the Options/Debug models | No             |
| `mod/`                               | Camera and UI adapters, Options and Debug windows, Harmony patches        | Yes            |

The unit tests reference the two libraries, so they build and run anywhere, including CI. The mod project stops with an error when the game's assemblies are not found; there is no conditional compilation, so every file in `mod/` is always compiled together. CI does not build `mod/`: a break there shows up in a local build and in the game tests.

The core library reaches the game only through `GameServices`, a set of hooks (camera, selection, UI state, key labels, the Debug window) that the mod fills in from `mod/Host/GameWiring.cs` when it loads. Left empty, as in unit tests, each hook falls back to a stand-in that does nothing. `ModLifecycle` holds the game-free part of switching the mod on and off, which `Mod` calls and tests call directly.

Both the mod and the core library get a new assembly version on every build, so the game loads a rebuilt pair together.

## Reaching into the game

`mod/Apply/GameInternals.cs` is the only file that names the game's private members. It holds one group per game type (`Camera`, `BuildingPlacement`, `KeymappingPanel`, `Input`) with handles looked up once, and small helpers that do nothing when a handle is missing. After patching, `GameInternals.LogMissingOnce` writes one warning listing any member the game no longer has.

`mod/Host/Patcher.cs` applies each Harmony patch on its own (`TryPatch`), taking the game method from `GameInternals` and the mod's method from the `Patches` class. A missing game method or a failed patch is logged by name and costs only that patch. The log line `harmony: N of M patches applied` gives the count. When the mod is switched off it removes only the patches it applied, not every patch under its Harmony id.

No other file under `mod/` uses `BindingFlags` or Harmony's `AccessTools`. Add a new private member there, not at the call site. Reflection that names no game type (vector components, calling `SelectMod` on a panel) is in the core library's `GameReflection`, where it is unit tested with stand-ins.

## Deploy identity

| Surface                       | Name                                                                                                                                            |
| ----------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------- |
| Content Manager / Mods folder | `TrackpadCameraControl`                                                                                                                         |
| Content Manager title         | **Trackpad Camera Control (macOS)**                                                                                                             |
| Assembly / project            | `TrackpadCameraControl.Rewrite` (mod, shipped as `TrackpadCameraControl.dll`) + `TrackpadCameraControl.Core` + `TrackpadCameraControl.Gestures` |
| Local install                 | `./scripts/install-mod-local.sh` (see [Local MVP install](./local-mvp-install.md))                                                              |

Primary and bootstrap share one playtest folder. Last install wins. Tell them apart from Debug / Copy assembly identity, not from a second Content Manager row.

## Historical prototype

| Path               | Role                                                             |
| ------------------ | ---------------------------------------------------------------- |
| `bootstrap/mod/`   | Pre-cutover monolith mod                                         |
| `bootstrap/src/`   | Pre-cutover TrackpadCapture / TrackpadBridge / AppleGestureProbe |
| `bootstrap/tests/` | Pre-cutover test project                                         |

Do not revive Contacts/IPC from `bootstrap/` into the gesture library. Optional install: `./scripts/install-mod-local.sh --bootstrap`.

## Native C tree

The retired C TrackpadBridge helper is gone. `native/README.md` points at the gesture library and historical bootstrap capture tools. Ship capture is managed C# in the gesture library.

## Planning (not durable MDCP)

Session design specs, plans, and SDD scratch live **outside** the MDCP guides — typically under local `.superpowers/` (gitignored) or the issue tracker. Do not commit planning backlogs under `docs/`. Git history keeps prior session text.

## Naming

| Surface         | Name                            |
| --------------- | ------------------------------- |
| Product display | Trackpad Camera Control (macOS) |
| Mods folder     | TrackpadCameraControl           |
| GitHub repo     | CSL-TrackpadCameraControl       |

Folder and assembly names stay PascalCase `TrackpadCameraControl*` forever. North-star lessons: greenfield redesign lessons; stack story: features _Under the hood_.
