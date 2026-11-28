# AgentPet

AgentPet is a local-first Windows desktop pet for AI coding agents. It follows
the active agent, model, and task state, then changes its character and status
without uploading prompts or code. The default character is an original vector
mascot. Optional community skins provide the transparent, draggable,
click-to-open-bubble presentation of the MIT-licensed DeepSeek Whale Pet.

## Current status

This repository is in Phase 0. The current vertical slice includes:

- Incremental Codex JSONL parsing.
- Incremental Claude Code JSONL parsing.
- Session and model tracking.
- Token usage deduplication and a local daily ledger.
- Atomic checkpoint persistence with hashed file keys.
- Model-based skin selection.
- A transparent WPF pet window and tray menu.
- File-system monitoring for local session logs.
- Single-instance protection and a metadata-only diagnostics tool.
- Atomic checkpoints, malformed-input isolation, and 98 automated tests.
- Transparent DeepSeek-style character presentation with click-to-open bubble,
  draggable behavior, state expressions, and local speech preferences.
- A deep-sea dashboard settings window and branded pet menu with live preview,
  capsule toggles, grouped cards, and a progressively smaller thought-bubble tail.

Provider balance queries, confirmed task hooks, skin imports, installers, and
release branding are not implemented yet.

## Project continuity

Contributors and coding agents should start with:

- [AGENTS.md](AGENTS.md) for durable collaboration, privacy, and release rules.
- [docs/project-state.md](docs/project-state.md) for the current milestone,
  verified capabilities, known limitations, and next priorities.

## Preview

| Speech bubble | Settings |
| --- | --- |
| ![AgentPet speech bubble](docs/images/bubble-preview.png) | ![AgentPet settings](docs/images/settings-preview.png) |

![AgentPet context menu](docs/images/pet-menu-preview.png)

## Privacy

AgentPet reads only the metadata needed to determine:

- Agent and session identifiers.
- Model and provider names.
- Token counters.
- Activity timestamps.

It does not persist prompt text, assistant text, tool output, or source code.
Provider credentials are not part of Phase 0.

## Build

Requirements:

- Windows 10 or 11 x64.
- .NET 8 SDK.
- PowerShell 7.5 or newer for `scripts/verify-usage.ps1`.

```powershell
dotnet restore AgentPet.sln --configfile NuGet.Config
dotnet build AgentPet.sln --no-restore
dotnet test AgentPet.sln --no-build --no-restore
```

On Windows, `start-agentpet.cmd` builds the app when needed and launches the
development preview from the current interactive desktop.

To build the self-contained Windows x64 development package:

```powershell
pwsh scripts/package.ps1
```

The generated ZIP is written under `artifacts/package/` and does not require a
separate .NET runtime on the target computer.

## Development preview

The first public build is an alpha. Download the ZIP from GitHub Releases,
extract it to a local folder, and run `启动 AgentPet.cmd` or
`AgentPet.App.exe`. The app stores only its local settings under
`%LOCALAPPDATA%\AgentPet`.

The default session locations are:

```text
%USERPROFILE%\.codex\sessions
%USERPROFILE%\.claude\projects
```

`CODEX_HOME` and `CLAUDE_CONFIG_DIR` are respected when set.

## Independent usage verification

`scripts/verify-usage.ps1` reads local metadata independently of the AgentPet
parsers and applies provider-specific deduplication before summing a selected
day. It never writes prompt or response content.

```powershell
pwsh scripts/verify-usage.ps1 -Date 2026-11-24 -Agent All
pwsh scripts/verify-codex-all-days.ps1
```

The diagnostics tool can include historical files for a one-off reconciliation:

```powershell
dotnet run --project src/AgentPet.Diagnostics -- `
  "$HOME/.codex/sessions" "$env:CLAUDE_CONFIG_DIR/projects" `
  "$env:TEMP/agentpet-diagnostics.json" --include-history
```

## Interaction and preferences

- Click the character to open or close its speech bubble.
- The speech bubble closes automatically after five seconds.
- Drag the character to reposition it.
- The visible window is kept inside the current screen work area.
- The visible pet, rather than transparent bubble space, defines the draggable
  boundary.
- Right-click the character or use the tray menu to open Settings.
- Settings include character size, tone, nickname, custom suffix, and bubble
  content visibility.
- Character-size changes preview immediately and preserve the bottom-right
  anchor.
- The bubble shows today's Token total, estimated cost, and the last response's
  Token count and estimated cost.
- Opening the Claude desktop application switches the display to the Claude
  desktop presence without requiring Claude Code logs.
- Right-click → "切换形象" lets the user choose between active agents instead
  of always following the most recently active one.
- Users can also provide custom status lines for idle, thinking, working,
  waiting, done, error, and limit states.
- Optional community skins are disabled by default. Debug builds include them
  for local development; Release builds exclude them unless
  `IncludeCommunitySkins=true` is explicitly supplied.

Preferences are stored locally at:

```text
%LOCALAPPDATA%\AgentPet\settings.json
```

## Project principles

- Local data first.
- One process and one active pet window.
- Model identity is separate from the agent client.
- Skins are data, not executable plugins.
- Existing agent configuration must remain reversible.
- No telemetry by default.

## License

Source code is licensed under MIT. Character and community skin assets require
their own compatible license and must not be redistributed without permission.
The default vector mascot is covered by the project's MIT license. Optional
third-party skins live under `skins/Optional`.
See [THIRD_PARTY.md](THIRD_PARTY.md) for bundled asset attribution.
