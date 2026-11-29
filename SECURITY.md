# Security policy

## Supported versions

SessionPaws is pre-release software. Security fixes are applied to the latest
development version.

## Reporting

Do not disclose credentials or private logs in a public issue. Report security
problems privately to the repository maintainers once a public repository is
available.

## Security boundaries

- Agent logs are untrusted input.
- Skin packages must never execute code.
- Provider credentials must use Windows Credential Manager or DPAPI.
- Network access is limited to explicitly configured provider endpoints.
- Prompt and source content must not be persisted.
