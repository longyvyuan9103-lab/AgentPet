# Worktree lease protocol

The atomic lease is stored under Git's common directory so all linked worktrees
see the same lock state. Do not edit the lock JSON manually.

Acquire before the first edit:

```powershell
pwsh scripts/worktree-lease.ps1 -Action Acquire `
  -TaskId <task-id> -Owner <owner> -Scope <scope> `
  -AllowedPath "<path-or-wildcard>,<path-or-wildcard>"
```

Inspect the current owner:

```powershell
pwsh scripts/worktree-lease.ps1 -Action Status
```

Release after verification:

```powershell
pwsh scripts/worktree-lease.ps1 -Action Release `
  -TaskId <task-id> -Owner <owner>
```

Release fails when changed paths fall outside the recorded allowlist. An
expired lease is never removed automatically. Review the Git state and supply
both `-RecoveryReason` and `-PreviousOwnerConfirmedStopped` with
`-ForceExpired -Action Acquire` only when takeover is justified.

The same Task ID and Owner may continue after expiry using `-ForceExpired` and
`-RecoveryReason` without claiming that a different owner stopped. The prior
lease is still archived.

Before the expiry during a long task:

```powershell
pwsh scripts/worktree-lease.ps1 -Action Renew `
  -TaskId <task-id> -Owner <owner>
```

Acquire records pre-existing dirty paths and content hashes. Release validates
changes since the base commit, both sides of renames, committed changes, and
only ignores baseline files that remain unchanged. Release never accepts a new
`-AllowedPath` override.

If an approved scope expands before work starts on the added paths, the current
owner records an audited amendment:

```powershell
pwsh scripts/worktree-lease.ps1 -Action Amend `
  -TaskId <task-id> -Owner <owner> `
  -AllowedPath <additional-path> -AmendReason <reason>
```

Record task progress and verification in the task recovery record, not in this
protocol document.
