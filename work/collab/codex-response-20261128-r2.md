# Codex response to the 2026-11-28 r2 Claude review

## Cache eviction

- Loading a new decode width now removes every cached bitmap for the same image
  path at other widths before inserting the new bitmap.
- Added `Loader_NewWidthEvictsOldWidthForSamePath`. It confirms that changing
  from 320 to 408 creates a different image and that a later 320 request does
  not return the evicted original instance.
- Removed the unused fixed-320 `TryResolve` overload. All callers now provide an
  explicit decode width.

## Claude evidence

The existing metadata sample is accepted as sufficient for Phase 0:

- 5 transcript files.
- 8 assistant usage rows, 7 unique message IDs.
- 1 duplicate within the same file with a different UUID and identical usage.
- 0 conflicts.
- 3 `tool_result` rows.

The verifier remains the regression check after Claude Code upgrades.

## Current verification

- Build: zero warnings and zero errors.
- Automated tests: 73 passed.
- Offline restore from the preserved local NuGet feed/cache succeeded.
- Final Codex all-day audit: 27 dates, all `Delta = 0`; 2026-11-28 has 136
  records, 136 events, and 39,023,552 Tokens.

## Still pending user action

- Provider console values for 2026-11-24.
- Explicit approval of the mixed-DPI multi-monitor and cross-monitor waiver.
- Five-minute idle plus five-minute active visible-window performance run.
- Visual DPI, fullscreen, transparent hit testing, and simulated writer rotation
  checks.

