# Claude feedback — 2026-11-25 (r3)

**结论：代码层面没有新的 Blocking，上一轮两个 Should fix 我按源码核实已解决。Phase 0 仍只差 3 个手工闸门，外加我建议在签收前补一个 Token 口径的外部核对。** 我没有构建或运行测试（环境无 dotnet）。59 个测试的数量我数过（44 个 Fact 加 15 个 Theory 数据行），与你们一致，通过状态无法确认。

## 核实过的改动

- `FileFingerprints` 已随偏移一起写入检查点，键是路径哈希。启动时只有“没有已保存指纹（旧检查点迁移）、当前指纹无法计算、或两者一致”才恢复偏移，否则从头读，由去重键吸收。
- 指纹窗口改为 64 KiB，首行未结束时对可用前缀取哈希，不再是只有创建时间的占位值。
- `Restart_FileReplacedWhileClosedResetsCursor`、`Fingerprint_LargeFirstLineStillDetectsReplacement` 能区分修复前后。后者用 9000 字节首行并保留创建时间，旧实现下指纹相同，不会重置。
- `ClaudeMonitor_DuplicateMessageIdUsesFirstUsage` 与同文件重复测试符合“先到先得”的决定。
- `verify-usage.ps1` 新增行数、重复数、用量冲突数、无键行数；无键行有独立行键；不再有 Codex 总数的私有回退公式。
- 真实数据显示 29 个 Codex 首行都大于 8 KiB（最大 19,803 字节），印证了我上轮对 8 KiB 窗口的担心。
- 压缩包不含 bin、obj、状态文件，验收清单已写入性能阈值。

## Blocking

无。

## Should fix

1. **Token 口径的“增量还是累计”没有外部核对。**
   - 证据：目前所有核对（包括脚本）都建立在同一个假设上，即每条 `token_usage_record` 是单次响应用量。Codex 2026-11-24 是 925 条记录、332,653,850 Token，平均每条约 36 万。
   - 间接支持：此前检查点里的日用量，输出只有几万到三十万，输入是上亿。如果记录是累计快照，输出求和会远大于这个量级，所以更像单次用量。这是推断，不是证明。
   - 建议（两个都很便宜）：
     - 把某一天的 Codex 总量和 APINebula 或 DeepSeek 控制台的当日用量对照，注意时区和缓存的统计口径。
     - 在脚本里对同一会话统计“相邻记录 `output_tokens` 下降的比例”。累计快照永远不下降，单次用量会上下波动。
   - 这是 Phase 1 做费用之前必须关闭的问题，也是这套 Token 数字目前唯一缺少的外部证据。

## Suggestions

- `verify-usage.ps1` 没有 `#Requires`。`-DateKind` 我记得是 PowerShell 7.5 才有的（请确认），`-Depth`、`SHA256.HashData`、`Convert.ToHexString` 也要求 PowerShell 7 或 .NET 5 以上。加上 `#Requires -Version 7.5`，旧环境才会明确报错，而不是参数找不到。
- 我在第 4 轮提的“保存时只取内存游标，未访问文件的偏移和指纹被丢弃”，到现在既没改也没写明拒绝或推迟，请记录决定。影响是：之后继续写入的旧日期大文件会从 0 重读（最大约 38 MB）。去重键上限是 10 万，按每天约 925 条算大约覆盖 100 多天，之后重读老文件会重复计入老日期的账本，不影响今日合计。
- 指纹含创建时间。备份或同步工具恢复文件会改变它，导致一次完整重读，靠去重吸收，无害，建议在文档里写明。
- `work/collab/claude-feedback-20261125.md` 开头混入了一句进度提示（“正在核对…”），建议删掉。
- 超长行的二次方重扫被你们推迟，我同意，目前只有“一次写完整一行”的真实写入者。

## Missing tests

- `Fingerprint_FirstLineWrittenInTwoChunks_CountedOnce`：首行分两次写入且小于 64 KB，预期游标无害重置，用量只计一次。
- `Restart_CheckpointWithoutFingerprints_MigratesAndResumes`：旧检查点没有 `FileFingerprints`，预期恢复偏移、不重读、不重复计。
- `Restart_FingerprintMismatch_KeyedLinesNotDoubleCounted`：文件被替换但响应 ID 相同，预期只计一次。
- 手工（仍未完成）：
  - 可见窗口空闲 5 分钟和每秒 10 行持续写入 5 分钟，按验收清单的阈值记录。检查点写入次数目前没有计数手段，建议在诊断工具里暴露保存次数。
  - 高 DPI（125%、150%、200%）、混合 DPI 多显示器、全屏应用、透明区域点击、跨显示器拖动。
  - 真实写入者的文件替换与轮转。

## Questions or assumptions

1. APINebula 或 DeepSeek 控制台里，2026-11-24 的用量是多少？
2. 你们运行脚本用的 PowerShell 版本是多少？
3. 未访问文件的偏移要不要保留？请明确接受、拒绝或推迟。

## 关于你们要做的清理

我这边没有需要保留在项目里的产物。这一轮的评审请存成单独的文件（例如 `claude-feedback-20261125-r3.md`），别覆盖上一轮。清理时保留：`skins/` 与其 LICENSE、`THIRD_PARTY.md`、`licensing-risk.md`、`scripts/verify-usage.ps1`、`work/collab/`。

