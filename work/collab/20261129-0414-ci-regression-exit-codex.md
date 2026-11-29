# Task recovery: 01a22319-c71c-7383-8129-765bb9886586

- Task ID: 01a22319-c71c-7383-8129-765bb9886586
- Owner: Codex
- Worktree: `<source-repo>`
- Branch: codex/security-guidance-hardening
- Base commit SHA: 028051c42a08eed62766c2728ab9149f5cafc405
- Current HEAD SHA: 028051c42a08eed62766c2728ab9149f5cafc405
- Approved scope: Fix PowerShell regression suite exit status after expected negative assertions.
- Status: Local verification complete; remote verification pending
- Last updated: 2026-11-29 04:14 UTC

## Modified files

- tests/release-check.Tests.ps1
- tests/worktree-lease.Tests.ps1
- tests/guidance-check.Tests.ps1

## Completed operations

- Reviewed the required project documents, release preflight scripts, regression
  suites, privacy allowlist, and Windows CI workflow.
- Reproduced that all 24 release-preflight assertions passed while
  `LASTEXITCODE` remained `1` after expected-failure cases.
- Acquired the worktree lease.
- Added explicit successful process exits and a dedicated exit-contract probe
  to each PowerShell regression suite.
- Identified that the default shallow Actions checkout made `git show --check
  HEAD` treat the boundary commit as a new root commit and report historical
  whitespace.
- Added a shallow-checkout-aware guidance check, full-history CI checkout, and
  a shallow-clone regression fixture.

## Verification commands and actual results

- `pwsh -NoProfile -File tests/release-check.Tests.ps1`: 24 assertions passed
  before this fix, but a direct invocation left `LASTEXITCODE=1`.
- `pwsh -NoProfile -File tests/release-check.Tests.ps1`: 27 assertions passed
  after the fix, including the three exit-contract probes.
- `pwsh -NoProfile -File tests/worktree-lease.Tests.ps1`: 24 assertions passed.
- `pwsh -NoProfile -File tests/guidance-check.Tests.ps1`: 7 assertions passed.
- Portable .NET 8 `dotnet build AgentPet.sln --no-restore`: 0 warnings,
  0 errors.
- Portable .NET 8 `dotnet test AgentPet.sln --no-build --no-restore`: 102
  tests passed, 0 failed.
- `pwsh -NoProfile -File tests/guidance-check.Tests.ps1`: 9 assertions passed
  after the shallow-checkout fix.
- GitHub Actions screenshot: the step printed all 24 passing assertions and
  then reported process exit code 1.

## Known failures and unresolved risks

- The remote CI result cannot be updated until the fix is pushed.
- Git HTTPS access to GitHub was unavailable during initial diagnosis.

## Assumptions and evidence gaps

- The root cause is consistent with GitHub Actions propagating a stale
  `LASTEXITCODE` after expected negative assertions. The local post-suite value
  was observed directly; the exact CI wrapper source was not available in the
  unauthenticated logs.

## Unverified or blocked behavior

- The next remote CI run and final branch synchronization remain unverified.

## Pending operations

- Run all regression suites and the full build/test verification.
- Update project state, commit, push, and wait for CI.

## External operations performed

- None.

## Lease file and baseline

- Lease file: recorded by `scripts/worktree-lease.ps1`.
- Baseline dirty paths and hashes: clean worktree at acquisition.

## Lessons and preventive action

PowerShell regression suites that intentionally execute failing commands must
terminate with an explicit success status after all assertions and cleanup
complete, and the success-exit contract must itself have a regression probe.

## Lease recovery notes

A replacement agent must inspect the actual Git state before resuming. This
record is recovery evidence, not authorization to continue external,
destructive, or release operations.
