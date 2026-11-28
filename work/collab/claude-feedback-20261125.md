# Claude feedback — 2026-11-25

**结论：代码层面没有新的 Blocking。上一轮的 Blocking 和 6 个 Should fix 我按源码逐项核实，均已解决。Phase 0 仍不能签收，只差你们自己列出的 3 个手工闸门。** 我没有构建或运行测试（环境无 dotnet）。56 个测试的数量我数过（41 个 Fact 加 15 个 Theory 数据行），与你们一致，通过状态无法确认。

**核实过的改动：**

- `DiscoveryStartDate` 与 `--include-history` 已实现，对账和启动发现都使用它。
- 兜底去重测试现在写入正确的 `fileOffsets`，并断言存储读到的偏移为空。第二次运行证明兜底键跨重启稳定，第三次同时清空偏移和键，确认会重读（它断言 240，作为对照）。
- 防抖测试写入 40 行（4 秒），旧的“每个事件重置”实现无法通过。
- 重试测试基于 `Start()`，解锁后不再写文件，靠 `retryDue` 恢复，依赖 5 秒的对账 tick，7 秒超时有余量。
- 兜底键带文件指纹，替换测试覆盖了“相同偏移的无键用量”。
- 检查点有单调 `Generation`，闸门内拒绝旧快照；并发刷新测试覆盖。
- 超长未换行行：游标停在行首，直到见到换行才整体跳过。
- `.gitignore` 有 `work/diagnostics-*/` 和 `work/*.json`，压缩包里没有诊断检查点、bin 或 obj。
- `_saveGate` 不再随 Dispose 释放，避免了关机时的竞争。

## Blocking

无。

## Should fix

1. **文件替换检测在应用重启后失效，且指纹在部分文件上很弱。**
   - 位置：`AgentLogMonitor.cs` 的 `CreateCursor`（`useSavedOffset: true`）、`MonitoringCheckpoint.cs`、`GetFileFingerprint`
   - 原因：
     - 指纹只存在内存游标里，检查点不保存。应用关闭期间同路径文件被替换，重启后只剩“偏移大于长度才重置”这一道检测。新文件一旦更长，就会从旧偏移的行中间续读，丢数据。现有替换测试都在同一进程生命周期内。
     - 指纹由创建时间加第一条完整行的哈希组成，但只读前 8192 字节。第一行超过 8 KB 时指纹退化为“创建时间 + incomplete-first-line”，没有内容成分。我不确定你们的 Codex `session_meta` 首行是否超过 8 KB（真实 Codex 的首行可能含较长的说明文本，未经验证）。
   - 建议：把指纹（可哈希）写入检查点，恢复时比对；首行哈希的读取窗口放宽到例如 64 KB，因为首行完成后不再变化。
2. **Claude 对账样本太小，核对脚本的假设与应用相同。**
   - 证据：Claude 样本是 5 个文件、8 条 assistant 记录、7 个唯一 `message.id`，只有 1 个跨文件重复，只覆盖一天。同一文件内拆成多行的情况没有被覆盖。
   - `verify-usage.ps1` 的代码独立，但取舍相同：同样“先到先得”、同样用 `message.id ?? uuid`。这能证明实现忠实，不能证明口径正确。它还静默跳过无 ID 的 Codex 行，应用却会通过兜底键计入。
   - 回退公式不一致：`total_tokens` 为 0 时脚本用输入加输出加推理（`:137-139`），推理 Token 在 OpenAI 口径里是输出的子集，会重复计入；应用没有这个回退。真实数据里总有 `total_tokens`，所以没有暴露。
   - 建议：脚本输出重复记录数、重复记录间用量是否不同、被跳过的无键行数，并对多天、含同文件重复的 Claude 样本再对账一次；对齐或删除回退公式。

## Suggestions

- 超长无换行行现在每次文件变化都从行首重扫。对一次写入完整的行没有影响。如果有流式小块写入的超长行，会呈二次方增长。可以在游标里记录“已扫描到的位置”，不改变已提交偏移。
- 第三次运行断言 240，是用来证明确实重读的对照，容易被误读为期望行为，建议命名或注释成“没有键时的对照”。
- `PropertyNameCaseInsensitive = true` 是合理的，但它会掩盖上一轮那种大小写写错的测试，测试里继续直接断言存储读到的值即可。
- 首次历史解析的 2.05 秒、81.6 MB，请同时记录解析的数据量（MB、文件数），否则无法外推。
- 手工性能闸门我建议这样定量（是我提的建议值，不是 PRD 里的）：
  - 可见窗口空闲 5 分钟平均 CPU < 1%。
  - 持续写入约 10 行/秒 5 分钟 CPU < 5%（单核）。
  - 私有内存 < 150 MB，且 5 分钟内增长 < 10%。
  - 检查点写入 ≤ 12 次/分钟。

## Missing tests

- `Restart_FileReplacedWhileClosed_ResetsCursor`：停止应用，同路径换成更长的新文件，再启动，预期从头读、不丢不重。
- `Fingerprint_LargeFirstLine_StillDetectsReplacement`：首行大于 8 KB。
- `Claude_SameMessageId_MultiLineWithinFile_CountedOnce`，以及重复记录用量不同时的策略（先到先得还是取最大值，需要先决定）。
- 对账脚本：重复统计、跳过的无键行数的输出断言（Pester 或手工）。
- 手工：三个未完成闸门，按上面的阈值记录数据：
  - 可见窗口下的空闲 5 分钟加持续写入 5 分钟。
  - 高 DPI（125%、150%、200%）、混合 DPI 多显示器、全屏、透明区域点击、跨显示器拖动。
  - 真实写入者的文件替换和轮转。

## Questions or assumptions

1. 2.05 秒的首次解析覆盖了多少日志（MB、文件数）？
2. 你们机器上 Codex `session_meta` 首行有多大（只需字节数）？
3. 在你们所有的 Claude 历史里，同一 `message.id` 的重复记录，用量是否有不一致？改进后的脚本可以直接回答。
4. 上面的性能阈值是否采用？

## 关于你们要做的清理

我这边没有需要保留在项目里的产物，评审内容全部在本对话里，你们按协议存成 `work/collab/claude-feedback-20261125.md` 即可。清理前请保留：`skins/`（含 LICENSE）、`THIRD_PARTY.md`、`licensing-risk.md`、`scripts/verify-usage.ps1`、`work/collab/`。你们的清理动作是否执行由你们决定。

