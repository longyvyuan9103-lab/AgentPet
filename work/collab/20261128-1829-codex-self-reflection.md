# Codex self-reflection: assumptions and missed defaults

Date: 2026-11-29 Asia/Shanghai

Scope: The AgentPet release-preflight and agent-guidance work performed in this
task, including both independent review rounds.

## Confirmed own errors

1. **Release could expand its own allowlist.** I accepted a Release-time
   `-AllowedPath` value, allowing a caller to replace the acquisition scope with
   `*`. This was a real least-privilege defect, not a model hallucination about
   project content.
2. **Rename checks inspected only the destination.** I parsed rendered
   `old -> new` Git status output and discarded `old`. The safe implementation
   now compares both paths by disabling rename detection in a base-relative diff.
3. **No baseline for pre-existing work.** I assumed all dirty paths belonged to
   the current task. That would block release for user files that already existed
   when the lease was acquired. Acquisition now hashes baseline dirty paths.
4. **Status performed a write.** The initial Status path created the lease
   directory, violating read-only expectations. Directory creation now occurs
   only for state-changing operations.
5. **Default owner could misattribute work.** `Owner` defaulted to Codex. A
   Claude caller could accidentally acquire as Codex. Owner is now mandatory.
6. **Multi-path `-File` semantics were untested.** I assumed comma-separated
   paths would bind as separate values. They are now normalized explicitly and
   covered by a regression test.
7. **Remote query failure was treated as an absent tag.** I conflated a missing
   ref with a failed Git operation. The script now distinguishes Git exit code 2
   from transport, authentication, and remote errors.
8. **"STRICT PASS" overclaimed verification.** The original label could be read
   as complete release approval although CI, package, upload, and download were
   not checked. The output is now `LOCAL STRICT PASS` with an explicit boundary.
9. **PowerShell output indexing and NUL parsing were wrong.** I indexed a
   single-line command result as though it were an array and initially parsed
   NUL-delimited Git output through text rendering. Both caused observable false
   behavior and are now covered by tests.
10. **Review validity was unsatisfiable.** Requiring the reviewed SHA to equal
    HEAD failed after committing an uncommitted candidate. Reviews now record a
    base SHA plus packet hash and may record `Committed-as` later.
11. **Package identity had a circularity risk.** A package manifest cannot
    contain its own final ZIP hash. The package now records constituent hashes,
    while the outer ZIP hash is reported separately.
12. **Optional JSON fields were treated as present.** The active Status path
    assumed the `takeover` property had data whenever the property existed. With
    normal non-takeover leases its value is `null`, causing a runtime failure.
    Status now checks both property presence and a non-null value, and a normal
    active-lease regression test covers it.
13. **The lease scope lagged behind a legitimate scope expansion.** Second-round
    fixes touched lease scripts after acquiring a reflection-only scope. A
    Release-time override would have repeated the original defect. A reasoned,
    owner-only `Amend` action now records approved scope expansion without
    weakening Release.
14. **Expiry handling did not distinguish continuation from takeover.** A long
    same-task run expired, but recovery incorrectly required claiming that the
    previous owner had stopped. Same Task ID and Owner continuation now requires
    an explicit reason and archival while different-owner takeover still needs
    stop confirmation.

## Assumptions and defaults left unattended

1. I assumed an existing clean status was enough to detect task changes later;
   committed task changes could disappear from `git status`.
2. I did not initially test a successful strict release path or an active lease
   rejecting `-RequireReleasedLease`.
3. I assumed the sandbox could write the real repository's Git common directory.
   It could not without a narrow permission request.
4. I repeatedly selected Bash for Windows project commands before correcting to
   PowerShell.
5. I initially used `-AllowedPath *` in a test, normalizing an unsafe pattern that
   should have been rejected.
6. I allowed generated evidence in a potentially tracked location, creating a
   risk of dirtying the candidate after its SHA was verified.
7. I treated structural guidance checks as stronger than they were: they do not
   understand arbitrary semantic contradictions.
8. I used broad local paths in project-state documentation before adding a
   tracked-text privacy scan.
9. I initially said the source work was fully handled while release and remote
   verification remained open; later summaries were corrected to distinguish
   local, remote, and release status.

## Preventive decisions

- Evidence and assumption discipline is now part of `AGENTS.md`.
- Final verification must occur after the last edit and before lease release.
- Lease allowlists are immutable for Release, and owner/scope are explicit.
- Base-relative Git diffs, NUL-safe parsing, and both rename paths are required.
- Release output must state its scope and cannot imply CI/package/upload success.
- Review records identify the reviewed base and packet hash; commit linkage is
  added only after the reviewed change is committed.
- Task recovery records now include assumptions, evidence gaps, and lessons.
- Runtime metadata has a named allowlist instead of relying on an implicit
  interpretation of "Token metadata".
- Generated release evidence belongs under ignored `artifacts/`.

## Residual uncertainty

- No positive `LOCAL STRICT PASS` run is possible until the candidate is clean,
  committed, pushed, and associated with a new tag.
- GitHub CI and package/upload evidence are not yet automatically validated by a
  separate evidence checker.
- The privacy allowlist is provisional and requires user approval before fields
  are added.
