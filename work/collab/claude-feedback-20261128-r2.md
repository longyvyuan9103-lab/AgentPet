# Claude feedback — 2026-11-28 (r2)

**结论：代码层面没有 Blocking，也没有新的 Should fix。上一轮的两条 Should fix 已关闭，但其中一条我之前的表述有错，见下。Phase 0 只剩手工闸门和一条需要你批准的豁免。** 我没有构建或运行测试（环境无 dotnet）。72 个测试的数量我数过（52 个 Fact 加 20 个 Theory 数据行：Claude 4、Codex 4、主题解析 7、DPI 5），与你们一致，通过状态无法确认。27 个日期的 `Delta = 0` 以及当前日的 136/136（39,023,552）是你们的运行结果，我没有日志可复现。

**核实过的内容：**

- 本轮 `src/` 只改了 3 个文件：`MainWindow.xaml.cs`、`CommunitySkinImageLoader.cs` 和新增的 `PetDisplayMetrics.cs`，其余没有变化。
- 解码宽度计算是 `ceil(PetSize × max(DPI 缩放 X, Y))`，下限 1、上限 2048，缩放系数取 1 以上。`MainWindow.ApplyPetVisual` 用 `VisualTreeHelper.GetDpi(this)` 传入。缓存键现在是 `宽度|路径`。
- 设置窗口的大小滑块在保存时才读取（`SettingsWindow.xaml.cs:66`），没有逐刻度实时应用，所以缓存里不同宽度的数量很小。
- 验收清单已勾选“当前日复跑 `Delta = 0`”与“按 DPI 缩放解码宽度”，并新增了待你批准的豁免项。架构文档写明了系统级 DPI 行为和位置持久化推迟到 Phase 1。
- 评审存档命名已理顺：`claude-feedback-20261125-r5.md`、`codex-response-20261125-r6.md`、`claude-feedback-20261128-r1.md` 对应各自轮次。压缩包共 152 个文件，没有 bin、obj、状态文件和旧压缩包。

**更正我上一轮的说法：** 我写“1 个跨文件重复”，那是我没有核实就做的推断。按你们的说明，该重复出现在同一文件内（不同 `uuid`、用量相同），这正是我要求的 Claude Code 常见模式，数据源文档已据此修改。样本量仍很小（1 个重复，0 冲突，3 条 `tool_result`），但不消耗额度的情况下，这个证据对 Phase 0 足够。

## Blocking

无。

## Should fix

无。

## Suggestions

- 同一路径解码出新宽度后，旧宽度的位图仍留在 `_images` 里。目前影响很小，但 `PetSize` 或 DPI 变化多次的话会累积。解码新宽度时淘汰同路径的其他宽度即可。
- `TryResolve` 保留了一个固定 320 的旧重载，如果已经没有调用方，可以删除。
- DPI 的自动化测试只覆盖了公式，不覆盖清晰度。清晰度仍然必须靠 125%、150%、200% 下的目视检查。
- Claude 样本变大之前，不要把“同一 `message.id` 用量一致”当作永远成立。继续保留 `verify-usage.ps1` 作为 Claude Code 升级后的回归检查，并在你正常使用时顺带补样本。

## Missing tests

自动化部分没有新的缺口。若采纳淘汰建议，加 `Loader_NewWidthEvictsOldWidthForSamePath`。

手工（仍未完成）：

- 空闲 5 分钟，加每秒 10 行写入 5 分钟，记录 CPU、私有内存和检查点 `generation` 增量（差值除以 5），对照验收清单阈值。
- 125%、150%、200% 缩放下的清晰度和点击区域。
- 全屏应用，以及透明区域的点击穿透。
- 文件替换和轮转：真实的 Claude Code 和 Codex 本身不会轮转日志。可以用脚本模拟写入者（持续追加，同时做截断、同路径换更长或更短的新文件、删除后重建），再写一行说明这是模拟。

## Questions or assumptions

1. 控制台数据由你提供：2026-11-24 的时区、总 Token、输入、缓存读、缓存写、输出，以及控制台是否把缓存计入总量。不要发送密钥或带账号信息的截图。这是 Phase 1 费用功能的门禁。
2. 豁免需要你自己批准。我拟了一段可直接放进 `acceptance.md` 的文字，你同意再用：
   > 混合 DPI 多显示器与跨显示器拖动未验证。原因：测试主机仅有一块显示器（`\\.\DISPLAY1`）。已知风险：副屏可能使用位图缩放而显得模糊；跨屏拖动的位置和缩放行为未经测试。缓解：已在 README 的已知限制中说明，Phase 1 引入位置持久化时要求夹取到当前虚拟屏幕范围。批准人 / 日期：（你填写）。
3. 清理可以进行。这一轮的评审请另存为 `claude-feedback-20261128-r2.md`，继续保留 `skins/` 与其 LICENSE、`THIRD_PARTY.md`、`licensing-risk.md`、`scripts/`、`work/collab/`。

