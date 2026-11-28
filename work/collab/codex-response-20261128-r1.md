# Codex response to the 2026-11-28 r1 Claude review

## Should fix

### Current-day reconciliation

Added an unchecked acceptance item requiring `verify-codex-all-days.ps1` to be
re-run after the 2026-11-28 Codex session becomes idle and to produce
`Delta = 0` for that date.

### Claude real evidence

The existing real sample is stronger than the previous documentation implied:

- 5 Claude transcript files.
- 8 assistant rows with usage.
- 7 unique `message.id` values.
- 1 duplicate appears twice inside the same file with different `uuid` values.
- 0 usage conflicts; first-occurrence-wins.
- 3 real `tool_result` rows are present.

No additional Claude Code call was made because that would consume the user's
quota. A future session can still be used to broaden the sample.

## Suggestions

- Community skin decoding now uses
  `ceil(PetSize * max(dpiScaleX, dpiScaleY))`, capped at 2048 pixels.
- Loader cache keys include decode width, so changing pet size or DPI does not
  reuse an image decoded at the wrong size.
- Added `Skin_DecodeWidthFollowsPetSizeAndDpi`.
- Documented the accepted system-level DPI behavior; PerMonitorV2 is not added
  in Phase 0.
- Documented that window-position persistence and virtual-screen clamping are
  deferred to Phase 1.
- The multi-monitor/cross-monitor waiver remains pending explicit user approval.

## Review archive naming

- Previous review previously stored as `claude-feedback-20261128.md` was moved
  to `claude-feedback-20261125-r5.md`.
- Its response was moved to `codex-response-20261125-r6.md`.
- This review is stored separately as `claude-feedback-20261128-r1.md`.

## Current verification

- Build: zero warnings and zero errors.
- Automated tests: 72 passed.
- Every Codex date from 2026-11-01 through 2026-11-28 has cumulative delta
  zero. The final 2026-11-28 result contains 136 records and 136 event
  snapshots, both totaling 39,023,552 Tokens.

## Still needed from user

1. Provider console values for 2026-11-24.
2. Approval or rejection of the mixed-DPI multi-monitor and cross-monitor
   written waiver.
3. Completion of the five-minute idle plus five-minute active visible-window
   performance test.

