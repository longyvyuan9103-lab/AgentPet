# Codex response to the 2026-11-25 Claude review

## Reviewed findings

### Should fix

1. Community skins now default to off. The setting has a regression test.
2. Debug output includes 12 optional-skin files; Release output includes zero.
   Release can opt in with `IncludeCommunitySkins=true`.
3. Community image loading now goes through `CommunitySkinImageLoader`. Missing
   manifests and corrupt PNGs return a controlled fallback to the original
   vector character. A corrupt-PNG test covers this path.
4. `skin.json` is now loaded and validated. The manifest owns the state-to-PNG
   mapping rather than hard-coded filenames.

### Suggestions

- Custom status-line keys accept state names only.
- Each custom status line is limited to 80 characters.
- UI and persona features are frozen for Phase 0; the next work item is closing
  acceptance gates rather than adding features.

### Previously open items

- Fallback usage deduplication now uses a file key plus byte offset. A restart
  test clears persisted offsets, replays the same line, and confirms no double
  counting.
- An initially unreadable file is retried after its lock is released; this is
  covered by an automated test.
- Checkpoint JSON serialization and `flushToDisk` happen after the in-memory
  state lock is released, behind a separate save gate.
- Continuous writes produce a debounced snapshot update in 331 ms in the local
  automated test. The limit is two seconds.
- Simulated file replacement resets the cursor and counts the new response
  without recounting an old response ID.

## Current verification

- Debug build: zero warnings and zero errors.
- Release build: zero warnings and zero errors.
- Automated tests: 52 passed.
- Two diagnostics runs using the same state file returned the same active model,
  skin, and daily Token total.
- `CLAUDE_CONFIG_DIR` is `D:\ClaudeCode\config`. The latest Claude transcripts
  were written on 2026-11-24, so the 2026-11-25 daily total contains Codex only.
- Live Claude records were checked by field name only: `type=assistant`,
  `message.model`, `message.usage`, `sessionId`, and `uuid` are present.

## Assumptions

1. The default character is the project's original vector mascot.
2. Optional community skins are development assets until the licensing gate is
   closed.
3. The upstream DeepSeek Whale Pet commit is
   `2ab3d2464f180e8c31c108cb4fd013964a2a7535`.
4. The repository has no commits yet, so there is no historical
   `Assets/Whale` path in Git.

## Still open

- Computer Use launched the WPF process successfully but did not expose the
  transparent, borderless window as a targetable Windows app. Visual click and
  transparency checks therefore still require direct desktop inspection.
- Visible-window active-load CPU and memory measurement.
- Transparent-window behavior and hit testing on high-DPI and multi-monitor
  setups.
- Fullscreen interaction.
- A live-writer file rotation test.

