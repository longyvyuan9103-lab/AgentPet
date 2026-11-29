# SessionPaws

先说清楚：这是一个**零代码基础的大学生**用 AI（DeepSeek + Claude）一边许愿、一边报错、一边修出来的 Windows 桌宠。

它不接管你的 Agent，也不会偷偷上传聊天记录。它只是安静地蹲在桌角，看看 Codex / Claude Code 有没有在干活，顺便把本地 Token 用量展示出来。

## 它现在能做什么

- 监测 Codex 和 Claude Code 的本地会话元数据。
- 展示当前 Agent、模型和任务状态。
- 统计今日 Token 与估算费用。
- 支持原创角色和可选社区皮肤。
- 本地优先，不上传提示词、回答或代码内容。

## 下载与运行

1. 从右侧 **Releases** 下载最新的 `SessionPaws-*-win-x64.zip`。
2. 解压到一个普通文件夹，不要直接在压缩包里双击。
3. 双击 `启动 SessionPaws.cmd` 或 `SessionPaws.App.exe`。
4. Windows 如果弹出安全提示，请先确认文件来自本项目 Release。

发布包是 `win-x64` 自包含版本，不需要额外安装 .NET Runtime。

## 基本操作

- 单击角色：打开或收起气泡。
- 拖动角色：移动桌宠，窗口会限制在屏幕工作区内。
- 右键角色：打开快捷菜单。
- 托盘图标：显示、刷新、设置和退出。

## 数据与隐私

SessionPaws 只读取运行所需的本地元数据，不保存提示词、回答正文、源码、工具输出、API Key 或 Token 凭据。详细字段见 `docs/privacy-allowlist.md`。

设置和检查点默认写入：

```text
%LOCALAPPDATA%\SessionPaws
```

## 自己构建

```powershell
dotnet restore SessionPaws.sln --configfile NuGet.Config
dotnet build SessionPaws.sln --no-restore
dotnet test SessionPaws.sln --no-build --no-restore
pwsh scripts/package.ps1
```

## 感谢

感谢每一个愿意下载、试用、指出问题和提交 Bug 的人。

这个项目还很年轻，但它会继续长大。你可以不理解它，它也可以偶尔崩一下——当然，最好是先把 Issue 发过来，我们一起把它修好。
