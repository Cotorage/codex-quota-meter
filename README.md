# Codex Quota Meter · Codex 额度条

[下载 Windows x64 版](https://github.com/Cotorage/codex-quota-meter/releases/latest) · [English](docs/README.en.md) · [报告问题](https://github.com/Cotorage/codex-quota-meter/issues)

把 Codex 的 **5 小时和每周剩余额度** 放到桌宠工具栏下方。拖动桌宠，额度条一起移动。隐藏桌宠，额度条也会收起。

![额度条的浅色和深色示例，从上到下依次为单项额度、双项额度和低额度提醒](docs/preview.png)

图中为模拟数据。百分比表示剩余量。Codex 只返回一项额度时，程序只显示这一项。余量降到 20% 时显示橙色，降到 10% 时显示红色。

## 开始使用

需要 Windows x64、.NET Framework 4.8、支持桌宠的 Codex 桌面端，以及已登录的 Codex CLI。界面为简体中文。

1. 在 [Releases](https://github.com/Cotorage/codex-quota-meter/releases/latest) 下载文件名以 `win-x64.zip` 结尾的压缩包和 `SHA256SUMS.txt`。首版程序未签名，可在 PowerShell 中运行 `Get-FileHash .\CodexQuotaMeter-v0.1.0-win-x64.zip`，与公布的 SHA-256 核对。
2. 将压缩包完整解压到一个固定目录，打开 Codex 并显示桌宠。
3. 双击 `CodexQuotaMeter.exe`。将鼠标悬停在额度条上或单击它，查看更新时间和重置时间。

| 操作 | 效果 |
| --- | --- |
| 右键 → 刷新额度 | 立即查询。正常情况下每 5 分钟刷新，隐藏时暂停新查询 |
| 右键 → 主题 | 默认跟随 Codex，也可跟随 Windows、始终浅色或始终深色。选择自动保存 |
| 右键 → 退出额度条 | 单独退出。桌宠隐藏时可双击 `ExitMeter.cmd` |
| 双击 `EnableAutoStart.cmd` | 可选。下次启动桌面端时，Windows 会在约 2 秒后启动额度条 |
| 双击 `DisableAutoStart.cmd` | 移除自动启动任务。移动或删除目录前请先运行此命令 |

启动联动使用当前用户的普通权限计划任务 `CodexQuotaMeter - Follow Codex`。客户端留在托盘时，额度条继续跟随。桌面端主进程结束后，额度条也会退出，无需额外的常驻启动器。

## 兼容性与排查

- **打开后没有显示**　先启动桌面端，再运行额度条。当前识别 Windows 应用包 `OpenAI.Codex_2p2nqsd0c76g0` 下的 `ChatGPT.exe`。未找到对应进程时会直接退出。桌宠隐藏时会等待工具栏重新出现。桌面端更新可能改变这些标识或工具栏结构。
- **额度不可用或出现灰条和橙点**　检查 CLI 登录状态和网络，然后手动刷新。灰条表示上一次的读数已经过期或刷新失败。程序优先查找 `%LOCALAPPDATA%\OpenAI\Codex\bin` 子目录中最近更新的 `codex.exe`，其次查找 `PATH` 中的本地绝对路径。请确保这些目录可信。
- **自动启动没有生效**　该功能依赖 Windows 任务计划程序和 AppModel-Runtime/Admin 的事件 201。运行 `.\FollowCodex.ps1 -Mode Status` 查看状态。如果系统策略限制 PowerShell 脚本，仍可手动启动主程序。

## 数据与隐私

- 通过 Windows UI Automation 识别桌宠工具栏，读取光标位置与鼠标左键状态来跟随拖动。程序不截屏，不读取聊天正文，也不模拟输入。
- 通过本机 `codex app-server --stdio` 调用 `account/rateLimits/read`。CLI 负责登录和额度请求。额度条不直接读写登录凭证，不向项目作者发送用量或诊断信息。
- 跟随 Codex 时读取 `%CODEX_HOME%\config.toml`（默认 `%USERPROFILE%\.codex\config.toml`）中 `[desktop]` 的 `appearanceTheme`。程序自己的主题选择保存在 `%LOCALAPPDATA%\CodexQuotaMeter\theme.txt`。
- 默认关闭日志。右键可开启 30 分钟诊断，文件位于 `%LOCALAPPDATA%\CodexQuotaMeter\Logs`，含时间、进程号、屏幕坐标、显隐、刷新状态与资源占用。提交问题前请先检查并去除个人信息。

## 从源码构建

在 64 位 Windows 上使用 .NET Framework 4.8 自带的 C# 编译器，无需安装 NuGet 包。先退出同目录的额度条，再从仓库根目录运行：

```powershell
.\build.ps1
.\tests\BuildTests.ps1
```

第一条命令生成 `CodexQuotaMeter.exe`。第二条命令运行离线测试，覆盖额度解析、拖动跟随、浅深色渲染、主题切换和退出逻辑。测试使用模拟数据，无需登录。运行 `.\package.ps1` 可重新构建、测试并在 `dist` 生成便携包与校验文件。

## 许可证

Copyright © 2026 Cotorage. 本项目按 [GNU GPL 第 3 版](LICENSE)（`GPL-3.0-only`）发布，不提供担保。[v0.1.0 对应源码](https://github.com/Cotorage/codex-quota-meter/tree/v0.1.0)。

这是独立社区项目，与 OpenAI 无隶属关系。发行包不包含 Codex 客户端、CLI 或桌宠素材。
