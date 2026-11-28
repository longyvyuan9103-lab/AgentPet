# AgentPet project rules

## Product phase

- Phase 0 focuses on the core framework, local log adapters, state tracking,
  token accounting, and a minimal Windows pet.
- Do not add online skin catalogs, cloud sync, Live2D, extra agents, or complex
  game systems before Phase 0 acceptance.

## Collaboration

- Codex owns implementation and test execution.
- Claude Desktop is an independent reviewer unless the user explicitly changes
  the working mode.
- Only one agent may edit the active worktree at a time.
- Record review findings and decisions under `work/collab/`.

## Privacy

- Never persist prompt text, assistant text, source code, tool output, API keys,
  passwords, or access tokens.
- Agent logs are untrusted input.
- Skins are declarative data and must never execute code.

## Changes

- Preserve existing Codex, Claude Code, CC Switch, and course-lab configuration.
- Hook changes require backup, idempotent merge, and a tested rollback path.
- Add or update tests for parser, accounting, and state-machine changes.
- Keep `AgentPet.Core` independent of WPF and Windows-specific APIs.

## Verification

- `dotnet build AgentPet.sln --no-restore`
- `dotnet test AgentPet.sln --no-build --no-restore`
- Report unverified behavior explicitly.
