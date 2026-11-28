# Changelog

All notable changes to this project will be documented here.

## Unreleased

- Added the initial modular solution structure.
- Added Codex and Claude JSONL parsers.
- Added session tracking and model-to-theme resolution.
- Added token usage deduplication and daily aggregation.
- Added a Phase 0 WPF pet window with local log monitoring.
- Added atomic persistent checkpoints, file fingerprints, and restart-safe usage.
- Added robust malformed/oversized JSONL handling and single-instance protection.
- Added 98 unit and integration tests plus a metadata diagnostics command.
- Added the MIT DeepSeek character presentation, Claude-themed variants,
  click-to-open speech bubbles, and local tone/preference settings.
- Added persisted active sessions, parser contexts, stat-only reconciliation,
  retry backoff, and throttled checkpoint writes.
- Added editable persona-card status lines and optional community-skin toggle.
- Added declarative image-skin loading, corrupt-image fallback, stable byte-offset
  fallback deduplication, continuous-write timing coverage, and file replacement
  coverage.
- Disabled optional community skins by default and excluded them from Release
  output unless explicitly enabled.
- Added independent usage reconciliation, historical diagnostics replay,
  checkpoint generations, fingerprint-scoped fallback keys, and a strict
  continuous-write debounce test.
- Persisted file fingerprints across restart, widened the fingerprint window to
  64 KiB, and added replacement tests for stopped applications and large first
  lines.
- Added duplicate, conflicting-usage, and keyless-row audits to the independent
  usage verifier.
- Preserved checkpoint metadata for unvisited files, exposed successful
  checkpoint-write counts, and added Codex increment-versus-cumulative audits.
- Added day-bounded cumulative reconciliation, idle no-write coverage, deleted
  file pruning, and deleted/recreated cursor coverage.
- Added all-day Codex cumulative auditing and a parser test proving
  `event_msg.token_count` is not double-counted.
- Added DPI-aware community skin decode widths and known default-DPI limitation
  documentation.
- Added decode-cache eviction when the same skin path is decoded at a new width.
- Added dynamic pet/bubble window sizing, screen-bound clamping, live settings
  size preview, a five-second bubble timeout, and a redesigned speech bubble.
- Added cache-aware estimated cost for today and the latest model response.
- Fixed drag flicker/jumping, tightened bubble spacing, kept the pet above the
  taskbar, added Claude desktop presence detection, and redesigned Settings.
- Added manual agent selection plus the upstream-style double-tail bubble
  layout and compact text sizing.
- Reworked the settings experience and pet context menu with a unified deep-sea
  visual system, live preview cards, accessible controls, and progressive
  thought-bubble tails.
