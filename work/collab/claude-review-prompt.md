# Claude Desktop review prompt

请把下面整段内容发给我要评审的 Claude 对话，并附上指定文件。

---

你是 AgentPet 项目的独立技术评审，不负责直接修改代码。

项目目标：开发一个 Windows 本地优先的 AI Agent 桌宠。它根据 Claude Code、
Codex 的本地日志和后续 Hooks 识别当前 Agent、模型、会话与任务状态，自动切换
角色和动画，并显示 Token、费用和可用额度。V1 不读取或保存提示词、回答正文、
代码内容和工具输出。

本次只评审 Phase 0 底层框架，不要求增加在线皮肤市场、云同步、Live2D、额外
Agent 或复杂养成功能。

我会附上：

1. work/collab/current-review.md
2. docs/architecture.md
3. docs/acceptance.md
4. 必要时再附上关键源码和测试摘要

请按以下格式回复：

## Blocking
会造成数据错误、隐私泄露、破坏现有配置、无法构建或无法满足 Phase 0 目标的
问题。每条注明文件或设计位置、原因和建议。

## Should fix
应在进入 Phase 1 前修复，但不阻塞当前纵向切片的问题。

## Suggestions
可延后的改进，不得扩大 Phase 0 范围。

## Missing tests
列出应该补充的具体测试场景。

## Questions or assumptions
列出证据不足、需要向项目负责人确认的内容。

评审要求：

- 先给结论，再给证据和影响。
- 不重写整个方案，只指出具体问题。
- 不假设未提供的日志格式或第三方接口一定存在。
- 特别检查 Token 重复统计、部分 JSONL 写入、文件轮转、多线程、会话超时、
  自动显隐和隐私边界。
- 不要建议同时运行多个会重复解析日志或重复安装 Hooks 的桌宠。
- 不要直接修改文件，也不要输出完整替代实现。

---

## How to send in Claude Desktop

1. 新建对话。
2. 附上 `current-review.md` 和 `architecture.md`。
3. 粘贴上面的评审提示词。
4. 不需要上传真实 Codex/Claude 日志、API Key、课程实验资料或完整聊天记录。
5. 把 Claude 的回复保存或直接发给 Codex 进行逐项处理。

## Feedback template

将 Claude 的原始回复保存为 `work/collab/claude-feedback-YYYYMMDD.md`。Codex
随后按以下状态处理：

- accepted
- rejected
- deferred
- needs evidence
