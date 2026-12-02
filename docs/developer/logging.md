# Logging

**Audience:** Contributors debugging the mod in Cities or headless tests.

## Default path

The mod logs through **`ModLog`** (`src/TrackpadCameraControl.Core/Host/ModLog.cs`):

| Build          | Behavior                                                                                |
| -------------- | --------------------------------------------------------------------------------------- |
| In-game        | `UnityEngine.Debug.Log` with prefix `[TrackpadCameraControl]` — visible in `Player.log` |
| Headless tests | No-op unless tests set `ModLog.TestSink`                                                |

`ModLog` has no game reference. The mod points `ModLog.GameInfo` and `ModLog.GameWarn` at Unity's log when it loads (`GameWiring.Install`).

## What a released build logs

A released build must cost nothing while nobody is debugging it:

| Kind                                                       | Call                                                         | Released build                                                          |
| ---------------------------------------------------------- | ------------------------------------------------------------ | ----------------------------------------------------------------------- |
| Start, stop, capture ready, patches applied                | `ModLog.Info`                                                | Always. A handful of lines per session, never per frame or per gesture. |
| Something went wrong                                       | `ModLog.Warn`, `ModLog.WarnOnce`                             | Always, once per site.                                                  |
| A line per gesture, capture traces                         | `ModLog.Detail`, `ModLog.CaptureTrace`, a source's `Verbose` | Only while `ModLog.Diagnostics` is on.                                  |
| Dev tools (game test runner, camera monitor, dev log file) | `DevTools.Attach`                                            | Never attached.                                                         |

`ModLog.Diagnostics` follows the **Diagnostic log** tick box in the debug panel (setting `DiagnosticLogging`, off by default), so a player can capture a problem on their own device without a special build. A dev build has it on always. `GesturePipeline` applies the switch on each tick and passes it to a source that implements `IDiagnosticSource`.

Code on a per-gesture or per-frame path must not build a log message unless diagnostics are on: check `ModLog.Diagnostics` (or the source's `Verbose`) before formatting, not after.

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

Per-frame capture dumps are **off by default**. They follow `ModLog.Diagnostics`, and can also be forced on from outside the game:

```bash
export TRACKPAD_CAPTURE_TRACE=1
```

Then restart Cities (or re-arm capture). Traces go through the same `ModLog` path as other messages.

## What we removed

Released builds do **not** use the historical prototype's `GestureCaptureLog` file logger (hidden temp files, per-line flush). Player-visible parity does not include log file format.

## Related

- [Static analysis and quality](./static-analysis-and-quality.md)
- [Harnesses and testing](./harnesses-and-testing.md) — inject `ModLog.TestSink` in Tier A/B tests when asserting log output
