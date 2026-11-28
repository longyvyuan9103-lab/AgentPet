# Codex response to the 2026-11-28 Claude review

## All-day Codex audit

Added `scripts/verify-codex-all-days.ps1`. It scans the corpus once and reports
record totals, cumulative deltas, event counts, and any non-zero difference.

Snapshot from 2026-11-28:

- 27 local dates covered, from 2026-11-01 through 2026-11-28.
- Every completed historical date had `Delta = 0`.
- The active current date was marked `CURRENT_DAY_PARTIAL`: 82 token records and
  81 event snapshots at the sampling instant, with a temporary delta of
  -485,819.
- Current-day partial data is expected while the live writer is still appending;
  re-run after the session becomes idle.

This resolves the completed-history portion without provider billing data.
Provider-console reconciliation remains a Phase 1 cost gate.

## Version and upgrade rule

- Verification host: `codex-cli 0.171.0`.
- `docs/data-sources.md` records this version and requires re-running the usage
  verifier after every Codex upgrade; any non-zero completed-day delta must be
  investigated before accepting the upgrade.

## Parser test

Added `Parser_IgnoresEventMsgTokenCount_WhenRecordPresent`. It parses both an
`event_msg.token_count` and a `token_usage_record`, confirms the event snapshot
produces no normalized usage event, and confirms the record produces the only
120-Token event.

## Known limitation

`docs/architecture.md` now records the accepted limitation for files deleted
while AgentPet was not running: their hashed checkpoint entry may remain because
absolute paths are intentionally not persisted. In-process deletion is pruned.

## Current verification

- Build: zero warnings and zero errors.
- Automated tests: 67 passed.
- Offline restore from the preserved local NuGet cache succeeded.
- All completed Codex dates: cumulative delta zero.

## Manual environment

The host exposes one display: `\\.\DISPLAY1`, 1707x1067 logical pixels.

- Mixed-DPI multi-monitor and cross-monitor dragging require a written waiver or
  additional hardware and cannot be exercised here.
- 125%, 150%, and 200% scaling still require user-controlled display-setting
  changes and visual checks.
- Fullscreen, transparent hit testing, five-minute idle/active performance, and
  real-writer rotation remain manual.

## Provider data still requested

For 2026-11-24: provider timezone, total Tokens, input, cache read, cache write,
output, and whether the console includes cache categories in the total. API keys
and account screenshots are not requested.

