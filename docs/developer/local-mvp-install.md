# Local MVP install

Deploy the primary mod into Cities Mods. Last install wins. Player-facing steps stay in the client guide (`docs/client/install-and-first-run.md`).

## Deploy

From the repository root:

`./scripts/install-mod-local.sh`

Overwrites **`Mods/TrackpadCameraControl`**. Content Manager shows one row: **Trackpad Camera Control**. Options and Debug titles show **product semver** (`1.0.0`) by default.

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
2. Enable **Trackpad Camera Control** (the single local row).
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
- Trackpad gestures need Windows to see a Precision Touchpad. A Mac's own trackpad reaches the VM only as a mouse; a Magic Trackpad passed through over USB with a Precision Touchpad driver works. This is a known issue with no workaround for the built-in trackpad; `docs/features/platform-backends.md` has the details.

### One-time VM setup

Done once per VM. The steps marked **Windows** are done by hand inside the VM; the rest run from the Mac.

1. **Windows:** install Steam and Cities: Skylines, and subscribe to Cities Harmony.
2. **Windows:** start the game once so it creates its data folders. Steam's Play button hands off to the Paradox launcher, which opens no window on Windows on ARM. Either use `./scripts/install-mod-vm.sh --launch` from the Mac, or set the game's launch options in Steam to:

   ```text
   "C:\Program Files (x86)\Steam\steamapps\common\Cities_Skylines\Cities.exe" %command%
   ```

3. In Content Manager, switch Harmony on. After the first `./scripts/install-mod-vm.sh`, switch on the local Trackpad Camera Control and switch the Workshop copy off.

### External trackpad for the VM

Windows in the VM needs a real Precision Touchpad. The Mac's built-in trackpad cannot be one, a known issue described in `docs/features/platform-backends.md`, so development uses an Apple Magic Trackpad on a cable. This was set up with the USB-C Magic Trackpad (USB ID `05ac:0324`) on Windows 11 on ARM.

1. Connect the Magic Trackpad to the Mac **by cable**. Over Bluetooth it stays with the Mac.
2. Find its Parallels device id and assign it to the VM:

   ```bash
   prlsrvctl usb list
   ```

   ```bash
   prlsrvctl usb set '<system name from the list>' "Windows 11"
   ```

   The assignment takes effect the next time the trackpad is plugged in, so unplug and replug the cable (or pick it under Devices → USB & Bluetooth in the Parallels menu). From then on it goes to the VM on every plug-in while the VM runs, and no longer controls the Mac; use the Mac's own trackpad for the Mac.

3. Stop Parallels' pointer sync from fighting the trackpad's cursor (without this the Windows cursor snaps back to the Mac pointer's position):

   ```bash
   prlctl set "Windows 11" --smart-mouse-optimize on
   ```

   With this on, clicking into the VM captures the Mac's pointer; press Ctrl+Option to release it.

4. **Windows:** install a Precision Touchpad driver. With only the inbox driver Windows lists a "HID-compliant touch pad" but the trackpad works as a plain mouse: the cursor moves and no gesture arrives. The driver used is MagicTrackpad2ForWindows (`https://github.com/vitoplantamura/MagicTrackpad2ForWindows`), a Microsoft-signed driver, so Secure Boot can stay on.
   - Download the **ARM64** zip for Windows 11 from its releases page (`MT2FW11-ARM64-…-MSSigned.zip`). The amd64 one installs nothing on an ARM VM.
   - Unzip it to a **local** folder such as `C:\MT2`. Installing from the `\\Mac\Home` share does nothing.
   - Open Terminal **as Administrator** (right-click Start → Terminal (Admin)) and run:

     ```text
     pnputil /add-driver C:\MT2\ARM64\AmtPtpDevice.inf /install
     ```

     "Access is denied" means the terminal is not elevated.

   - Unplug and replug the trackpad.

5. Check it from the Mac. Two-finger scroll and pinch should now work in Windows, and Settings → Bluetooth & devices → Touchpad shows the full gesture page. In the game, the dev log (`./scripts/install-mod-vm.sh --log`) shows `capture: Direct Manipulation ready` and `capture: twist ready` once a city is loaded.

To undo: `prlsrvctl usb del '<system name>'` returns the trackpad to the Mac, and `prlctl set "Windows 11" --smart-mouse-optimize auto` restores the pointer mode.

Known leftovers: one of the trackpad's three USB interfaces fails to start in the VM (Device Manager shows code 10) without affecting gestures, and haptic click feedback did not work. Pressing the trackpad down and dragging was not found to drag in the game; a tap followed by a tap-and-drag does, and the dev trace showed the mod takes no contact during such a drag.
