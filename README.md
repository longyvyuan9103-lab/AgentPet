# SessionPaws

SessionPaws is a local-first Windows desktop pet for AI coding agents. It follows
the active agent, model, and task state, then changes its character and status
without uploading prompts or code. The default character is an original vector
mascot. Optional community skins provide the transparent, draggable,
click-to-open-bubble presentation of the MIT-licensed DeepSeek Whale Pet.

## Identity and development disclosure

`SessionPaws` is the current source, executable, package, and local-state
identity. The GitHub repository, existing tags, and the published
`v0.1.0-alpha.1` Release still use `AgentPet` until the repository rename is
performed as a coordinated external operation.

On 2026-11-29, the project approved `SessionPaws` as its public identity: a
local-first status monitor and desktop companion for AI coding agents. Existing
tags and Releases remain historical references and are not moved.

This is a human-directed, AI-assisted project. Its code, tests, documentation,
and review materials are developed with substantial help from large language
models, including Codex, Claude, and DeepSeek. AI output may be incomplete or
incorrect and is not independent professional engineering, security, legal, or
financial advice. Automated tests reduce risk but do not guarantee fitness for
a particular purpose. The software is provided under the MIT License without
warranty.

## Current status

The implementation remains in Phase 0, but the public alpha does not mean every
Phase 0 acceptance gate is closed. The current vertical slice includes:

- Incremental Codex JSONL parsing.
- Incremental Claude Code JSONL parsing.
- Session and model tracking.
- Token usage deduplication and a local daily ledger.
- Atomic checkpoint persistence with hashed file keys.
- Model-based skin selection.
- A transparent WPF pet window and tray menu.
- File-system monitoring for local session logs.
- Single-instance protection and a metadata-only diagnostics tool.
- Atomic checkpoints, malformed-input isolation, semantic checkpoint recovery,
  and 117 automated tests.
- Transparent DeepSeek-style character presentation with click-to-open bubble,
  draggable behavior, state expressions, and local speech preferences.
- A deep-sea dashboard settings window and branded pet menu with live preview,
  capsule toggles, grouped cards, and a progressively smaller thought-bubble tail.

Provider balance queries, confirmed task hooks, user-installed skin imports,
installers, and release branding are not implemented yet. The current optional
skin loader reads bundled development directories rather than ZIP packages.
See `docs/acceptance.md` for the remaining manual and environment gates.

## Project continuity

Contributors and coding agents should start with:

- [AGENTS.md](AGENTS.md) for the tool-discovery entry point.
- [docs/ai/agent-guidance.md](docs/ai/agent-guidance.md) for the canonical full
  agent contract; root tool files are thin discovery entry points.
- [docs/project-state.md](docs/project-state.md) for the current milestone,
  verified capabilities, known limitations, and next priorities.
- [docs/privacy-allowlist.md](docs/privacy-allowlist.md) for the only log
  metadata fields allowed across parser and persistence boundaries.
- [docs/ai/agent-guidance-review.md](docs/ai/agent-guidance-review.md) for the
  self-contained prompt and review packet used by independent reviewers.
- [docs/dev_notes/README.md](docs/dev_notes/README.md) for development notes,
  packaging guidance, and tool-specific root-file constraints.

## Preview

| Speech bubble | Settings |
| --- | --- |
| ![SessionPaws speech bubble](docs/images/bubble-preview.png) | ![SessionPaws settings](docs/images/settings-preview.png) |

![SessionPaws context menu](docs/images/pet-menu-preview.png)

## Privacy

SessionPaws reads only the metadata needed to determine:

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
dotnet restore SessionPaws.sln --configfile NuGet.Config
dotnet build SessionPaws.sln --no-restore
dotnet test SessionPaws.sln --no-build --no-restore
```

On Windows, `start-sessionpaws.cmd` builds the app when needed and launches the
development preview from the current interactive desktop.

To build the self-contained Windows x64 development package:

```powershell
pwsh scripts/package.ps1
```

The script produces a self-contained `win-x64` single-file application and
enables single-file compression. Community skins are excluded unless explicitly
requested with `-IncludeCommunitySkins`.

The generated ZIP is written under `artifacts/package/` and does not require a
separate .NET runtime on the target computer.

WPF trimming is intentionally disabled because .NET 8 WPF is not a
trimming-safe workload. See
[docs/dev_notes/packaging.md](docs/dev_notes/packaging.md) for Visual Studio and
command-line instructions and lower-risk size options.

## Release preflight

PowerShell 7 is required.

Run the release gate from a clean checkout after the candidate commit is already
on `origin/main`:

```powershell
pwsh scripts/release-check.ps1 -Release `
  -CandidateSha <full-sha> -VersionTag v0.2.0-alpha.1
```

