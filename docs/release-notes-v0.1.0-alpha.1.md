# AgentPet v0.1.0-alpha.1

First public development preview of AgentPet, a local-first Windows desktop pet
for Codex and Claude Code.

> Historical release snapshot. This file records the original published alpha
> and is not the current acceptance or packaging policy. Current limitations,
> community-skin provenance status, test counts, and release gates are tracked
> in `docs/project-state.md` and `docs/acceptance.md`.

## Included

- Local Codex and Claude Code session/model/activity monitoring.
- Restart-safe Token ledger with deduplication and atomic checkpoints.
- Estimated cost for today and the latest model response.
- DeepSeek and Claude community skin variants.
- Transparent, draggable desktop pet with screen-edge clamping.
- Upstream-inspired speech bubble with a progressive three-bubble tail.
- Agent selection when multiple sessions are active.
- Deep-sea dashboard settings page with live preview.
- Branded context menu with state-aware bubble controls.
- 98 automated tests.

## Download

Use `AgentPet-0.1.0-alpha.1-win-x64.zip`, extract it to a local folder, then run
`启动 AgentPet.cmd` or `AgentPet.App.exe`.

The package is self-contained for Windows x64 and does not require a separate
.NET installation.

## Known limitations

- This is an alpha release. Provider quota and actual billed spend are not
  queried yet; displayed costs are local estimates.
- APINebula or other gateway billing data is not reconciled automatically.
- Hooks, installer integration, and automatic updates are not included.
- Optional character artwork remains subject to the provenance notes in
  `THIRD_PARTY.md` and `docs/licensing-risk.md`.

## Privacy

AgentPet stores local settings and metadata-only usage checkpoints. It does not
upload prompts, responses, source code, tool output, account credentials, or API
keys.
