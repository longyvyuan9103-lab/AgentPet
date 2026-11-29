# Task recovery: three-way agent guidance reconciliation

- Task ID: `01a22319-c71c-7383-8129-765bb9886586`
- Owner: Codex
- Worktree: `<source-repo>`
- Branch: `main`
- Base commit SHA: `084005c1d5e3345e59787c68aeabda8ed2a835f7`
- Current HEAD SHA: `084005c1d5e3345e59787c68aeabda8ed2a835f7`
- Approved scope: Reconcile independent Claude/GPT guidance reviews, add
  enforceable checks, and prepare the resulting guidance for user review.
- Status: verified
- Last updated: 2026-11-29 Asia/Shanghai

## Modified files

- `AGENTS.md`
- `CLAUDE.md`
- `CLAUDE_HANDOFF.md`
- `.cursor/rules/project-collaboration.mdc`
- `.github/workflows/build.yml`
- `README.md`
- `CHANGELOG.md`
- `docs/project-state.md`
- `docs/acceptance.md`
- `docs/architecture.md`
- `docs/prd.md`
- `docs/licensing-risk.md`
- `docs/agent-guidance-review.md`
- `docs/privacy-allowlist.md`
- `scripts/release-check.ps1`
- `scripts/worktree-lease.ps1`
- `scripts/guidance-check.ps1`
- `tests/release-check.Tests.ps1`
- `tests/worktree-lease.Tests.ps1`
- `tests/guidance-check.Tests.ps1`
- `work/collab/worktree-lease.md`
- `work/collab/task-recovery-template.md`
- `work/collab/release-evidence-template.md`
- `work/collab/current-review.md`
- `work/collab/20261128-1747-agent-guidance-three-way-codex.md`
- `work/collab/20261128-1829-codex-self-reflection.md`
- `work/collab/20261128-1747-three-way-guidance-codex.md`
- `work/collab/20261128-1747-agent-guidance-three-way-codex.md`

## Completed operations

- Received and reviewed independent GPT and Claude findings.
- Rejected or narrowed findings that would over-constrain normal development.
- Added atomic worktree leasing and allowed-path enforcement.
- Added strict release mode and version/SDK/HEAD/tag checks.
- Added guidance-consistency validation.
- Updated project, architecture, privacy, acceptance, licensing, and release
  documentation.
- Reconciled the second Claude/GPT delta reviews.
- Made release use the immutable acquisition allowlist and validate both sides
  of renames.
- Added pre-existing dirty-file baselines, safe path-pattern checks, lease
  renewal, fail-closed lease status queries, and documented expired takeover.
- Added candidate-SHA locking and separated local strict preflight from complete
  release evidence.
- Added a provisional runtime metadata allowlist and expanded guidance failure
  tests.
- Added evidence/assumption discipline and a durable self-reflection that maps
  confirmed mistakes and neglected defaults to preventive rules and tests.

## Verification commands and actual results

- `pwsh -NoProfile -File tests/release-check.Tests.ps1`: 24 assertions passed.
- `pwsh -NoProfile -File tests/worktree-lease.Tests.ps1`: 24 assertions passed.
- `pwsh -NoProfile -File tests/guidance-check.Tests.ps1`: 7 assertions passed.
- `pwsh -NoProfile -File scripts/guidance-check.ps1`: `GUIDANCE CHECK PASS`.
- `pwsh -NoProfile -File scripts/guidance-check.ps1 -RequireReleasedLease`:
  `GUIDANCE CHECK PASS`.
- PowerShell parser: release, lease, guidance, and their tests parse.
- `dotnet build AgentPet.sln --no-restore`: succeeded with 0 errors. Four
  `NU1900` warnings remain because the NuGet vulnerability feed is unreachable.
- `dotnet test AgentPet.sln --no-build --no-restore`: 102 tests passed.
- Diagnostic release preflight with remote/build weakening flags reached build
  and tests successfully and failed only because the existing alpha.1 tag points
  to the published commit rather than this candidate HEAD.
- Review, worktree-lease, and guidance test suites pass after second-round
  remediation.

## Known failures and unresolved risks

- The candidate is not committed or remotely verified.
- Secret/PII scanning, release packaging evidence, and CI run-id verification
  remain release-time gates rather than features of this candidate.
- Historical non-noreply Git identities still require a user decision.

## Unverified or blocked behavior

- No Release or tag operation was performed.
- Manual GUI, mixed-DPI, performance, file-rotation, and provider-billing gates
  remain open.

## Pending operations

- Review and commit the candidate, then push and verify remote CI.
- Create a new version tag and Release only after explicit user authorization and
  successful strict release evidence.
- Relinquish the active worktree lease after the final path check.

## Lease recovery notes

The final lease is released after all source edits and the final allowed-path
verification.
