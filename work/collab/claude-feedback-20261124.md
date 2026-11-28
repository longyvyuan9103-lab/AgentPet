# Claude Phase 0 review

## Verdict

Phase 0 cannot be signed off yet. The architecture remains accepted.

## Triage

Accepted and promoted to Phase 0:

- Persist file offsets, response/message dedupe keys, and usage aggregates.
- Add restart, truncation, rotation, malformed-line, oversized-line, and
  continuous-write tests.
- Bound JSONL line buffering and preserve byte-based line offsets.
- Prevent debounce starvation.
- Add a single-instance guard.
- Define multi-session character selection as the most recently active session.
- Align PRD and acceptance documents.

Accepted for Phase 1:

- Hook-driven waiting, completion, error, and limit detection.
- Hook install/uninstall with entry-level merge and rollback.
- Precise idle behavior using session hooks.

Deferred:

- Online skin catalog.
- Complete ZIP importer and image-bounds validation.
- Cross-platform UI.

Needs evidence:

- Exact Codex/Claude usage semantics with sanitized real-log fixtures.
- Whether response/message IDs remain stable across restored or forked sessions.
- Real GUI behavior under high DPI, multiple monitors, and fullscreen.

## Resolution update

Implemented in the current worktree:

- Non-object JSON and file access failures no longer terminate timer callbacks.
- The debounce uses one pending timer instead of resetting indefinitely.
- File offsets, dedupe keys, and usage are persisted atomically.
- Restart tests resume without double counting.
- Real metadata inspection confirms Codex uses `token_usage_record` with a
  stable `response_id`.
- Single-instance behavior is verified manually.
- Initial reads and incremental reads use the same complete-line reader.
- Agent type is selected from the monitored root, not path text.
- File replacement, truncation, watcher recovery, and soft idle handling were
  added.
- Snapshot ordering and user-hidden behavior were fixed.
- Claude provider is no longer hardcoded as Anthropic.
- Dedupe and turn-model maps are bounded.
- Skin validation now has null, ID, row, frame, and FPS limits.

Still open:

- Targetable GUI screenshot verification.
- Continuous-write watcher timing and five-minute active-load benchmark.
- Live file replacement or rotation against an actual writer.
- Hook-driven precise waiting/completion and full rollback testing.

## Second review resolution

- Active sessions and parser contexts are checkpointed.
- Same-state diagnostics remain visible after restart with the same model.
- Reconciliation only stats files and does not open unchanged logs.
- Failed reads use exponential backoff instead of 300 ms retry loops.
- Checkpoint writes are throttled and forced on shutdown.
- User-hidden state resets after a visible-session gap.
- Diagnostics defaults to an isolated temporary state and reports per-agent
  metadata totals.
- Dedupe persistence is ordered, status-only Claude events no longer consume
  dedupe quota, and content-free usage lines receive a file/line fallback key.
- Fingerprinting uses the first complete line, avoiding small-file append resets.
- The DeepSeek-style assets and derived Claude palette variant are development
  assets with recorded MIT provenance; public-release legal verification remains
  an explicit release gate.
