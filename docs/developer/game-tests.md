# Game tests

**Audience:** Contributors checking a change in the running game.

Unit tests cannot show that a Harmony patch landed, that a private game member still exists, or that a gesture moves the real camera. Game tests can: a dev build of the mod runs plain-text scenarios inside the game and reports PASS or FAIL. The pattern comes from Finance Overhaul's game UI test framework.

## Running

1. Install a dev build: `./scripts/install-mod-local.sh --dev`. A running game reloads it. A dev build shows its full build number in Content Manager, for example `1.0.9831.18037`.
2. Switch the mod on and load a city.
3. Run `npm run test:game`, or `scripts/game-ui-test.sh tests/game-ui/10-pan.uitest` for one scenario.

For the Windows game in a Parallels VM, install with `./scripts/install-mod-vm.sh` and add `--vm`: `scripts/game-ui-test.sh --vm tests/game-ui/10-pan.uitest`.

The game does not need to be the front window. One scenario runs at a time; the driver waits up to `TCC_UITEST_TIMEOUT` seconds (60) for each.

## How it works

| Part                                | What it is                                                                                                       |
| ----------------------------------- | ---------------------------------------------------------------------------------------------------------------- |
| Scenario (`tests/game-ui/*.uitest`) | One step per line, `#` comments, an optional `cleanup:` line after which every step always runs.                 |
| Runner (`mod/Dev/UiTestRunner.cs`)  | A `MonoBehaviour` the dev build attaches. It checks once a second for the trigger file and runs it.              |
| Driver (`scripts/game-ui-test.sh`)  | Copies each scenario to the trigger file and reads the result from the dev log.                                  |
| Dev log                             | `$TMPDIR/trackpad-camera-control.log`, started afresh each time the dev build loads. Released builds write none. |

The trigger file is `TrackpadCameraControl.uitest` beside the game's settings. When a scenario ends, pass or fail, the runner puts the camera back where it was and clears every test seam.

## Steps

| Step                                  | What it does                                                                                                                                                                                                        |
| ------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `name TEXT`                           | The scenario's title in the result line.                                                                                                                                                                            |
| `wait SECONDS`                        | Real time, so it works while the game is paused.                                                                                                                                                                    |
| `gesture pan DX DY`                   | A two-finger drag, fed into the real pipeline as trackpad frames.                                                                                                                                                   |
| `gesture pinch AMOUNT`                | A pinch.                                                                                                                                                                                                            |
| `gesture twist DEGREES`               | A two-finger twist.                                                                                                                                                                                                 |
| `gesture orbit DX DY`                 | A two-finger drag with Option held.                                                                                                                                                                                 |
| `hover CONTROL` / `hover city`        | Stands in for the control under the pointer.                                                                                                                                                                        |
| `press`                               | What a mouse press does: selects the window under the pointer, or none over the city.                                                                                                                               |
| `camera-remember`                     | Notes where the camera is.                                                                                                                                                                                          |
| `expect-camera-moved [KIND]`          | The camera changed since then. `KIND`: `pan`, `zoom`, `turn`, `tilt`, `orbit`; default any.                                                                                                                         |
| `relocate-any`                        | Picks up the first building in the city for relocation, as the Relocate button does.                                                                                                                                |
| `ghost-remember`                      | Notes the angle the building being placed or relocated is drawn at.                                                                                                                                                 |
| `expect-ghost-turned`                 | That angle changed since then, and stayed changed for a second.                                                                                                                                                     |
| `ghost-dump`                          | Writes the building tool's angles to the dev log.                                                                                                                                                                   |
| `tool-default`                        | Ends any relocation and puts the building tool away. A scenario that uses `relocate-any` must end with this, or the game goes on treating a relocation as under way and purchased buildings stop answering clicks.  |
| `dump-tool`                           | Writes the active tool, whether the pointer counts as over the UI, and any modal window to the dev log.                                                                                                             |
| `expect-info-panel-opens [ID]`        | Opens a purchased building's info panel the way a click on it does (building `ID`, or the first one found) and checks it stays open with the default tool in hand. Add `stay` after the id to leave the panel open. |
| `relocate-via-panel`                  | Presses Relocate on the open city service info panel, as a player does.                                                                                                                                             |
| `qa-report`                           | Writes the QA report (what the debug panel's Copy button gives) to the dev log, as `qa:` lines.                                                                                                                     |
| `expect-camera-still`                 | The camera has not changed after one second.                                                                                                                                                                        |
| `game-camera on` / `off`              | Lets the game's own camera code run again, or holds it again.                                                                                                                                                       |
| `test-list`                           | Shows a small scrolling list, `TrackpadCameraControlTestList`, removed when the scenario ends.                                                                                                                      |
| `precise-scroll on` / `off`           | Says a trackpad scroll is in progress, as the trackpad capture would.                                                                                                                                               |
| `scroll-remember LIST`                | Notes where a scrolling list is.                                                                                                                                                                                    |
| `wheel CONTROL NOTCHES`               | The mouse wheel over a control, delivered the way the game delivers it.                                                                                                                                             |
| `expect-scroll-moved` / `-still LIST` | The list has or has not scrolled since it was remembered.                                                                                                                                                           |
| `click CONTROL`                       | `SimulateClick()` on the shown control with that name.                                                                                                                                                              |
| `expect-visible` / `expect-hidden`    | The control is shown (it and every parent visible) or not.                                                                                                                                                          |
| `expect-log TEXT`                     | The dev log has that text since the scenario started.                                                                                                                                                               |
| `expect-log-ever TEXT`                | The dev log has that text since the build loaded.                                                                                                                                                                   |
| `expect-no-log-ever TEXT`             | The dev log has no such text since the build loaded.                                                                                                                                                                |
| `expect-enabled-copies N`             | That many copies of the mod are switched on.                                                                                                                                                                        |
| `capture LABEL`                       | A screenshot, `TrackpadCameraControl-uitest-LABEL.png` beside the game's settings.                                                                                                                                  |
| `dump`                                | Logs every shown scrolling list with its parents, for writing a scenario.                                                                                                                                           |

## The game's own camera input

The game moves the camera itself: edge scrolling from wherever the mouse is parked, and the camera keys. Under a scenario that would look like a gesture working. So the runner switches the game's `CameraController` off while a scenario runs and back on afterwards; the mod writes the camera's target itself, so its pans, zooms and turns still show. `00-baseline-still` proves nothing else moves the camera.

Orbit is the exception: the mod hands orbit to the game as a turning speed, which the game's camera code applies. The orbit scenario turns that code back on with `game-camera on` and checks only turn and tilt, which edge scrolling does not change.

## Seams

A scenario cannot move the real pointer or fingers, so three places accept a stand-in that only the runner sets:

- `GesturePipeline.TestInject`: frames queued here are processed with the real source's.
- `GameUiSelection.TestHovered` and `SelectUnderPointer()`: the control under the pointer, and a press.
- `InputGates.Context`: the game counts as focused while a scenario runs.

Everything after the seam is the shipped code: the session, the style table, the gates, the camera adapter and the Harmony patches.

## Limits

- It needs the game running with a city loaded, so CI cannot run it.
- It does not prove the trackpad capture itself (AppKit); try real gestures by hand for that.
- A scenario that names a game control (`MainToolstrip`) depends on the game keeping that name.

## Related

- [Harnesses and testing](./harnesses-and-testing.md)
- [Logging](./logging.md)
- [QA checklist](./qa-checklist.md)
