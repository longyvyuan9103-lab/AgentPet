# AgentPet project rules

## Read first

Before changing behavior, read:

1. `docs/project-state.md`
2. `docs/architecture.md`
3. `docs/prd.md`
4. `docs/acceptance.md`
5. `docs/licensing-risk.md`

Update `docs/project-state.md` at the end of each meaningful milestone so a new
task can recover context without relying on the full chat history.

## Current phase

- `v0.1.0-alpha.1` is published as a GitHub pre-release.
- Phase 0 code, Windows CI, packaging, and installation are working.
- Remaining work is Alpha hardening, Phase 1 Hooks and billing validation.
- Do not describe estimates as actual provider billing.

## Product boundaries

- Keep AgentPet local-first and metadata-only.
- Never persist prompt text, assistant text, source code, tool output, API keys,
  passwords, or access tokens.
- Agent logs are untrusted input.
- Skins are declarative data and must never execute code.
- Preserve existing Codex, Claude Code, CC Switch, and course-lab configuration.
- Do not add cloud sync, Live2D, online skin markets, or extra agents without an
  explicit product decision.

## Architecture

- `AgentPet.Core` owns parsing-independent state, usage, settings, and
  persistence concepts.
- Codex and Claude adapters remain independent.
- The WPF shell consumes snapshots and must not own parser/accounting logic.
- Checkpoints and deduplication must stay restart-safe.
- UI layout should remain deterministic and covered by rendering/layout tests.

## Collaboration

- Codex owns implementation and test execution.
- Claude Desktop may be used as an independent reviewer.
- Only one agent may edit the active worktree at a time.
- Record durable review decisions in `work/collab/`.
- One task should cover one product scope; split unrelated work into separate
  tasks.

## Changes and verification

- Fix root causes and prefer the smallest effective change.
- Add or update tests for parser, accounting, persistence, state-machine, and
  layout behavior.
- Run `dotnet build` and `dotnet test` before release-oriented work.
- Verify a packaged executable from a clean extracted folder.
- Report unverified behavior explicitly.

## Release gates

- Never create or move a public release tag before CI is green.
- Verify every `.sln` project is tracked by Git before tagging.
- Verify Release asset size and SHA-256.
- Do not force-push, rewrite history, delete releases, or move tags without
  explicit user approval.
