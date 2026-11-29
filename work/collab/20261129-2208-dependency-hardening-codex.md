# Task recovery: test dependency hardening

- Task ID: `sessionpaws-dependency-hardening-20261129`
- Owner: Codex
- Worktree: `<source-repo>`
- Branch: `codex/sessionpaws-closeout`
- Base commit SHA: `66c824b8c6fe0e34f01a4d0e7a6a62dcc095e189`
- Current HEAD SHA: `66c824b8c6fe0e34f01a4d0e7a6a62dcc095e189`
- Approved scope: Upgrade vulnerable test-only NuGet dependencies, verify the
  advisories are closed, and preserve the full test suite.
- Status: Local implementation and verification complete; no commit or push was
  created.
- Last updated: 2026-11-29 22:08 Asia/Shanghai

## Modified files

- `docs/project-state.md`
- `tests/SessionPaws.Adapters.Tests/SessionPaws.Adapters.Tests.csproj`
- `tests/SessionPaws.App.Tests/SessionPaws.App.Tests.csproj`
- `tests/SessionPaws.Core.Tests/SessionPaws.Core.Tests.csproj`
- `tests/SessionPaws.Skins.Tests/SessionPaws.Skins.Tests.csproj`

## Completed operations

- Located the advisory source: xunit 2.5.3 transitively selected
  `NETStandard.Library` 1.6.1, which introduced vulnerable
  `System.Net.Http` and `System.Text.RegularExpressions` 4.3.0.
- Updated all four test projects to the same versions:

| Package | Version | Source | Declared license |
| --- | --- | --- | --- |
| `Microsoft.NET.Test.Sdk` | `17.14.2` | nuget.org | MIT |
| `xunit` | `2.9.3` | nuget.org | Apache-2.0 |
| `xunit.runner.visualstudio` | `3.1.5` | nuget.org | Apache-2.0 |
| `coverlet.collector` | `6.0.4` | nuget.org | MIT |

- Confirmed package metadata from the downloaded `.nuspec` files.
- Restored, built, and ran the complete suite with the upgraded test graph.
- Re-ran the transitive NuGet vulnerability audit against nuget.org.

## Verification commands and actual results

- `pwsh scripts/build.ps1`: build succeeded with 0 warnings and 0 errors.
- C# tests: 144 passed, 0 failed, 0 skipped.
- `dotnet list SessionPaws.sln package --vulnerable --include-transitive`:
  no vulnerable packages reported for any of the 11 projects.
- `pwsh tests/release-check.Tests.ps1`: 27 assertions passed.
- `pwsh tests/worktree-lease.Tests.ps1`: 25 assertions passed.
- `pwsh tests/guidance-check.Tests.ps1`: 9 assertions passed.
- Portable .NET SDK: `8.0.428`, matching `global.json`.

## Known failures and unresolved risks

- No commit, push, remote CI run, package build, tag, or Release was created.
- Dependency versions are repeated in four test project files. A future
  repository-wide package-management refactor could centralize them, but that
  is outside this minimal remediation.

## Assumptions and evidence gaps

- The advisory database is current at the time of the read-only nuget.org query.
- The packages are test-only and do not enter the self-contained application
  publish output.

## Unverified or blocked behavior

- Remote Windows CI for the upgraded dependency graph remains pending because
  the local branch was not committed or pushed.

## Pending operations

- Review and commit the local changes if desired.
- Push and verify Windows CI for the resulting commit.

## External operations performed

- 2026-11-29 22:00-22:08 Asia/Shanghai: read-only nuget.org package and
  vulnerability queries. No package source or global NuGet configuration was
  modified.

## Lease file and baseline

- Lease file: stored under the repository's common Git directory by
  `scripts/worktree-lease.ps1`.
- Baseline dirty paths and hashes: recorded at acquisition, including the
  uncommitted SessionPaws identity migration from the preceding task.

## Lessons and preventive action

An old xunit line can keep an obsolete NETStandard.Library graph in an
.NET 8-only test project. Pull-request release checks should retain the
transitive vulnerability audit so transitive framework shims cannot silently
reintroduce known advisories.

## Lease recovery notes

A replacement agent must inspect the actual Git state before resuming. This
record is recovery evidence, not authorization to commit, push, publish, or
change remote repository settings.
