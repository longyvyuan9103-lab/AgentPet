# Task recovery: alpha.2 post-release documentation

- Task ID: `sessionpaws-post-release-docs-20261130`
- Owner: Codex
- Worktree: `<source-repo>`
- Branch: `codex/post-release-alpha2-docs`
- Base commit SHA: `2472ad3c8aa23d8faf4b0184db572c1c3df1989d`
- Current HEAD SHA: `2472ad3c8aa23d8faf4b0184db572c1c3df1989d`
- Approved scope: Record the renamed SessionPaws repository and published
  alpha.2 pre-release in public documentation.
- Status: Local documentation verification complete; PR and merge pending.
- Last updated: 2026-11-30 00:30 Asia/Shanghai

## Modified files

- `CHANGELOG.md`
- `README.md`
- `docs/dev_notes/github-metadata.md`
- `docs/project-state.md`

## Completed operations

- Recorded the public repository rename from AgentPet to SessionPaws.
- Replaced the previous placeholder/current-release language with the published
  `v0.1.0-alpha.2` identity and release URL.
- Recorded the verified tag target, CI run, package size, and SHA-256.
- Kept `v0.1.0-alpha.1` as an immutable historical AgentPet release.
- Removed the stale statement that alpha.2 had not been published.

## Verification commands and actual results

- GitHub Release API confirmed `v0.1.0-alpha.2`, pre-release status, target
  commit `2472ad3`, and asset digest
  `sha256:48dab4b491e73f2f8f95b6274381e97bb97810caaedb5ccc299849ce92094714`.
- Downloaded asset SHA-256 matched the local package.
- Final main CI run `46280193167` succeeded.
- Strict release preflight with existing local and remote tags passed with
  `LOCAL STRICT PASS 2472ad3c8aa23d8faf4b0184db572c1c3df1989d`.
- `pwsh tests/guidance-check.Tests.ps1`: 9 assertions passed.
- `pwsh scripts/guidance-check.ps1`: passed.
- `git diff --check`: passed.

## Known failures and unresolved risks

- Documentation changes require a new branch CI run and merge.
- Manual GUI, performance, mixed-DPI, live-rotation, and provider-billing gates
  remain open.

## Assumptions and evidence gaps

- GitHub's rename redirect is expected to preserve old AgentPet links.

## Unverified or blocked behavior

- Documentation-only branch CI and merge are pending.

## Pending operations

- Commit, push, and merge this documentation update.

## External operations performed

- Read-only GitHub Release and tag verification only.

## Lease file and baseline

- Lease file: stored under the repository's common Git directory by
  `scripts/worktree-lease.ps1`.
- Baseline dirty paths and hashes: clean `main@2472ad3`.

## Lessons and preventive action

Release state must be written back after publication so README and recovery
documents do not continue to describe a shipped release as unpublished.

## Lease recovery notes

A replacement agent must inspect the actual Git state before resuming. This
record is recovery evidence, not authorization to alter the published release.
