# Agent guide

Trackpad Camera Control is a Cities: Skylines 1 mod (C#, net35, Harmony) that turns trackpad gestures into camera moves, on macOS and Windows. This file holds what an agent needs before changing the repo. Longer explanations live in `docs/developer/`.

## Two trees, one ships

| Path                                         | What it is                                                          |
| -------------------------------------------- | ------------------------------------------------------------------- |
| `mod/`                                       | The part of the mod that touches the game. Needs the game to build. |
| `src/TrackpadCameraControl.Core/`            | Everything else in the mod: policy, feel, settings, math, logging.  |
| `src/TrackpadCameraControl.Gestures/`        | Gesture capture library the mod uses. Knows nothing about the game. |
| `tests/TrackpadCameraControl.Rewrite.Tests/` | Unit tests for both of the above.                                   |
| `tests/game-ui/`                             | Scenarios that run inside the game (`npm run test:game`).           |
| `bootstrap/`                                 | The old prototype. Reference only. Do not add features or fixes.    |
| `docs/client/`                               | Player guide, published as the site. Players only: no build steps.  |
| `docs/developer/`                            | Contributor and maintainer docs.                                    |

## Layer rules

`npm run sa:rewrite:layer-import` enforces these.

- **The gesture library** never references the game, Harmony, or the mod's own types.
- **The core library** never references `UnityEngine`, `ICities`, `ColossalFramework` or Harmony. Code that needs no game type goes there, where unit tests reach it. There is no `#if` for the game anywhere.
- **The core library asks the game for things through `GameServices`** hooks, which `mod/Host/GameWiring.cs` fills in. Add a hook when core code needs something new from the game.
- **Files under `mod/Apply`** are game adapters and are named `Game*`, `Cities*` or `*Adapter`.
- **Private game members** (reflection, `AccessTools`) are looked up in `mod/Apply/GameInternals.cs` and nowhere else.
- **Harmony patches** go through `Patcher.TryPatch`, one at a time, with the patch method in the `Patches` class.
- **Swallowed exceptions** are reported with `ModLog.WarnOnce("File.Method", ex)`. No bare `catch`.
- **Native calls (P/Invoke)** belong in the gesture library, under `Apple/` or `Windows/`, and nowhere else. Mappers (`*GestureMapper.cs`) and `Conditioning/` are plain code with no native calls; `Conditioning/` names no platform.
- **One DLL ships to every system.** Only `HostPlatform` asks which system this is, once, and answers with a platform object (`MacPlatform`, `WindowsPlatform`, `OtherPlatform` in `Host/Platform/`). Never branch on the system anywhere else: add a member to `HostPlatform` and override it. Only a platform class names its system's types. Code for one system must never run, or be needed to load, on another.
- **Windows capture cannot be unit-tested on a Mac.** After changing anything under `Windows/`, run it in the Windows game (`./scripts/install-mod-vm.sh`, `scripts/game-ui-test.sh --vm`) and try the gestures by hand; the in-game scenarios inject gestures and do not reach the native code.
- **CI does not build `mod/`**, because that needs the game. After changing it, build it locally and run the in-game scenarios.

## Validate

```bash
npm run validate
```

This is the command the CI "Validate" job runs. It checks only the areas your branch changed against `origin/main`, uncommitted files included: C# (format, unit tests, static analysis), native (clang-format) and docs. On a checkout with no changes it checks everything, as does `npm run validate:full`.

The single steps, when you want only one: `npm run format:csharp:check`, `npm test`, `npm run sa:rewrite`, `npm run docs`.

In-game scenarios are separate because they need the game running with a city loaded:

```bash
./scripts/install-mod-local.sh --dev
```

```bash
npm run test:game
```

## Setup facts

- **dotnet** is installed in `~/.dotnet` and is often not on `PATH`. The repo scripts add it themselves; for a bare `dotnet` command, run `export PATH="$HOME/.dotnet:$PATH"` first. The SDK is pinned to 8.0 in `global.json`.
- **Node** 22.12 or newer for the repo; the guide site in `site/` needs 22.23.4 or newer.
- **semgrep** is optional locally. `npm run sa:rewrite` reports it as skipped when the CLI is missing and still runs the other three checks. The Semgrep app scans every pull request.
- **Building the mod deploys it** into the game's Mods folder, replacing whatever is installed. Pass `-p:SkipModDeploy=true` to build without deploying. `npm run validate` does not build the mod at all.
- **`npm run format:docs`** rewrites `docs/features/selection-aware-gestures.md` every time. Restore it with `git checkout` unless you meant to edit it.
- **Docs rules** (mdcp): no markdown links from one guide into another (`docs/developer` to `docs/client`); name the path in backticks. No "see below" without a link.

## Commits, changesets and merging

- **Commit messages** follow Conventional Commits (`feat:`, `fix:`, `refactor:`, `docs:`, `chore:`). Commitlint checks every commit in a pull request.
- **Changesets:** a change players can notice needs a file in `.changeset/` for the package `csl-trackpad-camera-control` (`patch` for fixes, `minor` for features). Refactors, tests and developer docs need none.
- **`main` is protected.** Changes land by pull request, squash-merged, after Commitlint and Validate pass. Direct pushes and force-pushes are rejected.
- **Hooks:** pre-commit formats staged files; pre-push runs the docs check.
