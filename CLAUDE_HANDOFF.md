# Claude handoff

Read `AGENTS.md` and `docs/project-state.md` first. Those files are the current
source of truth for project scope, release state, constraints, and next work.

Claude acts as an independent reviewer unless the user explicitly changes the
working mode. Do not edit the same active worktree as Codex concurrently.

Record durable review findings under `work/collab/`. Do not request or include
API keys, tokens, prompt text, assistant text, source code from user projects,
or raw agent logs. Use synthetic fixtures and metadata-only diagnostics.
