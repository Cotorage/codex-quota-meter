# Codex Quota Meter · Codex 额度条

[下载 Windows x64 版 v0.3.0](https://github.com/Cotorage/codex-quota-meter/releases/tag/v0.3.0) · [English](docs/README.en.md) · [报告问题](https://github.com/Cotorage/codex-quota-meter/issues)

> 本地试用版 v0.3.1-preview.1 每分钟刷新一次。已发布的 v0.3.0 每 5 分钟刷新一次。

在桌宠下方或 Windows 系统托盘查看 Codex 的 **5 小时和每周剩余额度**。不开桌宠也可以使用。

默认使用**智能模式**。桌宠在时，额度条跟随桌宠。隐藏桌宠后，任务栏会显示两组数字。单击任一数字即可查看余量和重置时间。

![托盘与详情面板的浅色和深色示例，蓝线表示 5 小时余量，青绿线表示每周余量](docs/tray.png)

![额度条的浅色和深色示例，从上到下依次为单项额度、双项额度和低额度提醒](docs/preview.png)

图中为模拟数据。百分比表示剩余量。Codex 只返回一项额度时，程序只显示这一项。余量降到 20% 时显示橙色，降到 10% 时显示红色。

## 开始使用

需要 Windows x64、.NET Framework 4.8、Codex 桌面端和已登录的 Codex CLI。

1. 在 [v0.3.0 发布页](https://github.com/Cotorage/codex-quota-meter/releases/tag/v0.3.0) 下载 `CodexQuotaMeter-v0.3.0-win-x64.zip` 和 `SHA256SUMS.txt`。程序未签名，可在 PowerShell 中运行 `Get-FileHash .\CodexQuotaMeter-v0.3.0-win-x64.zip`，与公布的 SHA-256 核对。
2. 将压缩包完整解压到一个固定目录，打开 Codex 桌面端。
3. 双击 `CodexQuotaMeter.exe`。悬停在额度条或托盘图标上可查看余量和重置时间。

**从旧版升级**时，先双击旧目录中的 `ExitMeter.cmd` 退出额度条，再将新版完整解压到原目录并重新启动。安装路径不变时，原有自动启动任务、显示模式、主题和语言设置都会保留。

## 界面语言

默认跟随 Windows 显示语言。中文系统显示简体中文，其他系统显示英文。右键单击额度条或任一托盘数字，打开 **语言 / Language**，可选 **跟随系统**、**简体中文** 或 **English**。切换立即生效，重启后保留。语言和主题可以分别设置。

## 显示模式

右键单击额度条或托盘图标，选择 **显示模式**。选择会自动保存。

- **智能模式**（默认）随桌宠移动。启动时没有桌宠或隐藏桌宠后，约一秒内切到系统托盘。桌宠再次出现时，图标收起，额度条回到工具栏下方。
- **托盘模式** 始终在系统托盘显示余量，停止追踪桌宠。
- **桌宠模式** 只显示桌宠下方的额度条。桌宠隐藏时不显示图标，也暂停新查询。

托盘数字表示剩余百分比。**蓝线**对应 5 小时，**青绿线**对应每周。只有一项时只显示一个数字。左键单击任一数字可查看余量和重置时间，再次单击或按 Esc 收起。数字颜色适配任务栏深浅色，详情面板沿用额度条主题。

Windows 可能分别排列这两个图标，或将其中一个收进任务栏右侧的 **∧**。可从折叠区拖回任务栏。找不到入口时，再次双击程序即可打开菜单，不会启动第二个实例。

| 操作 | 效果 |
| --- | --- |
| 右键 → 刷新额度 | 立即查询。正常情况下每分钟刷新一次，失败后等待一分钟再试。切换显示位置会沿用当前读数 |
| 右键 → 主题 | 默认跟随 Codex，也可跟随 Windows、始终浅色或始终深色。选择自动保存 |
| 右键 → 退出额度条 | 单独退出。桌宠隐藏时可双击 `ExitMeter.cmd` |
| 双击 `EnableAutoStart.cmd` | 可选。下次启动桌面端时，Windows 会在约 2 秒后启动额度条 |
| 双击 `DisableAutoStart.cmd` | 移除自动启动任务。移动或删除目录前请先运行此命令 |

启动联动使用当前用户的普通权限计划任务 `CodexQuotaMeter - Follow Codex`。客户端留在托盘时，额度条继续跟随。桌面端主进程结束后，额度条也会退出，无需额外的常驻启动器。

## 兼容性与排查

- **打开后没有显示**　先启动桌面端，再运行额度条。当前识别 Windows 应用包 `OpenAI.Codex_2p2nqsd0c76g0` 下的 `ChatGPT.exe`。未找到对应进程时会直接退出。桌面端更新可能改变这些标识或工具栏结构。
- **额度不可用或出现灰条和橙点**　检查 CLI 登录状态和网络，然后手动刷新。灰条表示上一次的读数已经过期或刷新失败。程序优先查找 `%LOCALAPPDATA%\OpenAI\Codex\bin` 子目录中最近更新的 `codex.exe`，其次查找 `PATH` 中的本地绝对路径。请确保这些目录可信。
- **自动启动没有生效**　该功能依赖 Windows 任务计划程序和 AppModel-Runtime/Admin 的事件 201。运行 `.\FollowCodex.ps1 -Mode Status` 查看状态。如果系统策略限制 PowerShell 脚本，仍可手动启动主程序。

## 数据与隐私

- 通过 Windows UI Automation 识别桌宠工具栏，读取光标位置与鼠标左键状态来跟随拖动。程序不截屏，不读取聊天正文，也不模拟输入。
- 通过本机 `codex app-server --stdio` 调用 `account/rateLimits/read`。CLI 负责登录和额度请求。额度条不直接读写登录凭证，不向项目作者发送用量或诊断信息。
- 主题跟随 Codex 时读取 `%CODEX_HOME%\config.toml`（默认 `%USERPROFILE%\.codex\config.toml`）中 `[desktop]` 的 `appearanceTheme`。主题、显示模式和语言分别保存在 `%LOCALAPPDATA%\CodexQuotaMeter` 目录中的 `theme.txt`、`display.txt` 和 `language.txt`。
- 默认关闭日志。右键可开启 30 分钟诊断，文件位于 `%LOCALAPPDATA%\CodexQuotaMeter\Logs`，含时间、进程号、屏幕坐标、显隐、刷新状态与资源占用。提交问题前请先检查并去除个人信息。

## 从源码构建

在 64 位 Windows 上使用 .NET Framework 4.8 自带的 C# 编译器，无需安装 NuGet 包。先退出同目录的额度条，再从仓库根目录运行：

```powershell
.\build.ps1
.\tests\BuildTests.ps1
```

第一条命令生成 `CodexQuotaMeter.exe`。第二条命令运行离线测试，覆盖额度解析、拖动跟随、渲染、显示模式、主题和退出逻辑。运行 `.\tests\BuildTests.ps1 -TraySession` 可在 Windows 桌面上用模拟数据短暂显示托盘图标和测试额度条，验证两者切换。运行 `.\package.ps1` 可重新构建、测试并在 `dist` 生成便携包与校验文件。

## 许可证

Copyright © 2026 Cotorage. 本项目按 [GNU GPL 第 3 版](LICENSE)（`GPL-3.0-only`）发布，不提供担保。[v0.3.0 对应源码](https://github.com/Cotorage/codex-quota-meter/tree/v0.3.0)。

这是独立社区项目，与 OpenAI 无隶属关系。发行包不包含 Codex 客户端、CLI 或桌宠素材。
