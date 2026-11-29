# Product requirements

## Product

SessionPaws is the current product identity of a low-resource status monitor and
desktop companion for local AI coding agents. `SessionPaws` is the approved
future public identity. It displays the active agent and model, reacts to task
activity, and reports local token usage without storing conversation content.

## V1 target

- Windows 10/11 x64.
- Claude Code and Codex.
- DeepSeek, Claude, generic OpenAI-compatible, and local-only usage modes.
- Model and provider-aware skin selection.
- Session-driven show, idle, wait, done, error, and hide states.
- Multiple simultaneous sessions represented by one pet with a count badge.
- Click-to-open speech bubble with configurable tone, nickname, suffix, and
  per-state persona lines.
- Transparent character presentation compatible with the bundled DeepSeek and
  Claude-themed assets.
- Local-first privacy.

## Non-goals

- Reading model reasoning or conversation content.
- Cloud synchronization.
- Executing third-party skin code.
- Guaranteeing third-party billing precision.
- Official vendor branding or mascots.

## P0 acceptance

- Correct model changes are reflected within two seconds.
- Token messages are counted once after restart.
- "Today Tokens" displays the provider-normalized total including reported
  cache reads and cache writes; cost estimation must use cache-aware categories
  and must not multiply this total by a flat input price.
- The bubble reports today's estimated cost, today's Token total, and the latest
  model response's Token count and estimated cost. Reference prices are marked
  approximate until gateway-specific rates are confirmed.
- Existing agent hooks remain intact during future installation steps.
- No prompt or code content is written to SessionPaws data.
- Parser changes preserve the explicit metadata allowlist and privacy regression
  coverage.
- The pet hides after the configured idle timeout.

Restart deduplication is a Phase 0 requirement and remains covered by
integration tests proving that persisted offsets, response IDs, and daily
aggregates survive restart. A semantically invalid or unsupported checkpoint is
archived and replaced rather than passed into runtime state.
