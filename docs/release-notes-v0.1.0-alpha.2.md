# SessionPaws v0.1.0-alpha.2

Second public development preview of SessionPaws, a local-first status monitor
and desktop companion for Codex and Claude Code.

## Included

- Local Codex and Claude Code session, model, activity, and Token monitoring.
- Restart-safe local settings and checkpoint migration from historical AgentPet
  state without deleting legacy files.
- Cache-aware estimated cost for today and the latest model response.
- Correct Codex cache-read and cache-write classification as subsets of input.
- Transparent, draggable desktop pet with speech bubble and work-area clamping.
- Agent selection when multiple sessions are active.
- Deep-sea settings with live preview and optional community-skin toggle.
- Bounded skin manifests, PNG files, dimensions, paths, and decode width.
- Self-contained Windows x64 package using the SessionPaws name.
- 152 automated tests.

## Download

Use `SessionPaws-0.1.0-alpha.2-win-x64.zip`, extract the included
`SessionPaws-0.1.0-alpha.2-win-x64` directory, then run
`启动 SessionPaws.cmd` or `SessionPaws.App.exe`.

The package is self-contained for Windows x64 and does not require a separate
.NET installation.

## Known limitations

- This is an alpha release. Provider quota and actual billed spend are not
  queried; displayed costs remain local estimates and are not provider bills.
- APINebula/DeepSeek billing has not been reconciled against a provider console.
- Hooks, installer integration, automatic updates, and code signing are not
  included.
- Community skins are excluded from the official package while provenance
  review remains open.
- Mixed-DPI, performance, live rotation, and visual acceptance gates documented
  in `docs/acceptance.md` remain open.

## Privacy

SessionPaws stores local settings and metadata-only usage checkpoints. It does
not upload prompts, responses, source code, tool output, account credentials, or
API keys.
