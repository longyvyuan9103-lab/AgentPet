# Collaboration protocol

## Roles

Codex:

- Owns repository implementation and test execution.
- Produces review packets at milestone boundaries.
- Resolves review findings and records rejected suggestions.

Claude Desktop:

- Provides independent requirements and architecture review.
- Reviews diffs, edge cases, privacy, and release readiness.
- Does not concurrently edit the active working copy.

## Milestone loop

1. Prepare a compact review packet.
2. Ask Claude for findings only.
3. Triage findings in `work/collab/claude-feedback-YYYYMMDD.md`.
4. Implement accepted findings.
5. Re-run tests and request final milestone review.

## Free-plan efficiency

Use Claude at most twice per milestone: one architecture review and one
completion review. Do not send full session logs or prompt content.
