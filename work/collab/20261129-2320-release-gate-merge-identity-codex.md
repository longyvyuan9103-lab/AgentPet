# Task recovery: release gate merge identity

- Task ID: `sessionpaws-release-gate-merge-identity-20261129`
- Owner: Codex
- Worktree: `<source-repo>`
- Branch: `main`
- Base commit SHA: `8454727c95f0fa9eeedf16d7754f26f4bf011559`
- Current HEAD SHA: `8454727c95f0fa9eeedf16d7754f26f4bf011559`
- Approved scope: Fix false rejection of GitHub web-flow merge commits by the
  strict local release preflight.
- Status: Local implementation and release regression verification complete;
  strict preflight rerun depends on merging this gate fix into `main`.
- Last updated: 2026-11-29 23:20 Asia/Shanghai

## Modified files

- `docs/project-state.md`
- `scripts/release-check.ps1`
- `tests/release-check.Tests.ps1`

## Completed operations

- Confirmed the final main merge commit has an author using a GitHub user
  noreply address and a committer using GitHub's official
  `noreply@github.com` web-flow identity.
- Expanded only HEAD commit metadata validation to accept that official
  web-flow address.
- Kept the configured local Git identity restricted to a GitHub user noreply
  address.
- Added a regression fixture for a merge-style commit created with the official
  GitHub web-flow committer.

## Verification commands and actual results

- `pwsh tests/release-check.Tests.ps1`: 30 assertions passed, including both
  rejection of personal identities and acceptance of GitHub's official
  web-flow committer.
- Strict preflight against `8454727` verified every other gate, but correctly
  blocked on the previous identity-rule false negative.

## Known failures and unresolved risks

- Prior strict preflight failed only on HEAD committer identity for merge commit
  `8454727`.
- No source/version/package content change is intended in this fix.

## Assumptions and evidence gaps

- GitHub's documented merge commit committer is `noreply@github.com`.
- The fix must not weaken detection of personal or placeholder addresses.

## Unverified or blocked behavior

- Strict preflight rerun requires this fix to be merged to `main`.

## Pending operations

- Run release regression tests.
- Run strict local release preflight against `8454727`.
- Rebuild package if source packaging inputs remain unchanged.

## External operations performed

None.

## Lease file and baseline

- Lease file: stored under the repository's common Git directory by
  `scripts/worktree-lease.ps1`.
- Baseline dirty paths and hashes: clean `main@8454727`.

## Lessons and preventive action

Release identity rules must distinguish personal addresses from provider-owned
web-flow identities. Both rejection and acceptance paths need regression tests.

## Lease recovery notes

A replacement agent must inspect the actual Git state before resuming. This
record is recovery evidence, not authorization to push, tag, or publish.
