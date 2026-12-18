#!/usr/bin/env bash
# Shared local and CI checks. Run from any directory with bash.
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."

dotnet restore
dotnet build --no-restore

# A failed test is when the per-criterion report matters most.
test_status=0
dotnet test --no-build || test_status=$?

cli=(dotnet run --no-build --project src/verdict-trail-cli --)
verify=(verify --criteria specs/reservations/criteria.json --links specs/reservations/links.json)
if [[ -n "${GITHUB_STEP_SUMMARY:-}" ]]; then
  verify+=(--summary-file "$GITHUB_STEP_SUMMARY")
fi
verify_status=0
"${cli[@]}" "${verify[@]}" || verify_status=$?

if (( test_status != 0 )); then
  exit "$test_status"
fi
if (( verify_status != 0 )); then
  exit "$verify_status"
fi
"${cli[@]}" demo
