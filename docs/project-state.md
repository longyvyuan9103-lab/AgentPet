# SessionPaws project state

Last verified: 2026-11-29 Asia/Shanghai at remote `main@8454727`. The local
SessionPaws identity migration and its verification are recorded in
`work/collab/20261129-2154-sessionpaws-identity-migration-codex.md`, and the
test-dependency hardening pass is recorded in
`work/collab/20261129-2208-dependency-hardening-codex.md`, and the skin-resource
hardening pass is recorded in
`work/collab/20261129-2216-skin-resource-hardening-codex.md`. Cost-classification
verification is recorded in
`work/collab/20261129-2221-cost-classification-codex.md`. Packaging-root
verification is recorded in
`work/collab/20261129-2236-package-root-verification-codex.md`. The alpha.2
release-candidate pass is recorded in
`work/collab/20261129-2257-alpha2-release-candidate-codex.md`.

This file is the compact recovery point for new tasks.

## Status model

- Implementation: Phase 0 is substantially complete; Phase 1 is not started.
- Automated verification: the existing C# suite passes and the release,
  guidance, and lease automation have dedicated PowerShell regression suites.
- Manual/environment verification: several GUI, mixed-DPI, performance, live
  rotation, and provider-billing gates remain open.
- Release: the historical `AgentPet` `v0.1.0-alpha.1` is published. `main`
  contains the merged governance, checkpoint-recovery, diagnostics-privacy, and
  CI hardening. The SessionPaws source migration is local to this task and has
  not been published.
- Release candidate: `0.1.0-alpha.2` is prepared locally on
  `codex/sessionpaws-alpha2`; it has not been pushed, tagged, or published.

## Release

- Version: `v0.1.0-alpha.1`
- GitHub: https://github.com/longyvyuan9103-lab/AgentPet
- Release: https://github.com/longyvyuan9103-lab/AgentPet/releases/tag/v0.1.0-alpha.1
- Tag target: `c3732111d7622f1c1db518d03fb86db1ff7fd344`
- Release status: public pre-release
- Windows CI: green for remote `main` at
  `aab5eff410bed62614594ddf944a8790f98d8c22` (run `46265434314`)
- Local automated tests after the identity migration: 152 C# tests, 30
  release-preflight assertions, 25
  worktree-lease assertions, and 9 guidance-consistency assertions
- Release ZIP SHA-256:
  `dd37ddf667d4b94d090c5cd880d8d64dcf2a3ab2d44656acdc8041b8bed872ca`

## Release candidate

- Version: `v0.1.0-alpha.2`
- Branch: `codex/sessionpaws-alpha2`
- Status: local preparation in progress
- Package name: `SessionPaws-0.1.0-alpha.2-win-x64.zip`

## Implementation and automated verification

- Incremental Codex and Claude Code JSONL parsing.
- Session, model, provider, and activity tracking.
- Restart-safe Token ledger, deduplication, checkpoints, and file fingerprints.
- Estimated today and latest-response costs with cache categories.
- Multi-agent display selection and Claude desktop presence detection.
- Transparent draggable WPF pet with screen/taskbar clamping.
- Five-second speech bubble, three progressively smaller thought dots, and
  deterministic text safe-area layout.
- Branded context menu clamped to the current screen work area.
- Deep-sea dashboard settings with live preview and capsule toggles.
- Self-contained Windows x64 release and installed application.
- Release preflight checks for clean worktree, branch/remote parity, private Git
  identity, solution project tracking, ignored output, build/tests, and tag
  targets.
- Release preflight accepts GitHub's web-flow `noreply@github.com` committer on
  merge commits while still requiring the configured local identity to use a
  GitHub user noreply address.
- The Windows CI workflow runs all PowerShell regression suites after the C#
  build and tests. Each suite explicitly returns success after expected negative
  assertions so the Actions wrapper cannot misread a stale `LASTEXITCODE`.
