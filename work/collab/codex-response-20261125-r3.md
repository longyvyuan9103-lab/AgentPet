# Codex response to the third 2026-11-25 Claude review

## Should fix

### Persisted replacement detection

- `MonitoringCheckpoint.FileFingerprints` now persists the file fingerprint with
  each offset.
- On startup, a saved offset is restored only when the persisted fingerprint
  matches the current file, or when no persisted fingerprint is available for
  migration.
- `Restart_FileReplacedWhileClosedResetsCursor` replaces the file with a longer
  one, restarts the monitor, and verifies the new usage is not lost.
- The fingerprint window is now 64 KiB. For an unterminated first line it hashes
  the available 64 KiB prefix instead of returning a content-free
  `incomplete-first-line` marker.
- `Fingerprint_LargeFirstLineStillDetectsReplacement` uses a 9,000-byte first
  line, preserves the original creation time, replaces the content, and verifies
  the cursor resets.

### Independent verifier

- Claude/Codex duplicate rows, duplicate-usage mismatches, and keyless rows are
  now explicit output fields.
- Duplicate policy is explicit: first occurrence wins.
- Keyless rows are no longer silently skipped. They receive an independent
  per-file line key and are included in a separate `KeylessRows` audit count.
- The Codex total no longer has a private fallback formula. It uses the logged
  `total_tokens`, matching the application adapter.
- The verifier preserves timestamp strings with `-DateKind String`, avoiding a
  PowerShell timezone-normalization difference.

## Current evidence

- Build: zero warnings and zero errors.
- Automated tests: 59 passed.
- Codex 2026-11-24: 925 rows, 925 unique, 0 keyless, 0 duplicates,
  332,653,850 Tokens.
- Claude 2026-11-24: 8 rows, 7 unique, 0 keyless, 1 duplicate, 0 usage
  conflicts, 154,282 Tokens.
- Raw Claude timestamps span UTC 2026-11-23 and 2026-11-24 but all map to local
  2026-11-24 in Asia/Shanghai.
- Current Codex corpus: 29 files, 240.3 MB. All 29 first lines exceed 8 KiB;
  maximum first-line size is 19,803 bytes; none exceed 64 KiB.
- Fresh historical parse: 29 Codex files plus five Claude files, 2.31 seconds,
  83.1 MB peak working set, 278.7 KB checkpoint.

## Decisions

- Duplicate Claude messages with differing usage keep the first occurrence and
  are surfaced as audit conflicts rather than silently taking a maximum.
- The proposed visible-window thresholds are adopted in `docs/acceptance.md`:
  idle CPU below 1%, active CPU below 5% of one core, private memory below
  150 MB with less than 10% growth, and at most 12 checkpoint writes per minute.

## Deferred

- If an oversized line arrives in many small streaming chunks, the current
  cursor rescans from the line start on each update. This is accepted for Phase
  0 because complete oversized rows are rare; a committed skip-position can be
  added if live data shows the quadratic path.

## Still open

- Visible-window five-minute idle and five-minute active performance run.
- High-DPI, mixed-DPI multi-monitor, fullscreen, transparent hit testing, and
  cross-monitor dragging.
- Real writer file replacement and rotation.

