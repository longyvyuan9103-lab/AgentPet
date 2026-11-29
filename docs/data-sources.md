# Verified data sources

Verified on 2026-11-24, 2026-11-25, and 2026-11-28 against local metadata only.
Prompt, response, tool content, and source code were not retained.

## Codex

Current sessions contain top-level `token_usage_record` events with:

- `payload.session_id`
- `payload.turn_id`
- `payload.response_id`
- `payload.usage.input_tokens`
- `payload.usage.cached_input_tokens`
- `payload.usage.output_tokens`
- `payload.usage.reasoning_output_tokens`
- `payload.usage.total_tokens`

Observed sample arithmetic: `input_tokens + output_tokens = total_tokens`.
`cached_input_tokens` is a subset of input in the observed records and must not
be added again.

`turn_context.payload.model` provides the model. `session_meta.payload.model_provider`
is `custom` in the current configuration.

The observed producer was `codex-cli 0.171.0`. The exact component that emits
`token_usage_record` (Codex itself, a gateway, or a local patch) cannot be
identified from the payload alone. Re-run `scripts/verify-usage.ps1` after
upgrading Codex; investigate any non-zero record-versus-cumulative delta before
accepting the new version.

## Claude Code

Assistant records provide:

- `message.id`
- `message.model`
- `message.usage.input_tokens`
- `message.usage.cache_creation_input_tokens`
- `message.usage.cache_read_input_tokens`
- `message.usage.output_tokens`

Claude `input_tokens` does not include cache reads or cache writes. The adapter
therefore computes total usage as input + cache creation + cache read + output.

All eight sampled assistant records contained both `message.id` and `uuid`.
There were seven unique `message.id` values. One `message.id` appeared twice in
the same transcript file with different `uuid` values and identical usage, so
`message.id` is the stable dedupe key. The global `message.id` dedupe key
correctly treats those records as one response. The same sample contains three
`tool_result` rows.

The independent verifier and the application both reported 154,282 normalized
Claude Tokens for 2026-11-24 after deduplicating eight rows to seven responses:
input 16, cache creation 69,719, cache read 83,379, output 1,168.
`scripts/verify-usage.ps1` implements this check without calling the application
parsers. This is a sampled observation, not a contractual guarantee of future
Claude Code output.

The verifier reports one duplicate Claude row, zero duplicate-usage conflicts,
and zero keyless Claude rows in this sample. The duplicate policy is
first-occurrence-wins. For Codex, it reports 925 rows, zero keyless rows, and no
duplicates on the same local day.

The raw Claude UTC timestamps span 2026-11-23 and 2026-11-24. Converted to the
machine's Asia/Shanghai timezone, all sampled usage falls on 2026-11-24. The
available real sample therefore covers one local day; same-file and cross-file
duplicate behavior is additionally covered by synthetic tests.

### Codex usage semantics

`token_usage_record.payload.usage` is treated as one model-response increment,
not as a cumulative counter. The independent verifier now checks this against
the separate `event_msg.payload.info` source in Codex transcripts:

- 917 adjacent token-record output comparisons produced 466 decreases.
- 920 adjacent `total_token_usage.total_tokens` comparisons produced zero
  decreases, which is expected for the cumulative field.
- For 2026-11-24, `event_msg.last_token_usage` totals 333,911,610 while
  `token_usage_record` totals 332,653,850. There are 930 event rows but 925
  token records, so summing every `last_token_usage` value overcounts by
  1,257,760.
- Summing each file's day-bounded cumulative delta
  (`last total_token_usage` minus the value immediately before the first event
  of the day) produces exactly 332,653,850, with a delta of zero versus
  `token_usage_record`.

`token_usage_record` is therefore the authoritative source for daily increments.
`last_token_usage` is useful corroboration but cannot be summed over the extra
event rows. This does not replace the provider console. Before any Phase 1 cost
feature, one day's local total must still be compared with APINebula or DeepSeek
billing after aligning timezone and cache accounting.

## Displayed cost estimate

The bubble computes two cache-aware estimates:

- today's total cost from all per-model daily usage;
- the latest model response cost from the selected session's last usage.

Codex treats `cached_input_tokens` and `cache_write_input_tokens` as subsets of
total input, matching the Responses API `input_tokens_details` schema. Each
subset is removed from uncached input before its category price is applied, and
overlapping or oversized cache details are clamped to the reported input total.
Claude input excludes cache reads/writes, so those categories are billed
separately. Built-in rates are public reference defaults; they are labelled with
`≈` and are not claims about APINebula billing. Gateway-specific prices must be
supplied before costs are treated as authoritative.

`scripts/verify-codex-all-days.ps1` performs the same cumulative-delta check in
one pass over the complete local corpus. A final 2026-11-28 run covered 27 dates
from 2026-11-01 through 2026-11-28. Every date had a delta of zero. The current
date contained 136 records and 136 event snapshots, both totaling 39,023,552
Tokens.

Tool results appear inside `user` records as `tool_result` content. Only the
content type is inspected; content is never stored.

No `result` record was observed in the sampled transcripts, so `Done` cannot be
relied upon in log-only Phase 0.

## Provider identity

- `CODEX_HOME` is currently unset.
- `CLAUDE_CONFIG_DIR` is `D:\ClaudeCode\config`.
- Claude provider is stored as unknown rather than falsely asserting Anthropic
  when a custom gateway is in use.

## Displayed Token total

Phase 0 uses "今日计入 Token" as the provider-normalized total, including cache
reads and cache writes when the provider reports them:

- Codex uses the logged `total_tokens`.
- Claude uses input + cache creation + cache read + output.

This is a usage-total view, not a price-equivalent view. Cache Tokens are already
stored separately, so a later cost view must apply cache-aware prices and must
never reuse the displayed total as a flat-rate cost basis.
