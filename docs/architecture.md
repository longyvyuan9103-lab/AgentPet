# Architecture

## Identity dimensions

```text
Agent:    ClaudeCode | Codex
Provider: local | DeepSeek | Anthropic | OpenAI | custom gateway
Model:    concrete model identifier from logs
Activity: idle | thinking | working | waiting | done | error | limit
```

The character is chosen from model and provider. Activity chooses an animation
within the character.

## Runtime flow

```text
Codex JSONL -----------\
Claude JSONL ------------> parsers -> normalized events
Future agent hooks -----/
                                  |
                                  v
                         session tracker
                         usage ledger
                         theme resolver
                                  |
                                  v
                       WPF pet and tray UI
```

## Modules

- `SessionPaws.Core`: platform-independent domain and state machine.
- `SessionPaws.Adapters.*`: untrusted local log parsing.
- `SessionPaws.Providers`: optional quota/balance adapters.
- `SessionPaws.Skins`: skin manifest and package validation.
- `SessionPaws.App`: Windows UI and local integration.

## Timing

- File changes are debounced for 300 ms.
- The debounce must coalesce events without unbounded reset while a file is
  continuously written.
- Log-only Phase 0 uses a conservative idle timeout because long-running tools
  can be silent; Hooks will provide precise waiting and completion later.
- When sessions use different models, the most recently active session chooses
  the current character and the badge shows the total session count.
- Future provider balance requests should be no more frequent than once per
  minute unless the provider documents stricter or looser requirements.

## Persistence

- Parsers copy only fields listed in `docs/privacy-allowlist.md` into normalized
  events. Prompt, response, tool-input, and tool-output values are not
  deserialized into domain objects.
- Temporary parsing buffers are bounded and do not retain conversation content
  after the required metadata has been extracted.
- Exceptions, diagnostics, checkpoints, debug output, and crash reporting do not
  contain raw log lines or unfiltered JSON objects.
- Metadata allowlist changes require privacy regression tests.
- File offsets are stored by a hash of the absolute log path.
- File fingerprints are persisted with the offsets. On restart, a changed
  fingerprint resets the cursor before any saved offset is restored.
- Checkpoint merging preserves offset, fingerprint, and parser metadata for
  files that were not visited during the current run. Missing-file removal
  records the hashed key so it is pruned on the next successful save.
- The checkpoint contains offsets, processed response/message IDs, and at most
  60 days of aggregated usage.
- Checkpoints are written as one atomically replaced JSON document.
- Settings and monitor checkpoints default to `%LOCALAPPDATA%\SessionPaws`.
  When the new file is absent, the application reads the historical
  `%LOCALAPPDATA%\AgentPet` file and attempts a non-overwriting atomic copy.
- The legacy file is retained. An existing current-state file always wins, and
  a corrupt current-state file is not silently hidden behind legacy data.
- A failed migration copy leaves the validated legacy state available in
  memory; a later save or startup retries without replacing a concurrently
  created current-state file.
- Parser context and active session summaries are persisted alongside offsets.
- The file-head warm-up remains a compatibility fallback when no parser context
  exists.
- Reconciliation only stats known files and schedules reads after meaningful
  length or write-time changes.
- Unreadable files use bounded exponential backoff.
- File replacement is detected using creation time and a prefix fingerprint.
- The fingerprint hashes the first complete line, or the first 64 KiB when the
  first line is longer, so large Codex session metadata remains content-sensitive.
- The fingerprint includes file creation time. A backup or synchronization tool
  that restores a file with a new creation time may cause one harmless full
  re-read; persisted dedupe keys prevent double counting.
- Fallback usage keys include that fingerprint so a keyless usage row at the
  same byte offset in a replaced file is not mistaken for the old row.
- Untrusted labels and numeric counters are bounded at adapter/core boundaries;
  SessionTracker, UsageLedger, and checkpoint restore enforce collection limits.
- Persisted session and deduplication identities use validated SHA-256 forms;
  malformed `sha256:` prefixes are re-hashed rather than accepted verbatim.
- Timestamp replay is clamped to a bounded window, and cumulative Token
  arithmetic saturates instead of overflowing.
- Checkpoints carry a monotonically increasing in-process generation; the save
  gate refuses to overwrite a newer generation with an older snapshot.
- A corrupt checkpoint is archived and replaced rather than blocking startup.
- `DiscoveryStartDate` is an opt-in diagnostics boundary for replaying historical
  transcripts without changing the normal "today" startup filter.
- Known limitation: a file deleted while the application was not running cannot
  be matched to its persisted path hash, so its small checkpoint entry may
  remain indefinitely. Entries are removed when an in-process cursor observes
  the deletion. This does not affect current-day accounting.
- Phase 0 accepts WPF's system-level DPI behavior and does not enable mandatory
  PerMonitorV2. Mixed-DPI secondary displays may therefore use bitmap scaling.
  Community skin decode width follows the current pet size and DPI to reduce
  avoidable blur on a single monitor.
- Window position persistence is deferred to Phase 1. When added, positions
  must be clamped to the current virtual screen bounds.
- The visible window size is derived from the current pet size and, while open,
  the measured bubble size. Resizing keeps the bottom-right anchor stable so
  changing size does not visually relocate the pet.
- Drag and resize operations clamp the window inside the current desktop work
  area. The bubble auto-hides after five seconds and the window shrinks back to
  the pet surface.
- Dragging uses a single pointer-delta loop; WPF `DragMove` is not combined with
  concurrent position clamping, which previously caused flicker and jumps.
- UI display sequence values and monitor snapshot sequence values are tracked
  independently so repeated forced refreshes cannot discard newer monitor data.
- The bubble overlaps the pet's top edge instead of occupying a separate full
  row. Transparent margin is excluded from the screen-edge calculation, so the
  visible pet can reach all work-area edges without hiding below the taskbar.
- Costs are estimated from separately stored input, cache-read, cache-write,
  and output counts. The estimator never bills cache-hit Tokens at the full
  input rate, and its built-in rates are reference estimates until
  provider-specific gateway pricing is supplied.
- Codex cache-read and cache-write counts are subsets of its input total. Both
  are removed from uncached input, their category rates are applied once, and
  inconsistent details are clamped so they cannot exceed reported input.
  Reasoning output is a subset of output and is not charged a second time.
- A lightweight window-title probe treats a visible `Claude` desktop window as
  an external presence state. This changes the displayed agent/skin but does not
  claim access to Claude Desktop usage or billing.
- Image-skin manifests are limited to 64 KiB, 32 image entries, and 256
  characters per image path. PNG files are limited to 8 MiB, 2048 pixels per
  dimension, and 4,194,304 pixels. Reparse-point images are rejected.
- PNG signature, IHDR dimensions, file size, and reparse attributes are checked
  again before a new decode, and decode width is clamped to the dimension bound.
  This prevents a manifest-validated file from bypassing limits after replacement.
- Log reading receives the monitor stop token and checks cancellation between
  buffer reads, bounding shutdown work during large-file scans.
- Watcher-driven deletion and periodic reconciliation share one cursor-removal
  path that records checkpoint cleanup keys.
- Checkpoint save failures increment a diagnostics counter while accounting
  remains in memory for a later retry.
