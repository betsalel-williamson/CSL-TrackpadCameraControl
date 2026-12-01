# Lint and format

Phase-1 contributor tooling keeps **C#**, **native C** (if present), and **docs** consistent. CI fails on format or docs-lint drift. Game assembly builds are out of scope until Harmony/CS1 refs land.

**C# pin:** in-game mod is **net35** + **LangVersion 9**; TrackpadCapture is **netstandard2.0** + **LangVersion 9** — see [contributor setup](./about-this-guide.md).

## Prerequisites

Use the automated bootstrap when possible — see [contributor setup](./about-this-guide.md):

```bash
./scripts/bootstrap-dev.sh --install-tools
```

| Tool           | Purpose                                                     |
| -------------- | ----------------------------------------------------------- |
| Node.js 22.12+ | MDCP docs compile / check / fix; commitlint and lint-staged |
| .NET SDK 8+    | Local CSharpier tool (`dotnet tool restore`)                |
| clang-format   | Native C style (LLVM/Xcode or `apt install clang-format`)   |

On macOS, Xcode’s `clang-format` is enough if it is on `PATH` (the `format:native` script also probes the default Xcode toolchain path).

## Commands

From the repository root:

```bash
npm install
dotnet tool restore

npm run format          # docs + csharp + native
npm run format:check    # csharpier + clang-format verify (no write)
npm run docs            # compile then check (markdownlint required)
npm run validate        # what the CI Validate job runs: gates for the paths you changed
npm run validate:full   # every gate
```

`validate` compares your branch with `origin/main` and runs only the gates for what changed; a checkout with no changes runs them all. Its C# gate ends with `npm run sa:rewrite`, which reports semgrep as skipped when the CLI is not installed.

Individual targets: `format:docs`, `format:csharp`, `format:native` (and matching `:check` scripts).

## What CI runs

GitHub Actions (`.github/workflows/ci.yml`). Third-party actions are **pinned by commit SHA** (with a version comment), not floating tags.

| Event            | Gates                                                                                                            |
| ---------------- | ---------------------------------------------------------------------------------------------------------------- |
| **Pull request** | **Commitlint** (Ubuntu) + **Validate** (macOS: docs / format / `dotnet test`, path-scoped; tooling → full suite) |
| **Push to main** | **Release** only (Changesets version PR or tag) — CI does not re-run Validate after squash-merge                 |

Validate runs on **macOS** so AppKit/IOKit QA paths can execute Darwin integration tests. Linux CI would still pass: mac-only sources are omitted at compile time (`QaClipboardReport.MacOS.cs`) and remaining probes use `[MacOsFact]` / `[SkipOnMacOsFact]` skip attributes. Pure formatting helpers stay cross-platform.

`dotnet test` (CI csharp scope) includes native-resource leak pairing — see [harnesses and testing](./harnesses-and-testing.md).

Locally, husky **pre-commit** formats staged files; **pre-push** always runs `docs`, and on `main` also `format:check` — see [commits and releases](./release-process.md).
