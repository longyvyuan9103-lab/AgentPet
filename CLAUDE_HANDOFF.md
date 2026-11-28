# Claude handoff

This folder is a clean snapshot of the AgentPet Phase 0 repository.

## Read first

1. `work/collab/current-review.md`
2. `work/collab/codex-response-20261128-r3.md`
3. `work/collab/claude-feedback-20261128-r3.md`
4. `work/collab/claude-feedback-20261124.md`
5. `docs/prd.md`
6. `docs/architecture.md`
7. `docs/acceptance.md`
8. `AGENTS.md` and `CLAUDE.md`

## Current state

- Build succeeds with zero warnings.
- Ninety-one unit and integration tests pass.
- Architecture is accepted.
- Phase 0 is not signed off.
- Persistence and metadata diagnostics are implemented.
- Active GUI/load validation, high-DPI/multi-monitor hit testing, and Hook
  integration remain open.

## Collaboration rule

Claude reviews and reports findings. Codex owns implementation in the active
worktree. Do not edit this snapshot concurrently unless the user explicitly
assigns separate files and a separate branch.

## Privacy

Do not request or include API keys, prompt text, response text, source code from
the user's projects, or full agent logs. Use synthetic fixtures and metadata
samples only.
