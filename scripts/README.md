# Static-analysis scripts (Phase 3)

Lint gates for `mod/` per [static-analysis-and-quality.md](../docs/developer/static-analysis-and-quality.md) and greenfield lessons **L1 / L6 / L10**. These are structural checks — not tier A–C behavior proof.

## Quick start

From the repository root:

```bash
npm run sa:rewrite
```

Or individually:

```bash
npm run sa:rewrite:semgrep
npm run sa:rewrite:settings-graph
npm run sa:rewrite:leak-pairing
npm run sa:rewrite:layer-import
```

Equivalent:

```bash
bash scripts/sa-rewrite.sh
```

## Prerequisites

| Tool      | Used by                      | Install if missing                                                 |
| --------- | ---------------------------- | ------------------------------------------------------------------ |
| `python3` | settings graph, leak pairing | system Python 3.9+                                                 |
| `semgrep` | Semgrep rules                | `pip install semgrep` (or `python3 -m pip install --user semgrep`) |

This environment typically has Semgrep on `PATH` (`~/.local/bin/semgrep`). The orchestrator prints install hints if the CLI is absent.

## 1. Semgrep (`semgrep/rewrite.yml`)

```bash
semgrep scan --config scripts/semgrep/rewrite.yml --error --severity ERROR mod
```

| Rule ID                                    | Intent                                                                                                                                                            |
| ------------------------------------------ | ----------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `rewrite.ban-empty-catch`                  | Ban **truly empty** `catch { }` / `catch (Ex) { }` (no statements). Comment-only `// fail soft` catches are **not** matched (intentional Cities soft-fail today). |
| `rewrite.legacy-alias-method`              | Ban known one-hop aliases (`ApplyPreset`, `GetAssemblyVersionDisplay`, `SensitivityMin`/`Max`) — L6.                                                              |
| `rewrite.ensure-style-one-hop-alias`       | **WARNING** heuristic for `Ensure*` methods that only `return` another call.                                                                                      |
| `rewrite.dead-three-finger-on-appkit-path` | Flag `ThreeFinger*` bindings and finger-count-3 style rows on the AppKit ship path (L4).                                                                          |

### fingerCount hardcode policy

- **Allowed:** `AppleGestureMapper.AppKitActiveFingerCount = 2` and Maps+ seed rows with min/max **2**.
- **Flagged:** Three-finger claims on the AppKit-only ship compile path (v1 is Maps+ two-finger only).

## 2. Settings field → tick consumer graph

```bash
python3 scripts/settings_field_graph.py
```

Parses public auto-properties on `src/TrackpadCameraControl.Core/Feel/ModSettings.cs`. Fails when a field is never **read** (`.Name` not followed by `=`) outside the Feel / UI persist layer.

### Exclusions / allowlists

| Kind                 | Fields / rule                                                                                                                                          | Effect                                                                                               |
| -------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------ | ---------------------------------------------------------------------------------------------------- |
| **chrome**           | `AssistUiEnabled`, `ActiveFeelPresetName`, `IncludeSystemInfoInCopy`, `DiagnosticLogging`, `DebugPanelDismissed`, `DebugPanelPosX`/`Y`, `DebugOverlay` | Skipped (Options/Debug chrome)                                                                       |
| **seed_identity**    | `GesturePreset`                                                                                                                                        | Skipped — Maps+ only on v1; tick path reads `StyleTable`                                             |
| **schema_non_field** | `BridgeEnabled`                                                                                                                                        | **Fail** if present without an outside reader. Escape hatch: `--allow-schema-non-field` (warn only). |

Persist/UI layers excluded from the consumer search: `Feel/**` and `Ui/**` in both `mod/` and the core library.

## 3. Native leak pairing

```bash
python3 scripts/native_leak_pairing.py
```

Same pairing model as the historical bootstrap analyzer:

| Acquire                                        | Release                                                 |
| ---------------------------------------------- | ------------------------------------------------------- |
| `GCHandle.Alloc`                               | `.Free()` (and `GCHandle` fields require `IDisposable`) |
| `CFStringCreateWithCString` / `CreateCfString` | `CFRelease`                                             |
| `.DeviceStart(`                                | `.DeviceStop(`                                          |
| `addLocalMonitorForEventsMatchingMask`         | `removeMonitor:`                                        |
| `Marshal.AllocHGlobal`                         | `Marshal.FreeHGlobal`                                   |
| `CoCreateInstance`, COM interface getters      | `Marshal.Release`                                       |
| `SetTimer`                                     | `KillTimer`                                             |
| `CreateInteractionContext`                     | `DestroyInteractionContext`                             |

**Scan roots:** `mod/`, `src/TrackpadCameraControl.Core`, `src/TrackpadCameraControl.Gestures`, and (if present) `bootstrap/src/{TrackpadCapture,TrackpadBridge,AppleGestureProbe}`.

**Allowlist marker:** put `native-leak-ok:` plus a reason on the acquire line for process-lifetime or ownership-transfer cases.

## Exit codes

| Code | Meaning                                                 |
| ---- | ------------------------------------------------------- |
| 0    | All ERROR gates passed                                  |
| 1    | One or more gates failed                                |
| 2    | Tooling missing (e.g. Semgrep) or ModSettings not found |

`npm run sa:rewrite` fails the process if any ERROR gate fails. Semgrep WARNINGs are printed but do not fail the orchestrator.
