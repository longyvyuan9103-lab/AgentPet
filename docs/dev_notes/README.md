# Developer notes

This directory stores human-facing development notes that are not discovered
automatically by coding tools.

- `packaging.md`: Visual Studio and command-line single-file publish steps.
- `dotnet-wpf.gitignore.txt`: concise C#/WPF ignore template.
- `README-template.md`: short project README template.

Do not move these files from the repository root:

- `AGENTS.md`: Codex and compatible agents discover repository instructions here.
- `.cursor/`: Cursor finds project rules at this fixed relative path.
- `CLAUDE.md`: Claude Code discovers project instructions from this file.

`CLAUDE_HANDOFF.md` was merged into the canonical guidance and removed because
its content duplicated `CLAUDE.md` and the project state. Moving `AGENTS.md`,
`.cursor`, or `CLAUDE.md` normally disables those instructions rather than
merely organizing them.
