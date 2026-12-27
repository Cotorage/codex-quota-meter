# Codex Quota Meter

[简体中文](../README.md) · [Download v0.1.0](https://github.com/Cotorage/codex-quota-meter/releases/tag/v0.1.0)

See how much Codex quota you have left, right under your desktop pet. The meter follows the pet as you drag it, hides with it, and exits when the desktop app’s main process ends.

![Light and dark themes showing weekly quota, both limits, and low balances](preview.png)

## Get started

You’ll need 64-bit Windows, .NET Framework 4.8, the packaged Codex desktop app with pets, and a signed-in Codex CLI. The meter looks for the bundled `codex.exe` first, then checks `PATH`.

1. Download `CodexQuotaMeter-v0.1.0-win-x64.zip` and `SHA256SUMS.txt` from the release. Compare the result of `Get-FileHash .\CodexQuotaMeter-v0.1.0-win-x64.zip -Algorithm SHA256` with the published checksum.
2. Extract the ZIP. Open Codex and show your pet.
3. Run `CodexQuotaMeter.exe`. Hover over the meter or click it to see the last update and reset times.

The meter shows **remaining** percentages for the five-hour and weekly limits. If Codex reports only one limit, you’ll see one bar. Balances turn amber at 20% and red at 10%.

The right-click menu is in Chinese. Choose **刷新额度** to refresh or **退出额度条** to quit. Under **主题**, you can match Codex or Windows, or select a fixed light or dark theme. If the pet is hidden, run `ExitMeter.cmd` to quit.

For optional automatic startup, run `EnableAutoStart.cmd`. This creates a per-user Windows scheduled task triggered by desktop app launches. Run `DisableAutoStart.cmd` before moving or deleting the folder.

## Troubleshooting

- **No meter** — Launch the desktop app first. The meter exits if it can’t find the packaged host. A client update can also change the pet toolbar and break detection.
- **Gray bar with an orange dot** — The last reading is stale. Check your connection and CLI sign-in, then refresh.

## Privacy

The meter uses Windows UI Automation to locate the toolbar and samples cursor position and left-button state to follow drags. It doesn’t capture screenshots or read chat text.

While visible, it normally queries `account/rateLimits/read` every five minutes through `codex app-server --stdio`. The CLI handles authentication. The meter saves your theme in `%LOCALAPPDATA%\CodexQuotaMeter\theme.txt`.

Optional 30-minute diagnostics under `%LOCALAPPDATA%\CodexQuotaMeter\Logs` include timestamps, screen coordinates, visibility, refresh status, and resource usage. Review logs before sharing.

## Build and test

Close the meter, then run these commands from the repository root in Windows PowerShell 5.1.

```powershell
.\build.ps1
.\tests\BuildTests.ps1
```

The offline tests cover quota parsing, movement, rendering, themes, and process lifetime.

Independent project. Licensed under [GPL-3.0-only](../LICENSE).
