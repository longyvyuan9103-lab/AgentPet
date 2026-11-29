# Task recovery: Codex cost classification

- Task ID: `sessionpaws-cost-classification-20261129`
- Owner: Codex
- Worktree: `<source-repo>`
- Branch: `codex/sessionpaws-closeout`
- Base commit SHA: `66c824b8c6fe0e34f01a4d0e7a6a62dcc095e189`
- Current HEAD SHA: `66c824b8c6fe0e34f01a4d0e7a6a62dcc095e189`
- Approved scope: Correct Codex cache-write cost classification and missing
  Token-total reconstruction using official usage semantics.
- Status: Local implementation and verification complete; no commit or push was
  created.
- Last updated: 2026-11-29 22:21 Asia/Shanghai

## Modified files

- `docs/architecture.md`
- `docs/data-sources.md`
- `docs/project-state.md`
- `src/SessionPaws.Adapters.Codex/CodexEventParser.cs`
- `src/SessionPaws.Core/CostEstimator.cs`
- `tests/SessionPaws.Adapters.Tests/CodexEventParserTests.cs`
- `tests/SessionPaws.Core.Tests/CostEstimatorTests.cs`

## Completed operations

- Confirmed from the official public OpenAI OpenAPI repository that
  `input_tokens_details` contains both `cached_tokens` and
  `cache_write_tokens`, while `reasoning_tokens` is an `output_tokens` detail.
- Treated Codex cache-read and cache-write counts as subsets of `input_tokens`.
- Removed both cache subsets from uncached input before applying their category
  prices, ensuring each category is billed once.
- Clamped inconsistent cache details so their sum cannot exceed reported input.
- Changed the missing-Codex-total fallback from `input + cache_write + output`
  to `input + output`, because cache details are already within input.
- Kept Claude Code behavior unchanged because its input field excludes cache
  reads and cache writes.

## Verification commands and actual results

- `pwsh scripts/build.ps1`: build succeeded with 0 warnings and 0 errors.
- C# tests: 152 passed, 0 failed, 0 skipped.
- `pwsh tests/release-check.Tests.ps1`: 27 assertions passed.
- `pwsh tests/worktree-lease.Tests.ps1`: 25 assertions passed.
- `pwsh tests/guidance-check.Tests.ps1`: 9 assertions passed.
- New tests cover distinct cache-write pricing, cache-detail clamping, and a
  missing total with both cache categories.

## Known failures and unresolved risks

- No commit, push, remote CI run, package build, tag, or Release was created.
- Built-in prices remain public reference estimates. They are not gateway bills.
- Provider-console reconciliation for one real usage day remains open.

## Assumptions and evidence gaps

- The official OpenAPI schema describes Responses API usage semantics. Codex
  `token_usage_record` fixtures use the corresponding field names and shape.
- Actual APINebula/DeepSeek billing may apply different rates or cache
  categories; this fix corrects classification, not provider price accuracy.

## Unverified or blocked behavior

- Provider-console reconciliation and visual estimate labels remain manual gates.
- Remote Windows CI remains pending because the local branch was not committed
  or pushed.

## Pending operations

- Review and commit the local changes if desired.
- Reconcile one real usage day against provider billing.
- Push and verify Windows CI for the resulting commit.

## External operations performed

- 2026-11-29 Asia/Shanghai: read-only queries of the OpenAI public OpenAPI
  repository through the GitHub API to inspect usage-field schema descriptions.
  No data was written or uploaded.

## Lease file and baseline

- Lease file: stored under the repository's common Git directory by
  `scripts/worktree-lease.ps1`.
- Baseline dirty paths and hashes: recorded at acquisition, including the prior
  uncommitted identity, dependency, and skin-hardening changes.

## Lessons and preventive action

Cost code must verify field containment relationships instead of treating every
reported Token counter as additive. Breakdown fields can still have distinct
prices, but their parent total must not be charged at the same time.

## Lease recovery notes

A replacement agent must inspect the actual Git state before resuming. This
record is recovery evidence, not authorization to commit, push, publish, or
change remote repository settings.
