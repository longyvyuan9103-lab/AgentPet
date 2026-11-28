# AgentPet project state

Last verified: 2026-11-29 Asia/Shanghai

This file is the compact recovery point for new tasks.

## Release

- Version: `v0.1.0-alpha.1`
- GitHub: https://github.com/longyvyuan9103-lab/AgentPet
- Release: https://github.com/longyvyuan9103-lab/AgentPet/releases/tag/v0.1.0-alpha.1
- Tag target: `c3732111d7622f1c1db518d03fb86db1ff7fd344`
- Release status: public pre-release
- Windows CI: green
- Automated tests: 98
- Release ZIP SHA-256:
  `dd37ddf667d4b94d090c5cd880d8d64dcf2a3ab2d44656acdc8041b8bed872ca`

## Verified working

- Incremental Codex and Claude Code JSONL parsing.
- Session, model, provider, and activity tracking.
- Restart-safe Token ledger, deduplication, checkpoints, and file fingerprints.
- Estimated today and latest-response costs with cache categories.
- Multi-agent display selection and Claude desktop presence detection.
- Transparent draggable WPF pet with screen/taskbar clamping.
- Five-second speech bubble, three progressively smaller thought dots, and
  deterministic text safe-area layout.
- Branded context menu clamped to the current screen work area.
- Deep-sea dashboard settings with live preview and capsule toggles.
- Self-contained Windows x64 release and installed application.

## Current local locations

- Source repository:
  `C:\Users\Lenovo\Documents\Codex\2026-11-24\https-github-com-mattpocock-skills-https\outputs\agentpet`
- Installed application:
  `C:\Users\Lenovo\Apps\AgentPet\AgentPet-0.1.0-alpha.1-win-x64`
- ZIP backup:
  `C:\Users\Lenovo\Desktop\桌宠项目迭代包\AgentPet-0.1.0-alpha.1-win-x64.zip`

The source path is temporary but currently contains the known build environment.
Move it only after installing a system .NET 8 SDK and updating GitHub Desktop.

## Product decisions

- Local-first, no content upload, no telemetry.
- Original vector character is the default.
- DeepSeek and Claude community skins are optional development assets.
- Displayed costs are estimates, never provider bills.
- No automatic Hook installation or destructive config merge.
- Bubble sits to the left of the pet, with three shrinking tail bubbles.
- Settings and context menu use the upstream-inspired deep-sea visual system.

## Known limitations

- APINebula/DeepSeek actual billing is not reconciled.
- Hooks, quota APIs, installer, updater, and code signing are not implemented.
- Community-skin provenance still requires release-risk review.
- Manual performance, mixed-DPI, live file rotation, and some GUI gates remain.
- GitHub Topics have not yet been saved successfully.
- Early Git history contains a placeholder author and a public Gmail address.
- The machine has .NET runtimes but no permanent .NET 8 SDK.

## Next priorities

1. Finish repo metadata and decide whether to clean early commit authors.
2. Add automated release preflight that compares solution projects to Git.
3. Complete Phase 1 Hooks with backup, idempotency, fast-fail, and rollback.
4. Reconcile one real usage day with APINebula/DeepSeek billing.
5. Complete performance and high-DPI/manual acceptance gates.
6. Add installer, updater, code signing, and release automation.

## New-task prompt

```text
You are the maintainer of AgentPet, a local-first Windows desktop pet for Codex
and Claude Code. Use the existing repository in the current working directory.

Read AGENTS.md, docs/project-state.md, docs/architecture.md, docs/prd.md,
docs/acceptance.md, and docs/licensing-risk.md before changing code.

Check git status, current branch, remote synchronization, and CI state. Follow
the privacy and release rules in AGENTS.md. Keep the task scoped to one feature,
fix root causes, add regression tests, and report verified and unverified work.

Task scope: <single concrete milestone>
```