- Guidance validation checks current working-tree changes independently of
  checkout depth, skips tip-commit whitespace validation only when parent
  history is unavailable, and CI fetches full history for the stricter check.
- Checkpoint loading validates required collections and entries, archives
  unsupported versions and malformed schemas, and refuses to overwrite a file
  that could not be archived.
- Diagnostics redact filesystem paths and exception messages, report only
  source availability, and remove automatically generated temporary state.
- Untrusted session, turn, model, provider, timestamp, and Token values are
  bounded before retention; session counts, usage keys, dedupe keys, parser
  contexts, turn models, and checkpoint entries have hard limits.
- UI snapshot ordering is isolated from display sequence assignment; monitor
  reads observe stop cancellation, watcher deletion shares checkpoint cleanup,
  and checkpoint save failures are counted for diagnostics.
- Source, executable, package, settings, checkpoint, mutex, and event names use
  `SessionPaws`. The remote repository and historical alpha Release retain the
  `AgentPet` name until an explicitly authorized external rename.
- First startup without a current SessionPaws settings or checkpoint file reads
  the corresponding `%LOCALAPPDATA%\AgentPet` file and attempts a
  non-overwriting atomic copy. The legacy file remains intact, current-state
  files win, and a corrupt current-state file is not hidden behind legacy data.
- Legacy settings and state environment-variable overrides remain compatible,
  and the development launcher prefers the repository's portable .NET SDK.
- A second worktree-lease amendment now preserves the existing amendment array
  and is covered by regression tests.
- Test-only dependencies now use `Microsoft.NET.Test.Sdk` 17.14.2, `xunit`
  2.9.3, `xunit.runner.visualstudio` 3.1.5, and `coverlet.collector` 6.0.4
  from nuget.org. Their declared licenses are MIT, Apache-2.0, Apache-2.0, and
  MIT respectively.
- A transitive NuGet vulnerability audit now reports no known vulnerable
  packages across all 11 solution projects.
- Image-skin loading now bounds manifest size, image count, image paths, PNG
  file size, PNG dimensions, decoded width, and rejects image reparse points.
  PNG resource limits are checked again after a replacement before a new decode.
- Codex cache-read and cache-write counts are classified as subsets of input,
  billed once at their category-specific rates, and clamped to the reported
  input total. A missing Codex total is reconstructed as input plus output
  without adding cache details a second time.
- Release ZIPs use the canonical `SessionPaws-<version>-win-x64/` top-level
  directory, and the packaging regression suite guards that path.
- Agent guidance uses one authoritative contract, an explicit worktree lease,
  separated runtime/development privacy boundaries, exact-SHA release gates, and
  a self-contained packet for independent Claude/GPT review.
- Independent GPT and Claude reviews were completed and reconciled in
  `work/collab/20261128-1747-agent-guidance-three-way-codex.md`.
- A Codex self-reflection pass now records confirmed implementation defects,
  unverified assumptions, and the preventive rules/tests added for each.
- Startup, settings, monitoring, tray disposal, skin-manifest path handling, and
  diagnostics now fail closed or degrade with user-facing messages instead of
  allowing recoverable I/O/native failures to escape.
- The packaging script now defaults to official assets without community skins,
  keeps WPF trimming disabled, and enables single-file compression.
- The app no longer references the unused provider project at runtime; the
  provider contract remains in the solution for Phase 1.
- Agent guidance now has one canonical file at `docs/ai/agent-guidance.md`;
  root `AGENTS.md`, `CLAUDE.md`, and `.cursor/rules/` are thin discovery
  entry points. The redundant `CLAUDE_HANDOFF.md` was merged and removed.

## Open manual and environment verification

- Measure idle and active CPU/memory against the documented thresholds.
- Visually verify bubble timing, live size preview, transparency, drag
  smoothness, and taskbar clearance on the target desktop.
- Verify Claude Desktop switching, mixed-agent switching, and mixed-DPI
  behavior on suitable hardware or record a user-approved waiver.
