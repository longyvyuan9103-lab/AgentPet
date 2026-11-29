Reviewed: `084005c1d5e3345e59787c68aeabda8ed2a835f7` packet-sha256:`b36fde394aadee3806bd97ffdcf53e8d02e68805366e4f684aaf1d67d73d42ef`

# Agent guidance three-way review

Reviewed HEAD: `084005c1d5e3345e59787c68aeabda8ed2a835f7`

Date: 2026-11-29 Asia/Shanghai

Inputs:

- Independent GPT review received from the user.
- Independent Claude review received from the user.
- Codex reconciliation against the working tree and automation.

## Accepted

- Distinguish instruction files from untrusted repository data.
- Add an atomic, expiring worktree lease with allowed-path enforcement.
- Add task modes and per-operation authorization.
- Add task-level recovery evidence.
- Separate runtime and development privacy controls and require runtime field
  allowlists plus privacy regression tests.
- Distinguish implemented, automated, manual, environment, and release status.
- Permit declared-package restore and ignored temporary output during read-only
  verification.
- Require strict release output tied to a full candidate SHA.
- Require package evidence, upload/download hash comparison, CI run evidence,
  licensing checks, and secret/PII scanning.
- Allow manual verification when automation is not practical, with explicit
  evidence and limitations.
- Fix release-check tag/version/SDK/HEAD checks and remote tag query ambiguity.
- Add mechanical guidance-consistency checks.

## Deferred pending product design

- Signed skin packages or a trusted skin marketplace.
- Automatic recovery of user configuration modified after an AgentPet write.
- Provider-balance credential handling and user consent flow.
- Whether historical non-noreply commit identities require history cleanup.

## Rejected or narrowed

- A Markdown-only lease was rejected in favor of an atomic filesystem lock.
- Automatic lease deletion was rejected; expired takeover requires explicit
  recovery.
- Requiring every behavior to have a traditional automated unit test was
  narrowed to automated coverage where practical and documented manual evidence
  otherwise.
- Rewriting the entire guidance set was rejected; the existing structure is
  retained and only enforceable gaps are added.
- Scanning all raw local logs for troubleshooting was rejected; agents remain
  restricted to synthetic fixtures and metadata-only diagnostics.

## Second-round delta review

GPT reported no blocker, three High findings, and one Medium finding. Claude
reported no blocker, one High, and multiple Medium/Low findings. Codex accepted
the overlapping lease defects and release-boundary ambiguity.

Accepted and implemented:

- Release uses only the allowlist captured by Acquire and rejects a Release-time
  allowlist override.
- Acquire records a content-hash baseline so unchanged user dirt does not block
  Release.
- Release compares changes since the base commit with rename detection disabled,
  which checks both sides of a rename and includes committed changes.
- Comma-separated allowed paths are normalized for PowerShell `-File` calls.
- Unsafe wildcard-only, absolute, and parent-traversal patterns are rejected.
- Acquire and Release require an explicit owner.
- Expired takeover requires a recovery reason and confirmation that the previous
  owner stopped; the prior lease and recovery details are archived.
- Renew, global mutex scope, richer Status output, and detached-HEAD support
  were added.
- `release-check -Release` requires a full candidate SHA, rejects scope
  overrides, resolves the SDK from the repository root, prints
  `LOCAL STRICT PASS`, and states that CI/package/upload are separate gates.
- Runtime metadata now has `docs/privacy-allowlist.md`.
- Guidance checks scan all tracked text files for private paths, check staged and
  committed whitespace, use fail-closed lease status, and test broken links,
  private paths, active leases, missing sections, and stale policy.

Deferred:

- A separate release-evidence validator that queries GitHub and recomputes
  uploaded hashes. The current boundary is explicit and evidence remains a
  manual gate until that validator is implemented.
- Lease pruning of abandoned worktrees.
- Semantic natural-language conflict detection beyond the deterministic adapter
  size and forbidden-policy checks.
- A separate CI/package/upload evidence validator.

## Codex self-review

The durable reflection in
`work/collab/20261128-1829-codex-self-reflection.md` classifies confirmed Codex
errors, implicit assumptions, and neglected defaults. It records the preventive
rule or test added for each finding.
