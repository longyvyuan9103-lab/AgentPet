# GitHub repository metadata

This file records the intended public presentation. It does not change GitHub
settings by itself.

## Before the coordinated rename

Description:

```text
SessionPaws (repository: AgentPet) — Local-first status monitor and desktop
companion for Codex and Claude Code. 本地优先的 AI 编程代理状态监视桌宠。
```

Topics:

```text
ai-agents
claude-code
codex
desktop-pet
dotnet
local-first
privacy
token-usage
windows
wpf
```

Homepage:

- Use the repository README while the project remains in alpha.
- Do not keep a permanent home-page link to one historical alpha tag.
- After a stable Release exists, point to `releases/latest`.

## After the coordinated rename

Description:

```text
SessionPaws — Local-first status monitor and desktop companion for Codex and
Claude Code. 本地优先的 AI 编程代理状态监视桌宠。
```

The repository, executable, settings directory, mutex/event names, package
names, documentation, and historical migration notes must change in one
reviewed implementation before the GitHub repository is renamed.

Keep historical tags and Releases unchanged. Use GitHub's repository rename
redirect rather than rewriting Git history.

The source-side identity migration is independent of the external repository
rename. Until the GitHub owner renames the repository, public links and the
existing alpha Release continue to use the `AgentPet` URL.
