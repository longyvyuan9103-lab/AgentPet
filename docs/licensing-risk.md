# Asset licensing release gate

The initial DeepSeek-style desktop presentation uses four PNG files from
`momo-OwO-qwq/DeepSeek-Whale-Pet`.

The upstream repository declares MIT and provides its copyright notice in each
optional skin directory's `LICENSE.txt`. The Claude-themed variants are
generated from those files by `tools/recolor-claude-skin.ps1` and preserve the
same pose, silhouette, expressions, and transparency.

Before publishing a stable public release:

1. Confirm that the upstream contributor intended the displayed character
   artwork to be covered by the repository's MIT license.
2. Check whether the artwork depends on third-party character or trademark
   rights not controlled by the repository owner.
The optional skin pack is already separated from the original default character
and is excluded from Release output by default. If provenance remains uncertain,
keep `IncludeCommunitySkins=false` in the official release without changing the
default application skin.

Until this check is closed, these assets are treated as development assets and
must not be presented as official Anthropic, DeepSeek, or OpenAI mascots.

The release evidence must list the packaged archive contents and confirm that
community-skin files are absent unless this provenance gate is explicitly
closed in `docs/project-state.md`.
