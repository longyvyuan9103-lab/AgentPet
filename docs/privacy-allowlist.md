# Runtime metadata allowlist

Status: provisional for the current parser implementation. Adding a field
requires user approval and a privacy canary test.

This file defines the only log fields that may cross an adapter boundary or be
persisted. Prompt, response, tool-input, and tool-output values are never
allowlisted.

## Codex

| Source field | Use | Persisted |
| --- | --- | --- |
| root `type` | Select supported event class | No |
| root `timestamp` | Activity time | Aggregated timestamp metadata |
| `payload.id`, `payload.session_id` | Session identity | Yes |
| `payload.model_provider` | Provider display | Yes |
| `payload.turn_id` | Associate a model with Token usage | Bounded parser context |
| `payload.model` | Model display | Yes |
| `payload.response_id` | Response deduplication | Dedupe key only |
| `payload.usage.input_tokens` | Input count | Aggregated count |
| `payload.usage.cached_input_tokens` | Cache-read count | Aggregated count |
| `payload.usage.cache_write_input_tokens` | Cache-write count | Aggregated count |
| `payload.usage.output_tokens` | Output count | Aggregated count |
| `payload.usage.reasoning_output_tokens` | Reasoning count | Aggregated count |
| `payload.usage.total_tokens` | Provider total count | Aggregated count |

## Claude Code

| Source field | Use | Persisted |
| --- | --- | --- |
| root `type` | Select supported event class | No |
| root `timestamp` | Activity time | Aggregated timestamp metadata |
| root `sessionId`, `session_id` | Session identity | Yes |
| root `uuid` | Response deduplication fallback | Dedupe key only |
| `message.id` | Response deduplication | Dedupe key only |
| `message.model` | Model display | Yes |
| `message.usage.input_tokens` | Input count | Aggregated count |
| `message.usage.cache_creation_input_tokens` | Cache-write count | Aggregated count |
| `message.usage.cache_read_input_tokens` | Cache-read count | Aggregated count |
| `message.usage.output_tokens` | Output count | Aggregated count |
| `message.content[].type` | Classify a user event as a tool result | No |

`message.content[].type` may be inspected for classification only. No content
value, text field, tool input, tool result body, prompt, response, base URL,
credential, raw working directory, or raw file path is allowlisted.

Persisted log-file identity uses a hash of the absolute path. The absolute path
itself must not be written to checkpoints or reports.

## Input bounds

All source fields remain untrusted even when allowlisted. The runtime applies
the following non-persistent normalization rules before metadata enters domain
objects:

- Session IDs are bounded before hashing and persisted only as
  `sha256:` plus 64 hexadecimal characters.
- Turn IDs are limited to 256 characters.
- Model names are limited to 128 characters.
- Provider names are limited to 64 characters.
- Response deduplication components are limited to 256 characters before
  hashing.
- Control, bidi-format, line-separator, and paragraph-separator characters are
  removed from display labels.
- Parsed timestamps are clamped to `now - 400 days` through `now + 5 minutes`.
- Individual Token counters are clamped to the range 0 through
  1,000,000,000,000; cumulative arithmetic saturates instead of wrapping.
- Session, usage-aggregate, dedupe-key, parser-context, turn-model, and
  file-entry collections have hard retention limits.

Invalid or semantically damaged checkpoints are archived rather than restored.
These limits are implementation invariants, not additional allowlisted fields.
