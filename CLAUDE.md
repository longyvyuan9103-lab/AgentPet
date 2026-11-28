# Claude collaboration

Follow `AGENTS.md` as the authoritative project contract.

Claude operates as an independent reviewer during Phase 0. Do not edit files in
the active worktree concurrently with Codex. Return findings covering:

- correctness and edge cases;
- privacy and secret leakage;
- log-format assumptions;
- hook safety and rollback;
- test coverage and release readiness.

Use `work/collab/current-review.md` as input and append findings to
`work/collab/claude-feedback.md`.
