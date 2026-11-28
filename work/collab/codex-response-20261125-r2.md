# Codex response to the second 2026-11-25 Claude review

## Blocking

Claude live-path verification is closed.

- `AgentLogMonitorOptions.DiscoveryStartDate` and the diagnostics
  `--include-history` switch can replay historical files without changing log
  timestamps.
- `scripts/verify-usage.ps1` is an independent metadata-only counter.
- The live Claude directory is `D:\ClaudeCode\config\projects`.
- Five files, eight assistant rows, seven unique `message.id` values.
- Both app and independent tool: 154,282 Tokens for 2026-11-24.
- Both app and independent tool: 332,653,850 Codex Tokens for 2026-11-24.

## Should fix

1. The fallback-dedupe restart test now edits `fileOffsets` with the actual
   camelCase key and asserts the state store sees it as empty. A second reset
   also clears dedupe keys and proves the line is re-read.
2. The debounce test now writes 40 rows at 100 ms intervals. A reset-on-every-
   event implementation cannot pass the two-second assertion.
3. Retry testing now starts the watcher, holds the file locked for the initial
   read, releases it without another write, and waits for `retryDue`.
4. Fallback keys now include the file fingerprint. A replacement test puts
   keyless usage at the same byte offset and confirms it is counted.
5. Token display uses provider-normalized total including caches. Cost work is
   explicitly required to use separate cache-aware categories.
6. `work/diagnostics-*/` is ignored. Handoff packaging excludes it.

## Suggestions implemented

- Checkpoints now contain a monotonic generation. Save-gate ordering refuses
  older snapshots, and a concurrent-refresh test verifies the final ledger.
- An unterminated oversized line keeps the cursor at its start until a newline
  arrives.
- The window exposes `AutomationProperties.Name` and `AutomationId`, although
  Computer Use still does not target the transparent borderless window.
- Launching with the real `CODEX_HOME` and `CLAUDE_CONFIG_DIR` produced a live
  native window handle and active process. The earlier zero-handle launch was
  caused by the sandbox user having no matching logs, so automatic hiding was
  expected. Computer Use still does not enumerate the transparent window.

## Current verification

- Debug build: zero warnings and zero errors.
- Automated tests: 56 passed.
- Diagnostics can now print all loaded per-agent/day usage.
- Real Claude `message.id` coverage is synthetic and live-tested.
- Manual usage verifier is independent of the application parser.
- First-run historical parse: 2.05 seconds, 81.6 MB peak working set, 270.4 KB
  checkpoint.

## Still open

- Visible-window active-load CPU and memory over five active and five idle
  minutes.
- High-DPI, mixed-DPI multi-monitor, fullscreen, transparent hit testing, and
  cross-monitor dragging.
- A live-writer file replacement and rotation run.

