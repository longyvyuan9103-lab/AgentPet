# Phase 0 review packet

Reviewed: `084005c1d5e3345e59787c68aeabda8ed2a835f7` packet-sha256:`b36fde394aadee3806bd97ffdcf53e8d02e68805366e4f684aaf1d67d73d42ef`
Committed-as: `46ae968963015fb38aee9f73097f5bcc4b61e282`

Latest guidance review:
`work/collab/20261128-1747-agent-guidance-three-way-codex.md`
(reviewed base `084005c1d5e3345e59787c68aeabda8ed2a835f7`).

## Status

Phase 0 is not signed off. Claude and Codex live-log reconciliation is now
closed, but visible GUI, active-load, high-DPI, fullscreen, and live-writer
rotation gates remain open.

## Goal

Validate the AgentPet foundation before adding real Hook installation or
provider balance queries.

## Implemented

- Modular .NET 8 solution.
- Codex and Claude JSONL adapters.
- Incremental JSONL reader.
- Deduplicated session tracking and daily usage ledger.
- Model/provider/agent theme resolver.
- Declarative image-skin loading and required-state validation.
- Transparent WPF pet with local log watcher and tray.

## Verified in the current snapshot

- Solution builds with zero warnings.
- Ninety-one unit and integration tests pass.
- Smoke launch stays responsive.
- Isolated idle sample: 0 CPU seconds over five seconds and about 60 MB private
  memory.
- A two-instance test keeps the first process and exits the second with code 0.
- Real-log diagnostics with `CLAUDE_CONFIG_DIR=D:\ClaudeCode\config` resolves
  the active model to `deepseek-flash`, the skin to `deepseek`, and keeps the
  same Token total across two runs using the same state path.
- Historical Claude transcripts were replayed through the monitor using
  `--include-history`. Five files contain eight assistant rows with both
  `message.id` and `uuid`; one `message.id` is repeated within the same file.
  The app and `scripts/verify-usage.ps1` both report seven unique responses and
  154,282 normalized Tokens for 2026-11-24.
- Independent reconciliation reports 332,653,850 Codex Tokens for 2026-11-24,
  matching the application ledger.
- Restart tests prove that checkpointed offsets and usage retain 120 tokens,
  then increase to 170 after one new response.
- Malformed and oversized JSONL lines, incomplete final lines, BOM/CRLF,
  deduplication, skin validation, and single-instance behavior are covered.
- Character size, speech tone, nickname, custom suffix, and bubble visibility
  preferences are persisted and covered by tests.
- Editable persona-card status lines are persisted and override preset tone
  phrases.
- Active session summaries and parser contexts survive restart. Two diagnostic
  runs using the same state returned the same active model and token total.
- Reconcile performs stat checks first and only schedules changed files.
- Transient read failures use bounded exponential backoff.
- Checkpoint writes are throttled and idle reconciliation does not require
  opening unchanged log files.
- Optional community skins default to disabled. Debug builds include them;
  Release builds exclude them unless explicitly enabled.
- Skin images load from `skin.json`; missing or corrupt manifests/images fall
  back to the original vector character.
- Restart-safe fallback deduplication uses file fingerprint plus byte offset and
  has regression coverage, including keyless usage at the same offset after a
  file replacement.
- File fingerprints are persisted in the checkpoint. Replacing a file while the
  application is closed resets the cursor on the next launch.
- Offsets, fingerprints, and parser contexts for files not visited in the
  current run are preserved instead of being dropped on checkpoint save.
- Deleted files with an in-process cursor are pruned on the next save; deleting
  and recreating the same path stores the new cursor.
- Idle monitoring for 12 seconds performs no writes after startup.
- Fingerprints hash the first complete line, or the first 64 KiB for a longer
  first line. All 29 current Codex files have first lines over 8 KiB; the largest
  is 19,803 bytes.
- The continuous-write test keeps generating events for four seconds; the first
  watcher update is still required within two seconds.
- Retry coverage now uses `Start()` with no later file change, so it exercises
  `retryDue` rather than an unconditional refresh.
- Checkpoint generations are monotonic and a concurrent-refresh test verifies
  the newest state survives.
- Checkpoints carry a save generation; older snapshots cannot overwrite newer
  ones.
- Unterminated oversized lines keep the cursor at the line start until a newline
  arrives, preventing their tail from being parsed as a new JSON row.
- Generated `work/diagnostics-*` checkpoints are ignored by Git.
- First-run historical parse covered 29 Codex files (240.3 MB) and five Claude
  files (0.52 MB), completed in 2.31 seconds with a measured peak working set
  of 83.1 MB and a 278.7 KB checkpoint. This is parser evidence, not a
  substitute for visible-window active-load acceptance.
- The independent verifier reports Claude duplicates 1, duplicate-usage
  conflicts 0, and keyless rows 0; Codex duplicate and keyless counts are both
  zero for the sampled day.
- Codex semantic audit reports 466 output decreases across 917 adjacent
  comparisons and zero drops in the separate cumulative total field. The
  day-bounded cumulative delta is exactly 332,653,850, matching
  `token_usage_record`; the separate summed `last_token_usage` field has five
  extra event rows and overcounts by 1,257,760. This still requires one
  provider-console reconciliation before Phase 1 cost work.
- Final all-day cumulative audit on 2026-11-28 covered 27 dates. Every date,
  including 2026-11-28, had delta zero; no mismatch or non-zero-delta days
  remain.
- Codex version at verification time: `codex-cli 0.171.0`.
- Community skin decode width now scales with pet size and monitor DPI; the
  previous fixed 320-pixel decode width was removed.
- Loading a new decode width evicts earlier widths for the same image path.
- Real Claude sample now documents one same-file duplicate and three
  `tool_result` rows.
- The main window now shrinks to the visible pet when the bubble is closed,
  expands upward for the bubble, and clamps itself inside the screen work area.
- Size changes preview while the Settings dialog is open and preserve the
  bottom-right anchor.
- The bubble is independently redesigned and auto-hides after five seconds.
- The classic double-tail bubble now overlaps the pet instead of leaving a
  large transparent gap.
- The bubble shape uses the upstream classic outline mirrored toward the pet,
  with compact text sizing inside the safe area.
- Dragging uses manual pointer deltas; the visible pet is clamped to the work
  area, preventing flicker, jumps, and taskbar overlap.
- Settings uses a card-based navy/cream layout with immediate preview.
- A visible window titled `Claude` switches the pet to Claude desktop presence.
- Right-click → "切换形象" supports automatic or explicit Codex/Claude choice
  when multiple agents are active.
- Drag movement is now driven by absolute pointer deltas instead of mixing WPF
  `DragMove` with position clamping.
- Bubble contents include today's estimated cost, today's Token total, and the
  latest response's Token and estimated cost.

Not verified:

- One day's Codex total against the APINebula or DeepSeek provider console.
- Visual rendering of the pet UI in a targetable interactive desktop session.
- Active-load CPU and memory while logs are continuously written.
- Transparent-window behavior under high DPI, multiple monitors, and fullscreen.
- Hook-driven waiting, completion, error, and limit states.
- A long-duration active-load benchmark while the WPF window is visible.

## Review focus

1. Token accounting semantics and duplicate prevention.
2. JSONL partial-write and file rotation handling.
3. Threading between watcher callbacks, aggregation, and WPF updates.
4. Session expiry and completion-state behavior.
5. Privacy boundaries and future Hook rollback design.
6. Phase 0 scope discipline.
7. Today's displayed Token total is explicitly the provider-normalized total
   including cache categories; cost must use separate cache-aware pricing.
