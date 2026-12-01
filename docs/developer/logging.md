# Logging

**Audience:** Contributors debugging the mod in Cities or headless tests.

## Default path

The mod logs through **`ModLog`** (`src/TrackpadCameraControl.Core/Host/ModLog.cs`):

| Build          | Behavior                                                                                |
| -------------- | --------------------------------------------------------------------------------------- |
| In-game        | `UnityEngine.Debug.Log` with prefix `[TrackpadCameraControl]` — visible in `Player.log` |
| Headless tests | No-op unless tests set `ModLog.TestSink`                                                |

`ModLog` has no game reference. The mod points `ModLog.GameInfo` and `ModLog.GameWarn` at Unity's log when it loads (`GameWiring.Install`).

Lifecycle messages (mod enable, gestures armed, AppKit monitor start/fail, focus activation, Options navigation errors) always use `ModLog.Info`.

## Dev log file

A dev build (`./scripts/install-mod-local.sh --dev`) also appends every line to `$TMPDIR/trackpad-camera-control.log`, started afresh each time the build loads. The [game tests](./game-tests.md) read their results from it. A released build writes no file.

## Swallowed exceptions

The mod fails soft: an exception in its own code must not break the game, so most entry points catch everything. Every such `catch` reports what it caught:

| Call                        | Use                                                                                                                                                         |
| --------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `ModLog.Warn(message)`      | Something went wrong and the mod carries on. In-game it is `Debug.LogWarning`.                                                                              |
| `ModLog.WarnOnce(site, ex)` | In a `catch` that swallows. Logs the exception type and message the first time `site` fails, then not again, so it is safe on per-frame and per-tick paths. |

`site` is `File.Method`, with a suffix when one method has more than one `catch`. A `catch` that does not log carries a comment saying why silence is right.

## Maintainer capture trace

Per-frame capture dumps are **off by default**. Enable only when debugging capture fill:

```bash
export TRACKPAD_CAPTURE_TRACE=1
```

Then restart Cities (or re-arm capture). Traces go through the same `ModLog` path as other messages.

## What we removed

Released builds do **not** use the historical prototype's `GestureCaptureLog` file logger (hidden temp files, per-line flush). Player-visible parity does not include log file format.

## Related

- [Static analysis and quality](./static-analysis-and-quality.md)
- [Harnesses and testing](./harnesses-and-testing.md) — inject `ModLog.TestSink` in Tier A/B tests when asserting log output
