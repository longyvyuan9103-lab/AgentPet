# Claude feedback — 2026-11-28 (r3)

**结论：代码层面没有 Blocking，也没有 Should fix。上一轮的建议项已全部落实，Phase 0 在代码上已无待办。** 剩下的都是需要你本人完成的手工验收和批准。我没有构建或运行测试（环境无 dotnet）。73 个测试的数量我数过（53 个 Fact 加 20 个 Theory 数据行），与你们一致，通过状态无法确认。

**核实过的内容：**

- 本轮 `src/` 只改了 `CommunitySkinImageLoader.cs` 一个文件。
- 淘汰逻辑的顺序正确：解码和 `Freeze` 成功之后，先移除同路径的其他宽度，再写入新条目。解码失败时不会误删已有缓存。`EndsWith("|路径")` 不会误匹配别的路径，因为 `|` 不是合法的 Windows 路径字符。不同活动对应的图片路径不同，彼此不受影响。
- `Loader_NewWidthEvictsOldWidthForSamePath` 能区分修复前后：没有淘汰的话，再次请求 320 会拿回同一个实例，断言 `NotSame(first, reloaded)` 会失败。
- 固定 320 的旧重载已删除，`src/` 里只剩 `MainWindow` 一处调用，测试都显式传入宽度。
- 压缩包共 154 个文件，没有 bin、obj、状态文件和旧压缩包。

## Blocking

无。

## Should fix

无。

## Suggestions

- 评审存档要保存原文。`claude-feedback-20261128-r2.md` 只有约 1300 字，是我上一轮回复的缩写，缺少豁免文字、详细核实项和手工测试清单，不符合 `claude-review-prompt.md` 里“保存原始回复”的约定。这一轮请另存为 `claude-feedback-20261128-r3.md`，并把 r2 补成原文。

## Missing tests

自动化部分没有缺口。

## Phase 0 签收所需的剩余事项

1. 可见窗口空闲 5 分钟，加每秒 10 行写入 5 分钟，记录 CPU、私有内存、检查点 `generation` 增量（差值除以 5），与验收清单阈值对照（空闲 CPU < 1%，活跃 < 5%，私有内存 < 150 MB 且增长 < 10%，写入 ≤ 12 次/分钟）。
2. 125%、150%、200% 缩放下的清晰度和点击区域。
3. 全屏应用，以及透明区域的点击穿透。
4. 脚本模拟写入者的截断、同路径换更长或更短的文件、删除后重建，并注明这是模拟。
5. 你批准混合 DPI 与跨屏拖动的豁免。我上一轮给的文字可以直接用，批准人和日期由你填写。
6. 全部完成后，把实测数值和日期写进 `acceptance.md`，再把 Phase 0 标记为已签收。

另外，APINebula 或 DeepSeek 控制台的 2026-11-24 用量（时区、总 Token、输入、缓存读、缓存写、输出，以及是否把缓存计入总量）是 Phase 1 费用功能的门禁，不阻塞 Phase 0。

## Questions or assumptions

1. 手工第 1 到 4 项，你打算什么时候做？做完把数值发给我，我可以帮你对照阈值。
2. 豁免是否批准？

清理可以进行，保留项和上一轮相同：`skins/` 与其 LICENSE、`THIRD_PARTY.md`、`licensing-risk.md`、`scripts/`、`work/collab/`。

