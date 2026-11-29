# Acceptance checklist

Status labels used by `docs/project-state.md`:

- Implemented: the behavior exists in source.
- Automated verified: regression tests pass.
- Manually verified: the documented manual procedure passed.
- Environment verified: the behavior passed on the documented target environment.
- Blocked: required verification cannot currently be performed.
- Waived: the user approved a documented exception.

Do not describe a feature as fully accepted while its required manual or
environment verification remains open.

## Phase 0

- [x] Solution builds with zero warnings.
- [x] Unit tests cover model routing and token deduplication.
- [x] Codex and Claude parsers handle synthetic fixtures.
- [x] JSONL reader leaves partial final lines unread.
- [x] Verify with the user's live Codex and Claude metadata logs.
- [x] Independently reconcile Codex and Claude daily totals with
  `scripts/verify-usage.ps1`.
- [x] Audit every completed local Codex date with
  `scripts/verify-codex-all-days.ps1`; all completed dates have zero
  record-versus-cumulative delta.
- [x] Re-run the all-day audit after the 2026-11-28 Codex session becomes idle;
  the current date returned `Delta = 0`.
- [x] Count a Claude `message.id` repeated within the same file only once.
- [x] Cover same-file Claude duplicate message IDs and first-usage-wins policy.
- [ ] Measure idle and active CPU and memory.
- [ ] Verify transparent-window behavior on the target machine.
- [x] Scale skin decode width from pet size and current DPI.
- [x] Keep the visible window inside the screen work area while dragging and
  resizing.
- [x] Use visible-pet bounds rather than transparent-window bounds for drag
  limits.
- [x] Shrink the window to the pet when the bubble is closed and expand it to
  include the bubble when opened.
- [ ] Visually verify the five-second bubble timeout and live size preview.
- [ ] Verify that opening the Claude desktop window switches the pet to Claude.
- [ ] Verify manual Codex/Claude switching while both are active.
- [ ] Visually verify drag smoothness and taskbar clearance on the target
  desktop.
- [x] Compute estimated today and last-response costs with separate cache
  categories.
- [ ] Validate APINebula-specific rates against provider billing.
- [x] Persist file offsets and dedupe keys, then verify no double counting after
  restart.
- [x] Persist active session metadata and parser context across restart.
- [x] Verify partial, malformed, and oversized JSONL input.
- [ ] Verify file replacement and rotation against a live writer.
- [x] Verify replacement while the application is stopped and a first line
  larger than 8 KiB via automated tests.
- [x] Verify legacy checkpoints without fingerprints continue from a saved
  offset and preserve metadata for unvisited files.
- [x] Verify idle reconciliation performs no checkpoint writes.
- [x] Verify deleted in-process files are pruned and deleted/recreated paths get
  a new cursor.
- [x] Verify that continuous writes still update state within two seconds.
- [x] Verify the single-instance lock. Evidence:
  `work/collab/current-review.md` records the two-instance result.
- [x] Show recent active session metadata in the non-GUI diagnostics tool.
- [x] Diagnostics defaults to isolated state and reports a per-agent split.
- [x] Record first-run historical parse time, peak working set, and checkpoint
  size on the target machine. Evidence in `work/collab/current-review.md`:
  29 Codex files and five Claude files completed in 2.31 seconds, with 83.1 MB
  peak working set and a 278.7 KB checkpoint.

## Phase 1

- [ ] Hook merge is idempotent and backed up.
- [ ] Hook removal restores the previous configuration.
- [ ] Permission waiting and completion events drive animations.
- [ ] Concurrent sessions show a count badge.
- [ ] Reconcile one day's local Token total with APINebula or DeepSeek billing
  before implementing cost estimates.

## Manual performance thresholds

These are Phase 0 acceptance gates for the visible WPF process. The existence
of a public alpha does not waive or close them:

- Idle for five minutes: average CPU below 1% of one core.
- Ten synthetic log lines per second for five minutes: average CPU below 5% of
  one core.
- Private memory below 150 MB and less than 10% growth across the five-minute
  run.
- Checkpoint writes no more than 12 times per minute.

Environment note from 2026-11-28: the test host exposes one display
(`\\.\DISPLAY1`, 1707x1067 logical pixels). Mixed-DPI multi-monitor and
cross-monitor dragging cannot be exercised on this hardware without an
additional display or an explicitly approved written waiver.

Pending user approval:

- [ ] Record a written waiver for mixed-DPI multi-monitor and cross-monitor
  dragging on the single-display host, including known scaling risk and the
  single-monitor limitation.
