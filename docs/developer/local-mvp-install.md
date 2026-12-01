# Local MVP install

Deploy the primary mod into Cities Mods. Last install wins. Player-facing steps stay in the client guide (`docs/client/install-and-first-run.md`).

## Deploy

From the repository root:

`./scripts/install-mod-local.sh`

Overwrites **`Mods/TrackpadCameraControl`**. Content Manager shows one row: **Trackpad Camera Control (macOS)**. Options and Debug titles show **product semver** (`1.0.0`) by default.

The folder must contain **`TrackpadCameraControl.dll`, `TrackpadCameraControl.Core.dll` and `TrackpadCameraControl.Gestures.dll`**. Missing either library is a Content Manager load failure.

| Path                                         | Role                                                                     |
| -------------------------------------------- | ------------------------------------------------------------------------ |
| `./scripts/install-mod-local.sh`             | Primary → Mods/`TrackpadCameraControl` (product semver in Options/Debug) |
| `./scripts/install-mod-local.sh --dev`       | Same, with assembly build/revision + Built footer for reload QA          |
| `./scripts/install-mod-local.sh --bootstrap` | Historical prototype under `bootstrap/` → same Mods folder               |
| `./scripts/install-mod-local.sh --rewrite`   | Alias for primary (kept for older docs/scripts)                          |

Requires Cities: Skylines Managed assemblies (override with `CitiesManaged` / `CITIES_MODS`).

## A/B — last install wins

Do **not** keep a parallel Mods folder. Switch trees by reinstalling, then restart Cities (or rely on Automate reload when `AssemblyVersion` changes):

1. `./scripts/install-mod-local.sh` — play primary; Options/Debug show product semver.
2. `./scripts/install-mod-local.sh --bootstrap` — play historical prototype; confirm Gestures.dll is gone.

Cities Harmony stays enabled for either path.

## In game

1. Enable **Cities Harmony**.
2. Enable **Trackpad Camera Control (macOS)** (the single local row).
3. Load a city; keep the game focused; exercise Maps+ chords.
4. Confirm Options / Debug titles show product semver (use `--dev` only when checking assembly reload identity).
5. Record results on the [QA checklist](./qa-checklist.md) parity matrix.

Capture remains in-process AppKit for ship-shaped builds. Do not use Contacts or bridge socket paths for parity QA unless a compile-flag experiment is explicitly under test ([Feature flags](./feature-flags.md)).

## Related

- [Harnesses and testing](./harnesses-and-testing.md)
- [QA checklist](./qa-checklist.md)
- [Repository layout](./repository-layout.md)
- [Release process](./release-process.md) (dev vs release build identity)

## Windows game in a Parallels VM

The Windows build of the game runs in a Parallels Windows VM and is driven from the Mac; nothing is compiled in Windows. The mod's DLLs are plain managed code, so the Mac build loads there unchanged.

`./scripts/install-mod-vm.sh`

| Option       | Effect                                                                                     |
| ------------ | ------------------------------------------------------------------------------------------ |
| (none)       | Build a dev build on the Mac and install it into the VM's Mods folder                      |
| `--launch`   | Also start the game, bypassing the Paradox launcher (it opens no window on Windows on ARM) |
| `--log`      | Print the tail of the mod's dev log from the VM                                            |
| `--no-build` | Install what is already built                                                              |

- The first run adds one read-only Parallels shared folder, `tcc-stage`, pointing at `.tmp/vm-stage` in the checkout.
- A running game reloads the mod: the script removes the old DLLs before copying, because the Windows game notices new DLLs but not ones overwritten in place.
- The Mac game's copy of the mod is not touched.
- Steam must be running in the VM. Unsubscribe from or switch off the Workshop copy there, or the duplicate-copy alert appears.
- Trackpad gestures need Windows to see a Precision Touchpad. A Mac's own trackpad reaches the VM only as a mouse; a Magic Trackpad passed through over USB with a Precision Touchpad driver works.