`-Release` rejects `-SkipRemote`, `-SkipBuild`, `-SkipTests`, and
`-AllowDirty`, requires the full candidate SHA, rejects repository/remotes/
solution overrides, then prints `LOCAL STRICT PASS <full-sha>` when the local
gate is successful. The tag version must match `SessionPaws.App.csproj`, and the
active .NET SDK must match `global.json` and CI.

`LOCAL STRICT PASS` is not complete release approval. Remote CI, package
provenance, clean-folder execution, evidence validation, upload integrity, and
downloaded-asset hashes remain separate release gates.

The script exits non-zero unless all of these checks pass:

- The working tree is clean and the current branch is `main`.
- Local `HEAD` matches `origin/main`; configured Git identity and the `HEAD`
  commit's author/committer metadata use GitHub noreply addresses.
- Every `.csproj` named by `SessionPaws.sln` exists and is tracked by Git.
- `bin`, `obj`, `artifacts`, and log output are ignored and not tracked.
- Restore, build, and tests succeed.
- An existing version tag targets `HEAD`; if the tag does not exist yet, `HEAD`
  is the prospective target.
- HEAD and the workspace remain unchanged after verification.

The preflight only reads the remote state. It does not fetch, commit, push,
create or move tags, or create a release. Use `-SkipRemote`, `-SkipBuild`,
`-SkipTests`, or `-AllowDirty` only for local diagnostics; these switches weaken
the release gate and must not be used to approve a public release. The identity
check does not inspect or rewrite author metadata in older commits.

The regression coverage uses an ignored temporary fixture directory and removes
it after each run:

```powershell
pwsh tests/release-check.Tests.ps1
pwsh tests/worktree-lease.Tests.ps1
pwsh tests/guidance-check.Tests.ps1
```

The remaining release evidence, including package size, SHA-256, CI run ID, and
manual verification, is recorded from
`work/collab/release-evidence-template.md`. Agent worktree ownership uses
`scripts/worktree-lease.ps1`; see `work/collab/worktree-lease.md`.

## Development preview

The first public build is an alpha. Download the ZIP from GitHub Releases,
extract it to a local folder, and run the launcher included in that release.
The published `v0.1.0-alpha.1` archive still uses the historical `AgentPet`
file names; packages produced from this source use `SessionPaws` names.
The current source version is `0.1.0-alpha.2`; it remains unpublished until
the corresponding GitHub Release and asset verification are completed.

The app stores local settings and checkpoints under
`%LOCALAPPDATA%\SessionPaws`. A first SessionPaws startup copies an existing
`%LOCALAPPDATA%\AgentPet` settings or checkpoint file when the corresponding
SessionPaws file does not yet exist. The legacy file is retained, and an
existing or corrupt SessionPaws file always takes precedence.

The default session locations are:

```text
%USERPROFILE%\.codex\sessions
%USERPROFILE%\.claude\projects
```

`CODEX_HOME` and `CLAUDE_CONFIG_DIR` are respected when set.

## Independent usage verification

`scripts/verify-usage.ps1` reads local metadata independently of the SessionPaws
parsers and applies provider-specific deduplication before summing a selected
day. It never writes prompt or response content.

```powershell
pwsh scripts/verify-usage.ps1 -Date 2026-11-24 -Agent All
pwsh scripts/verify-codex-all-days.ps1
```

The diagnostics tool can include historical files for a one-off reconciliation:

```powershell
dotnet run --project src/SessionPaws.Diagnostics -- `
  "$HOME/.codex/sessions" "$env:CLAUDE_CONFIG_DIR/projects" `
  "$env:TEMP/sessionpaws-diagnostics.json" --include-history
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
%LOCALAPPDATA%\SessionPaws\settings.json
```

The previous `%LOCALAPPDATA%\AgentPet\settings.json` is read as a fallback when
the new file does not exist.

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