- Verify live file replacement/rotation and reconcile provider billing.

## Current local locations

- Source repository: `<source-repo>`; resolve it with
  `git rev-parse --show-toplevel`.
- Installed application: `<install-dir>\AgentPet-0.1.0-alpha.1-win-x64`.
- ZIP backup: `<backup-dir>\AgentPet-0.1.0-alpha.1-win-x64.zip`.

The source path is temporary but currently contains the known build environment.
Move it only after installing a system .NET 8 SDK and updating GitHub Desktop.

## Product decisions

- Local-first, no content upload, no telemetry.
- Original vector character is the default.
- DeepSeek and Claude community skins are optional development assets.
- Displayed costs are estimates, never provider bills.
- No automatic Hook installation or destructive config merge.
- Bubble sits to the left of the pet, with three shrinking tail bubbles.
- Settings and context menu use the upstream-inspired deep-sea visual system.
- 2026-11-29: Rename the public identity to `SessionPaws`, described as a
  local-first status monitor and desktop companion for AI coding agents.
  Preserve historical tags/Releases and perform the GitHub repository rename
  only as a separately authorized external operation.
- 2026-11-29: Public project descriptions state that development is
  human-directed and AI-assisted without claiming independent professional
  review or guarantees.

## Known limitations

- APINebula/DeepSeek actual billing is not reconciled.
- Hooks, quota APIs, installer, updater, and code signing are not implemented.
- Community-skin provenance still requires release-risk review.
- Manual performance, mixed-DPI, live file rotation, and some GUI gates remain.
- GitHub Topics have not yet been saved successfully.
- Early Git history contains a placeholder author and a public Gmail address.
- The machine has .NET runtimes but no permanent .NET 8 SDK.
- The review's identified code-level remediation items are closed. Provider
  billing reconciliation and the documented manual/environment gates remain.
- The GitHub repository is still `AgentPet`; the SessionPaws source package and
  local-state migration have not been published.
- The settings/checkpoint migration is covered by synthetic tests but has not
  been exercised against the user's real `%LOCALAPPDATA%\AgentPet` data.
- Structural guidance checks cannot detect arbitrary natural-language policy
  contradictions; semantic review remains required.
- Provider balance credentials and user-consent handling require product design
  before implementation.
- `docs/privacy-allowlist.md` is provisional and requires user approval before
  adding fields; the current listed fields match the parser implementation.
- A self-contained SessionPaws ZIP can now be built locally. Publication to
  GitHub remains pending separate authorization and remote CI.

## Next priorities

1. Review, commit, and publish the SessionPaws identity migration, then perform
   the separately authorized GitHub repository rename.
2. Complete Phase 1 Hooks with backup, idempotency, fast-fail, and rollback.
3. Reconcile one real usage day with APINebula/DeepSeek billing.
4. Complete performance and high-DPI/manual acceptance gates.
5. Add installer, updater, code signing, and release automation.

## New-task prompt

```text
You are the maintainer of SessionPaws, a local-first Windows desktop pet for Codex
and Claude Code. `SessionPaws` is the source identity; the public GitHub
repository may still use the historical `AgentPet` name. Use the existing
repository in the current working directory.

Read AGENTS.md, docs/project-state.md, docs/architecture.md, docs/prd.md,
docs/acceptance.md, and docs/licensing-risk.md before changing code.

Check git status, current branch, remote synchronization, and CI state. Follow
the privacy and release rules in AGENTS.md. Keep the task scoped to one feature,
fix root causes, add regression tests, and report verified and unverified work.

Use scripts/worktree-lease.ps1 to claim the worktree before editing. Create a
task-recovery record from work/collab/task-recovery-template.md. Do not commit,
push, create or move tags, create Releases, install dependencies, or modify
global configuration unless the current user request explicitly authorizes it.

Task scope: <single concrete milestone>
```
