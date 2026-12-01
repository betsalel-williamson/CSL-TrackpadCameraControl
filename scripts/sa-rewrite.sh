#!/usr/bin/env bash
# Phase 3 static-analysis gates for the primary ship tree.
# Contract: docs/developer/static-analysis-and-quality.md (L1/L6/L10).
set -euo pipefail

export PYTHONUNBUFFERED=1

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "${SCRIPT_DIR}/.." && pwd)"
cd "${REPO_ROOT}"

SEMGREP_CONFIG="${SCRIPT_DIR}/semgrep/rewrite.yml"
FAILED=0
SEMGREP_SKIPPED=0

echo "== sa:rewrite (repo=${REPO_ROOT}) =="

run_semgrep() {
  if ! command -v semgrep >/dev/null 2>&1; then
    # Not a failure: the other three gates still run, and the Semgrep app scans every PR.
    # SA_REQUIRE_SEMGREP=1 turns a missing CLI back into a failure.
    echo "semgrep: SKIPPED (CLI not found)"
    echo "  Install: python3 -m pip install --user semgrep && export PATH=\"\$HOME/.local/bin:\$PATH\""
    SEMGREP_SKIPPED=1
    if [[ "${SA_REQUIRE_SEMGREP:-0}" == "1" ]]; then
      return 2
    fi
    return 0
  fi
  echo "-- semgrep (${SEMGREP_CONFIG}) --"
  # ERROR severity fails the gate; WARNING (Ensure* heuristic) is reported only.
  if semgrep scan --config "${SEMGREP_CONFIG}" --error --severity ERROR \
    --metrics off \
    mod src/TrackpadCameraControl.Core; then
    echo "semgrep: PASS (ERROR rules)"
    # Still surface warnings without failing.
    semgrep scan --config "${SEMGREP_CONFIG}" --severity WARNING \
      --metrics off \
      mod src/TrackpadCameraControl.Core || true
    return 0
  else
    echo "semgrep: FAIL" >&2
    return 1
  fi
}

run_settings_graph() {
  echo "-- settings-field-graph --"
  python3 "${SCRIPT_DIR}/settings_field_graph.py" --repo-root "${REPO_ROOT}"
}

run_leak_pairing() {
  echo "-- native-leak-pairing --"
  python3 "${SCRIPT_DIR}/native_leak_pairing.py" --repo-root "${REPO_ROOT}"
}

run_layer_import() {
  echo "-- layer-import-lint --"
  python3 "${SCRIPT_DIR}/layer_import_lint.py" --repo-root "${REPO_ROOT}"
}

if ! run_semgrep; then
  FAILED=1
fi
if ! run_settings_graph; then
  FAILED=1
fi
if ! run_leak_pairing; then
  FAILED=1
fi
if ! run_layer_import; then
  FAILED=1
fi

if [[ "${FAILED}" -ne 0 ]]; then
  echo "sa:rewrite: FAIL" >&2
  exit 1
fi
if [[ "${SEMGREP_SKIPPED}" -eq 1 ]]; then
  echo "sa:rewrite: PASS (semgrep skipped)"
else
  echo "sa:rewrite: PASS"
fi
exit 0
